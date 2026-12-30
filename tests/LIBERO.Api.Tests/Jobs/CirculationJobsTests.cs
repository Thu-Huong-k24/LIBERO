using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using LIBERO.Api.Data;
using LIBERO.Api.Data.Entities;
using LIBERO.Api.Jobs;
using LIBERO.Api.Notifications;
using LIBERO.Api.Persistence;
using LIBERO.Api.Tests.Domain;
using LIBERO.Api.Tests.Infrastructure;
using LIBERO.Contracts.Books;
using LIBERO.Contracts.Loans;
using LIBERO.Contracts.Notifications;
using LIBERO.Contracts.Reservations;
using LIBERO.Contracts.Users;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Xunit;

namespace LIBERO.Api.Tests.Jobs;

/// <summary>
/// BE-309: kiểm thử 4 job nền UC-20 / SRS §9.6 trên PostgreSQL thật
/// (<c>FR-RES-06</c>, <c>FR-JOB-01</c>, <c>FR-NTF-03</c>, <c>BR-04</c>, <c>BR-09</c>, <c>BR-11</c>, <c>BR-17</c>, <c>BR-25</c>, <c>BR-38</c>, <c>D-05</c>, <c>D-15</c>, <c>D-29</c>).
/// </summary>
[Collection(PostgresFixture.CollectionName)]
public class CirculationJobsTests(PostgresFixture postgres) : IAsyncLifetime
{
    private static readonly JsonSerializerOptions Web = new(JsonSerializerDefaults.Web);

    private string _connectionString = null!;
    private PostgresApiFactory _factory = null!;
    private int _reader1Id;
    private int _reader2Id;
    private int _librarianId;
    private int _lockedLibrarianId;

    public async Task InitializeAsync()
    {
        _connectionString = await postgres.CreateMigratedDatabaseAsync();
        _factory = new PostgresApiFactory(_connectionString);

        await using var db = NewDb();
        var r1 = Seed.NewUser(UserRole.Reader);
        var r2 = Seed.NewUser(UserRole.Reader);
        var lib = Seed.NewUser(UserRole.Librarian);
        var lockedLib = Seed.NewUser(UserRole.Librarian);
        lockedLib.Status = UserStatus.Locked;
        lockedLib.LockReason = "Khóa kiểm thử job";
        lockedLib.LockedAt = DateTimeOffset.UtcNow;

        db.Users.AddRange(r1, r2, lib, lockedLib);
        await db.SaveChangesAsync();

        _reader1Id = IdConversion.ToContract(r1.UserId);
        _reader2Id = IdConversion.ToContract(r2.UserId);
        _librarianId = IdConversion.ToContract(lib.UserId);
        _lockedLibrarianId = IdConversion.ToContract(lockedLib.UserId);
    }

    public async Task DisposeAsync() => await _factory.DisposeAsync();

    private LiberoDbContext NewDb() => PostgresFixture.NewContext(_connectionString);

    private Microsoft.AspNetCore.Mvc.Testing.WebApplicationFactory<Program> CreateTimedFactory(FakeTimeProvider clock)
        => _factory.WithWebHostBuilder(b =>
            b.ConfigureTestServices(s =>
            {
                s.RemoveAll<TimeProvider>();
                s.AddSingleton<TimeProvider>(clock);
                s.RemoveAll<IEmailSender>();
                s.AddScoped<IEmailSender, OutboxEmailSender>();
            }));

    private static async Task<int> RunInScopeAsync(IServiceProvider root, Func<CirculationJobRunner, Task<int>> action)
    {
        await using var scope = root.CreateAsyncScope();
        var runner = scope.ServiceProvider.GetRequiredService<CirculationJobRunner>();
        return await action(runner);
    }

    // ================= 1. ExpireReservationsAsync =================

    [Fact]
    public async Task BE_309_FR_RES_06_BR_04_BR_09_ExpireReservations_RestoresStock_CreatesNotificationAndEmail_IsIdempotent()
    {
        var clock = new FakeTimeProvider(VnTime.At(2026, 12, 10, 10, 0));
        await using var host = CreateTimedFactory(clock);

        long book1Id, book2Id, pendingId, confirmedId, activeId;
        string pendingCode, confirmedCode;
        await using (var db = NewDb())
        {
            var (book1, copies1) = await Seed.AddBookWithCopiesAsync(db, 2);
            book1.AvailableCopies = 0;
            foreach (var c in copies1) c.Status = CopyStatus.Reserved;
            book1Id = book1.BookId;

            var (book2, copies2) = await Seed.AddBookWithCopiesAsync(db, 1);
            book2.AvailableCopies = 0;
            copies2[0].Status = CopyStatus.Reserved;
            book2Id = book2.BookId;

            var duePending = Seed.NewReservation(_reader1Id, book1Id, copies1[0].BookCopyId, clock.GetUtcNow().AddHours(-73));
            duePending.ExpirationDate = clock.GetUtcNow().AddMinutes(-5);
            duePending.Status = ReservationStatus.Pending;

            var dueConfirmed = Seed.NewReservation(_reader2Id, book1Id, copies1[1].BookCopyId, clock.GetUtcNow().AddHours(-74));
            dueConfirmed.ExpirationDate = clock.GetUtcNow().AddMinutes(-1);
            dueConfirmed.Status = ReservationStatus.Confirmed;
            dueConfirmed.ConfirmedBy = _librarianId;
            dueConfirmed.ConfirmedAt = clock.GetUtcNow().AddHours(-70);

            var stillValid = Seed.NewReservation(_reader1Id, book2Id, copies2[0].BookCopyId, clock.GetUtcNow().AddHours(-10));
            stillValid.ExpirationDate = clock.GetUtcNow().AddHours(62);
            stillValid.Status = ReservationStatus.Pending;

            db.Reservations.AddRange(duePending, dueConfirmed, stillValid);
            await db.SaveChangesAsync();

            pendingId = duePending.ReservationId;
            confirmedId = dueConfirmed.ReservationId;
            activeId = stillValid.ReservationId;
            pendingCode = duePending.ReservationCode;
            confirmedCode = dueConfirmed.ReservationCode;
        }

        var first = await RunInScopeAsync(host.Services, r => r.ExpireReservationsAsync());
        Assert.Equal(2, first);

        // Chạy lần 2 phải idempotent
        var second = await RunInScopeAsync(host.Services, r => r.ExpireReservationsAsync());
        Assert.Equal(0, second);

        await using (var db = NewDb())
        {
            var book1 = await db.Books.SingleAsync(b => b.BookId == book1Id);
            Assert.Equal(2, book1.AvailableCopies);
            var book2 = await db.Books.SingleAsync(b => b.BookId == book2Id);
            Assert.Equal(0, book2.AvailableCopies);

            Assert.Equal(ReservationStatus.Expired, (await db.Reservations.SingleAsync(r => r.ReservationId == pendingId)).Status);
            Assert.Equal(ReservationStatus.Expired, (await db.Reservations.SingleAsync(r => r.ReservationId == confirmedId)).Status);
            Assert.Equal(ReservationStatus.Pending, (await db.Reservations.SingleAsync(r => r.ReservationId == activeId)).Status);

            var notifs = await db.Notifications
                .Where(n => n.TargetRefId == pendingCode || n.TargetRefId == confirmedCode)
                .ToListAsync();
            Assert.Equal(2, notifs.Count);
            Assert.All(notifs, n =>
            {
                Assert.Equal(NotificationType.Warning, n.NotificationType);
                Assert.Equal(NotificationTargets.Reservations, n.TargetScreen);
            });

            var emails = await db.EmailOutbox
                .Where(e => e.DedupeKey == $"reservation-expired:{pendingCode}" || e.DedupeKey == $"reservation-expired:{confirmedCode}")
                .ToListAsync();
            Assert.Equal(2, emails.Count);
        }
    }

    // ================= 2. MarkOverdueLoansAsync =================

    [Fact]
    public async Task BE_309_FR_JOB_01_BR_17_D_05_MarkOverdueLoans_VietnamCalendarBoundary_NotifiesReaderAndActiveLibrarians_IsIdempotent()
    {
        // DueDate = 10/12 18:00 giờ VN
        var clock = new FakeTimeProvider(VnTime.At(2026, 12, 10, 23, 30));
        await using var host = CreateTimedFactory(clock);

        long loanId;
        string loanCode;
        await using (var db = NewDb())
        {
            var (_, copies) = await Seed.AddBookWithCopiesAsync(db, 1);
            copies[0].Status = CopyStatus.Borrowed;
            var loan = Seed.NewLoan(_reader1Id, copies[0].BookCopyId, VnTime.At(2026, 11, 26, 9, 0));
            loan.DueDate = VnTime.At(2026, 12, 10, 18, 0);
            db.Loans.Add(loan);
            await db.SaveChangesAsync();
            loanId = loan.LoanId;
            loanCode = loan.LoanCode;
        }

        // Lúc 23:30 ngày 10/12 giờ VN vẫn chưa quá hạn
        Assert.Equal(0, await RunInScopeAsync(host.Services, r => r.MarkOverdueLoansAsync()));
        await using (var db = NewDb())
            Assert.Equal(LoanStatus.Borrowed, (await db.Loans.SingleAsync(l => l.LoanId == loanId)).Status);

        // Sang 01:05 ngày 11/12 giờ VN -> đánh dấu Overdue + thông báo + email
        clock.Now = VnTime.At(2026, 12, 11, 1, 5);
        Assert.Equal(1, await RunInScopeAsync(host.Services, r => r.MarkOverdueLoansAsync()));
        Assert.Equal(0, await RunInScopeAsync(host.Services, r => r.MarkOverdueLoansAsync()));

        await using (var db = NewDb())
        {
            var saved = await db.Loans.SingleAsync(l => l.LoanId == loanId);
            Assert.Equal(LoanStatus.Overdue, saved.Status);

            var readerNotif = await db.Notifications.SingleAsync(n => n.UserId == _reader1Id && n.TargetRefId == loanCode);
            Assert.Equal(NotificationType.Warning, readerNotif.NotificationType);
            Assert.Equal(NotificationTargets.Loans, readerNotif.TargetScreen);
            Assert.Equal(NotificationTargets.LoansActive, readerNotif.TargetTab);
            Assert.Contains("5.000", readerNotif.Message);

            var libNotifs = await db.Notifications.Where(n => n.TargetScreen == NotificationTargets.Desk).ToListAsync();
            Assert.Single(libNotifs);
            Assert.Equal(_librarianId, libNotifs[0].UserId); // Librarian bị khóa không nhận

            var email = await db.EmailOutbox.SingleAsync(e => e.DedupeKey == $"loan-overdue:{loanCode}");
            Assert.Equal(_reader1Id, email.UserId);
        }
    }

    // ================= 3. Đồng thời MarkOverdue song song Return =================

    [Fact]
    public async Task BE_309_BR_38_MarkOverdueConcurrentWithReturn_NoDeadlock_EndsReturned()
    {
        var clock = new FakeTimeProvider(VnTime.At(2026, 12, 12, 1, 5));
        await using var host = CreateTimedFactory(clock);

        long bookId, loanId;
        await using (var db = NewDb())
        {
            var (book, copies) = await Seed.AddBookWithCopiesAsync(db, 1);
            book.AvailableCopies = 0;
            copies[0].Status = CopyStatus.Borrowed;
            bookId = book.BookId;

            var loan = Seed.NewLoan(_reader1Id, copies[0].BookCopyId, VnTime.At(2026, 11, 25, 9, 0));
            loan.DueDate = VnTime.At(2026, 12, 9, 9, 0);
            db.Loans.Add(loan);
            await db.SaveChangesAsync();
            loanId = loan.LoanId;
        }

        var librarianClient = host.CreateClient().AsRole(UserRole.Librarian, _librarianId);
        var outcomes = await Concurrent.RunTogetherAsync<object>(
            async () => await RunInScopeAsync(host.Services, r => r.MarkOverdueLoansAsync()),
            async () => await librarianClient.PostAsJsonAsync(
                $"/api/loans/{loanId}/return",
                new ReturnLoanRequest { Condition = ReturnCondition.Good, CashCollected = false },
                Web));

        var returnResp = Assert.IsType<HttpResponseMessage>(outcomes[1]);
        Assert.Equal(HttpStatusCode.OK, returnResp.StatusCode);

        await using (var db = NewDb())
        {
            Assert.Equal(LoanStatus.Returned, (await db.Loans.SingleAsync(l => l.LoanId == loanId)).Status);
            Assert.Equal(1, (await db.Books.SingleAsync(b => b.BookId == bookId)).AvailableCopies);
        }
    }

    // ================= 4. SendDueRemindersAsync =================

    [Fact]
    public async Task BE_309_FR_NTF_03_BR_11_SendDueReminders_Window0To2DaysOnly_IsIdempotent()
    {
        var clock = new FakeTimeProvider(VnTime.At(2026, 12, 10, 8, 0));
        await using var host = CreateTimedFactory(clock);

        string dueIn2DaysCode, dueTodayCode;
        await using (var db = NewDb())
        {
            var (_, copies) = await Seed.AddBookWithCopiesAsync(db, 5);
            foreach (var c in copies) c.Status = CopyStatus.Borrowed;

            var l2Days = Seed.NewLoan(_reader1Id, copies[0].BookCopyId, VnTime.At(2026, 11, 28, 9, 0));
            l2Days.DueDate = VnTime.At(2026, 12, 12, 17, 0); // còn 2 ngày

            var lToday = Seed.NewLoan(_reader2Id, copies[1].BookCopyId, VnTime.At(2026, 11, 26, 9, 0));
            lToday.DueDate = VnTime.At(2026, 12, 10, 20, 0); // đến hạn hôm nay (0 ngày)

            var l3Days = Seed.NewLoan(_reader1Id, copies[2].BookCopyId, VnTime.At(2026, 11, 29, 9, 0));
            l3Days.DueDate = VnTime.At(2026, 12, 13, 9, 0); // còn 3 ngày -> ngoài cửa sổ

            var lOverdue = Seed.NewLoan(_reader1Id, copies[3].BookCopyId, VnTime.At(2026, 11, 20, 9, 0));
            lOverdue.DueDate = VnTime.At(2026, 12, 9, 9, 0); // đã quá hạn -> không nhắc sắp đến hạn

            var lReturned = Seed.NewLoan(_reader2Id, copies[4].BookCopyId, VnTime.At(2026, 11, 28, 9, 0));
            lReturned.DueDate = VnTime.At(2026, 12, 12, 9, 0);
            lReturned.Status = LoanStatus.Returned;
            lReturned.ReturnDate = VnTime.At(2026, 12, 9, 10, 0);
            lReturned.ReturnCondition = ReturnCondition.Good;
            copies[4].Status = CopyStatus.Available;

            db.Loans.AddRange(l2Days, lToday, l3Days, lOverdue, lReturned);
            await db.SaveChangesAsync();

            dueIn2DaysCode = l2Days.LoanCode;
            dueTodayCode = lToday.LoanCode;
        }

        Assert.Equal(2, await RunInScopeAsync(host.Services, r => r.SendDueRemindersAsync()));
        Assert.Equal(0, await RunInScopeAsync(host.Services, r => r.SendDueRemindersAsync()));

        // Hôm sau (11/12): l2Days và lToday KHÔNG bị nhắc lại; chỉ l3Days (nay còn 2 ngày) được nhắc mới 1 lần.
        clock.Now = VnTime.At(2026, 12, 11, 8, 0);
        Assert.Equal(1, await RunInScopeAsync(host.Services, r => r.SendDueRemindersAsync()));
        Assert.Equal(0, await RunInScopeAsync(host.Services, r => r.SendDueRemindersAsync()));

        await using (var db = NewDb())
        {
            var notifs = await db.Notifications.ToListAsync();
            Assert.Equal(3, notifs.Count);
            Assert.Single(notifs, n => n.TargetRefId == dueIn2DaysCode);
            Assert.Single(notifs, n => n.TargetRefId == dueTodayCode);

            var emails = await db.EmailOutbox.ToListAsync();
            Assert.Equal(3, emails.Count);
            Assert.Contains(emails, e => e.DedupeKey == $"loan-due-reminder:{dueIn2DaysCode}:2026-12-12");
            Assert.Contains(emails, e => e.DedupeKey == $"loan-due-reminder:{dueTodayCode}:2026-12-10");
        }
    }

    // ================= 5. SendReservationExpiryRemindersAsync =================

    [Fact]
    public async Task BE_309_FR_NTF_03_BR_11_SendReservationExpiryReminders_Within12HoursOnly_IsIdempotent()
    {
        var now = VnTime.At(2026, 12, 10, 10, 0);
        var clock = new FakeTimeProvider(now);
        await using var host = CreateTimedFactory(clock);

        string pendingCode, confirmedCode;
        await using (var db = NewDb())
        {
            var (book1, c1) = await Seed.AddBookWithCopiesAsync(db, 2);
            var (book2, c2) = await Seed.AddBookWithCopiesAsync(db, 2);
            var (book3, c3) = await Seed.AddBookWithCopiesAsync(db, 1);
            foreach (var c in c1.Concat(c2).Concat(c3)) c.Status = CopyStatus.Reserved;

            var r6h = Seed.NewReservation(_reader1Id, book1.BookId, c1[0].BookCopyId, now.AddHours(-66));
            r6h.ExpirationDate = now.AddHours(6);
            r6h.Status = ReservationStatus.Pending;

            var r12h = Seed.NewReservation(_reader2Id, book1.BookId, c1[1].BookCopyId, now.AddHours(-60));
            r12h.ExpirationDate = now.AddHours(12); // đúng biên 12 giờ
            r12h.Status = ReservationStatus.Confirmed;
            r12h.ConfirmedBy = _librarianId;
            r12h.ConfirmedAt = now.AddHours(-50);

            var r13h = Seed.NewReservation(_reader1Id, book2.BookId, c2[0].BookCopyId, now.AddHours(-59));
            r13h.ExpirationDate = now.AddHours(13); // ngoài 12 giờ -> bỏ qua

            var rExpired = Seed.NewReservation(_reader1Id, book3.BookId, c3[0].BookCopyId, now.AddHours(-73));
            rExpired.ExpirationDate = now.AddHours(-1); // đã quá hạn -> bỏ qua

            var rCancelled = Seed.NewReservation(_reader2Id, book2.BookId, c2[1].BookCopyId, now.AddHours(-66));
            rCancelled.ExpirationDate = now.AddHours(6);
            rCancelled.Status = ReservationStatus.Cancelled;
            rCancelled.ClosedAt = now.AddHours(-1);
            c2[1].Status = CopyStatus.Available;

            db.Reservations.AddRange(r6h, r12h, r13h, rExpired, rCancelled);
            await db.SaveChangesAsync();

            pendingCode = r6h.ReservationCode;
            confirmedCode = r12h.ReservationCode;
        }

        Assert.Equal(2, await RunInScopeAsync(host.Services, r => r.SendReservationExpiryRemindersAsync()));
        Assert.Equal(0, await RunInScopeAsync(host.Services, r => r.SendReservationExpiryRemindersAsync()));

        await using (var db = NewDb())
        {
            var notifs = await db.Notifications.ToListAsync();
            Assert.Equal(2, notifs.Count);
            var pendingNotif = Assert.Single(notifs, n => n.TargetRefId == pendingCode);
            var confirmedNotif = Assert.Single(notifs, n => n.TargetRefId == confirmedCode);
            Assert.Contains("chờ xác nhận", pendingNotif.Message);
            Assert.DoesNotContain("đến quầy nhận sách", pendingNotif.Message);
            Assert.Contains("đến quầy nhận sách", confirmedNotif.Message);

            var emails = await db.EmailOutbox.ToListAsync();
            Assert.Equal(2, emails.Count);
            var pendingEmail = Assert.Single(emails, e => e.DedupeKey == $"reservation-expiring:{pendingCode}");
            var confirmedEmail = Assert.Single(emails, e => e.DedupeKey == $"reservation-expiring:{confirmedCode}");
            Assert.Contains("chờ thủ thư xác nhận", pendingEmail.Body);
            Assert.DoesNotContain("đến quầy thư viện nhận sách", pendingEmail.Body);
            Assert.Contains("đến quầy thư viện nhận sách", confirmedEmail.Body);
        }
    }

    // ================= 6. HostedService tick & cờ Jobs:Enabled =================

    [Fact]
    public async Task BE_309_UC_20_HostedServiceTick_RespectsScheduleAndVietnamHours_AndDisabledFlagSkipsRegistration()
    {
        // Kiểm tra cờ Jobs:Enabled=false trong host mặc định của PostgresApiFactory tắt HostedService lúc chạy.
        Assert.False(_factory.Services.GetRequiredService<IOptions<CirculationJobsOptions>>().Value.Enabled);

        var clock = new FakeTimeProvider(VnTime.At(2026, 12, 10, 0, 30)); // 00:30 VN: chưa tới 01:00 và 08:00
        await using var host = CreateTimedFactory(clock);

        long loanId, overdueLoanId, resId;
        await using (var db = NewDb())
        {
            var (book, copies) = await Seed.AddBookWithCopiesAsync(db, 3);
            book.AvailableCopies = 0;
            copies[0].Status = CopyStatus.Reserved;
            copies[1].Status = CopyStatus.Borrowed;
            copies[2].Status = CopyStatus.Borrowed;

            var expiredRes = Seed.NewReservation(_reader1Id, book.BookId, copies[0].BookCopyId, clock.GetUtcNow().AddHours(-80));
            expiredRes.ExpirationDate = clock.GetUtcNow().AddMinutes(-5);

            var overdueLoan = Seed.NewLoan(_reader1Id, copies[1].BookCopyId, VnTime.At(2026, 11, 20, 9, 0));
            overdueLoan.DueDate = VnTime.At(2026, 12, 9, 9, 0);

            var dueTomorrow = Seed.NewLoan(_reader2Id, copies[2].BookCopyId, VnTime.At(2026, 11, 27, 9, 0));
            dueTomorrow.DueDate = VnTime.At(2026, 12, 11, 9, 0);

            db.Reservations.Add(expiredRes);
            db.Loans.AddRange(overdueLoan, dueTomorrow);
            await db.SaveChangesAsync();

            resId = expiredRes.ReservationId;
            overdueLoanId = overdueLoan.LoanId;
            loanId = dueTomorrow.LoanId;
        }

        var hosted = new CirculationJobsHostedService(
            host.Services.GetRequiredService<IServiceScopeFactory>(),
            clock,
            Options.Create(new CirculationJobsOptions { Enabled = true }),
            NullLogger<CirculationJobsHostedService>.Instance);

        // Tick 00:30 VN: hết hạn đặt giữ chạy, nhưng MarkOverdue (01:00) và DueReminder (08:00) chưa chạy.
        await hosted.RunTickAsync(CancellationToken.None);
        await using (var db = NewDb())
        {
            Assert.Equal(ReservationStatus.Expired, (await db.Reservations.SingleAsync(r => r.ReservationId == resId)).Status);
            Assert.Equal(LoanStatus.Borrowed, (await db.Loans.SingleAsync(l => l.LoanId == overdueLoanId)).Status);
            Assert.DoesNotContain(await db.Notifications.ToListAsync(), n => n.Title == "Sách sắp đến hạn trả");
        }

        // Tick 01:05 VN: MarkOverdue chạy (1 lần trong ngày), DueReminder vẫn chưa.
        clock.Now = VnTime.At(2026, 12, 10, 1, 5);
        await hosted.RunTickAsync(CancellationToken.None);
        await using (var db = NewDb())
        {
            Assert.Equal(LoanStatus.Overdue, (await db.Loans.SingleAsync(l => l.LoanId == overdueLoanId)).Status);
            Assert.DoesNotContain(await db.Notifications.ToListAsync(), n => n.Title == "Sách sắp đến hạn trả");
        }

        // Tick 08:05 VN: DueReminder chạy cho dueTomorrow.
        clock.Now = VnTime.At(2026, 12, 10, 8, 5);
        await hosted.RunTickAsync(CancellationToken.None);
        await using (var db = NewDb())
        {
            var reminder = await db.Notifications.SingleOrDefaultAsync(n => n.Title == "Sách sắp đến hạn trả" && n.UserId == _reader2Id);
            Assert.NotNull(reminder);
            _ = loanId;
        }
    }
}

