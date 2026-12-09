using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using LIBERO.Api.Data;
using LIBERO.Api.Data.Entities;
using LIBERO.Api.Persistence;
using LIBERO.Api.Tests.Domain;
using LIBERO.Api.Tests.Infrastructure;
using LIBERO.Contracts.Books;
using LIBERO.Contracts.Common;
using LIBERO.Contracts.Loans;
using LIBERO.Contracts.Reservations;
using LIBERO.Contracts.Users;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Xunit;

namespace LIBERO.Api.Tests.Loans;

/// <summary>
/// BE-305 (phần DB, #37): <c>POST /api/loans/{id}/renew</c> trên PostgreSQL thật
/// (FR-REN-01, BR-03, BR-21, BR-32, BR-38, BR-41…44, D-05, D-19, D-27, UC-12).
/// </summary>
[Collection(PostgresFixture.CollectionName)]
public class LoanRenewalEndpointsTests(PostgresFixture postgres) : IAsyncLifetime
{
    private static readonly JsonSerializerOptions Web = new(JsonSerializerDefaults.Web);

    private string _connectionString = null!;
    private PostgresApiFactory _factory = null!;
    private int _readerId;
    private int _reader2Id;
    private int _lockedReaderId;
    private int _librarianId;
    private int _adminId;

    public async Task InitializeAsync()
    {
        _connectionString = await postgres.CreateMigratedDatabaseAsync();
        _factory = new PostgresApiFactory(_connectionString);

        await using var db = NewDb();
        var reader = Seed.NewUser(UserRole.Reader);
        var reader2 = Seed.NewUser(UserRole.Reader);
        var lockedReader = Seed.NewUser(UserRole.Reader);
        lockedReader.Status = UserStatus.Locked;
        lockedReader.LockReason = "Khóa kiểm thử BE-305";
        lockedReader.LockedAt = DateTimeOffset.UtcNow;
        var librarian = Seed.NewUser(UserRole.Librarian);
        var admin = Seed.NewUser(UserRole.Admin);

        db.Users.AddRange(reader, reader2, lockedReader, librarian, admin);
        await db.SaveChangesAsync();

        _readerId = IdConversion.ToContract(reader.UserId);
        _reader2Id = IdConversion.ToContract(reader2.UserId);
        _lockedReaderId = IdConversion.ToContract(lockedReader.UserId);
        _librarianId = IdConversion.ToContract(librarian.UserId);
        _adminId = IdConversion.ToContract(admin.UserId);
    }

    public async Task DisposeAsync() => await _factory.DisposeAsync();

    private LiberoDbContext NewDb() => PostgresFixture.NewContext(_connectionString);

    private HttpClient Reader(int? id = null) => _factory.CreateClient().AsRole(UserRole.Reader, id ?? _readerId);

    private static string RenewUrl(long loanId) => $"/api/loans/{loanId}/renew";

    private static async Task<ApiError> ErrorOf(HttpResponseMessage response)
        => await response.Content.ReadFromJsonAsync<ApiError>(Web) ?? throw new InvalidOperationException("Không đọc được ApiError.");

    private async Task<(Book Book, List<BookCopy> Copies, Loan Loan)> SeedLoanAsync(
        DateTimeOffset borrowDate,
        DateTimeOffset dueDate,
        LoanStatus status = LoanStatus.Borrowed,
        int renewCount = 0,
        int totalCopies = 1,
        bool isActiveBook = true,
        int? ownerId = null)
    {
        await using var db = NewDb();
        var (book, copies) = await Seed.AddBookWithCopiesAsync(db, copies: totalCopies);
        book.IsActive = isActiveBook;
        book.AvailableCopies = totalCopies - 1;
        copies[0].Status = status == LoanStatus.Returned ? CopyStatus.Available : CopyStatus.Borrowed;

        var loan = new Loan
        {
            UserId = ownerId ?? _readerId,
            BookCopyId = copies[0].BookCopyId,
            LibrarianId = _librarianId,
            BorrowDate = borrowDate,
            DueDate = dueDate,
            RenewCount = (short)renewCount,
            Status = status,
            ReturnDate = status == LoanStatus.Returned ? dueDate : null,
            ReturnCondition = status == LoanStatus.Returned ? ReturnCondition.Good : null
        };
        db.Loans.Add(loan);
        await db.SaveChangesAsync();
        return (book, copies, loan);
    }

    // ================= 401 / 403 / 404 =================

    [Fact]
    public async Task BE_305_BR_32_BR_41_BR_42_BR_43_D_27_AuthRoleOwnershipAndNotFoundChecks()
    {
        var (_, _, loan) = await SeedLoanAsync(DateTimeOffset.UtcNow.AddDays(-2), DateTimeOffset.UtcNow.AddDays(12));

        // 401 chưa xác thực
        Assert.Equal(HttpStatusCode.Unauthorized, (await _factory.CreateClient().Anonymous().PostAsync(RenewUrl(loan.LoanId), null)).StatusCode);

        // 403 sai vai trò (Librarian, Admin)
        Assert.Equal(HttpStatusCode.Forbidden, (await _factory.CreateClient().AsRole(UserRole.Librarian, _librarianId).PostAsync(RenewUrl(loan.LoanId), null)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await _factory.CreateClient().AsRole(UserRole.Admin, _adminId).PostAsync(RenewUrl(loan.LoanId), null)).StatusCode);

        // 403 ACCOUNT_LOCKED
        var lockedResp = await _factory.CreateClient().AsRole(UserRole.Reader, _lockedReaderId).PostAsync(RenewUrl(loan.LoanId), null);
        Assert.Equal(HttpStatusCode.Forbidden, lockedResp.StatusCode);
        Assert.Equal(ApiErrorCodes.AccountLocked, (await ErrorOf(lockedResp)).Code);

        // 403 truy cập chéo phiếu của độc giả khác
        var otherResp = await Reader(_reader2Id).PostAsync(RenewUrl(loan.LoanId), null);
        Assert.Equal(HttpStatusCode.Forbidden, otherResp.StatusCode);

        // 404 không tồn tại hoặc id <= 0
        Assert.Equal(HttpStatusCode.NotFound, (await Reader().PostAsync(RenewUrl(999_999), null)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await Reader().PostAsync(RenewUrl(0), null)).StatusCode);

        // Phiếu không bị thay đổi
        await using var db = NewDb();
        var saved = await db.Loans.SingleAsync(l => l.LoanId == loan.LoanId);
        Assert.Equal(0, saved.RenewCount);
    }

    // ================= 200 OK & gia hạn lần 2 -> 409 =================

    [Fact]
    public async Task BE_305_FR_REN_01_BR_03_RenewSucceedsOnce_ExtendsDueDateBy7Days_SecondAttemptReturns409()
    {
        var borrowDate = VnTime.At(2026, 12, 1, 9, 0);
        var dueDate = VnTime.At(2026, 12, 15, 9, 0);
        var (_, _, loan) = await SeedLoanAsync(borrowDate, dueDate);

        var clock = new FakeTimeProvider(VnTime.At(2026, 12, 10, 14, 0));
        await using var timedFactory = _factory.WithWebHostBuilder(b =>
            b.ConfigureTestServices(s =>
            {
                s.RemoveAll<TimeProvider>();
                s.AddSingleton<TimeProvider>(clock);
            }));

        var client = timedFactory.CreateClient().AsRole(UserRole.Reader, _readerId);
        var first = await client.PostAsync(RenewUrl(loan.LoanId), null);

        Assert.Equal(HttpStatusCode.OK, first.StatusCode);
        var dto = (await first.Content.ReadFromJsonAsync<LoanDto>(Web))!;
        Assert.Equal(IdConversion.ToContract(loan.LoanId), dto.LoanId);
        Assert.Equal(1, dto.RenewCount);
        Assert.Equal(dueDate.AddDays(7), dto.DueDate);
        Assert.Equal(LoanStatus.Borrowed, dto.Status);
        Assert.False(dto.CanRenew);

        // Kiểm DB
        await using (var db = NewDb())
        {
            var saved = await db.Loans.SingleAsync(l => l.LoanId == loan.LoanId);
            Assert.Equal(1, saved.RenewCount);
            Assert.Equal(dueDate.AddDays(7), saved.DueDate);
        }

        // Lần 2 -> 409 RENEWAL_LIMIT_REACHED
        var second = await client.PostAsync(RenewUrl(loan.LoanId), null);
        Assert.Equal(HttpStatusCode.Conflict, second.StatusCode);
        Assert.Equal(ApiErrorCodes.RenewalLimitReached, (await ErrorOf(second)).Code);
    }

    // ================= Biên ngày lịch UTC+7 (D-05, BR-03) =================

    [Fact]
    public async Task BE_305_BR_03_D_05_VietnamCalendarBoundary_SameDaySucceeds_NextDayReturns409Overdue()
    {
        var borrowDate = VnTime.At(2026, 12, 1, 9, 0);
        var dueDate = VnTime.At(2026, 12, 15, 9, 0);
        var (_, _, loanOnSameDay) = await SeedLoanAsync(borrowDate, dueDate);
        var (_, _, loanNextDay) = await SeedLoanAsync(borrowDate, dueDate);

        var clock = new FakeTimeProvider(VnTime.At(2026, 12, 15, 23, 30)); // 23:30 ngày hết hạn (UTC+7)
        await using var timedFactory = _factory.WithWebHostBuilder(b =>
            b.ConfigureTestServices(s =>
            {
                s.RemoveAll<TimeProvider>();
                s.AddSingleton<TimeProvider>(clock);
            }));

        var client = timedFactory.CreateClient().AsRole(UserRole.Reader, _readerId);

        var sameDayResp = await client.PostAsync(RenewUrl(loanOnSameDay.LoanId), null);
        Assert.Equal(HttpStatusCode.OK, sameDayResp.StatusCode);
        var sameDayDto = (await sameDayResp.Content.ReadFromJsonAsync<LoanDto>(Web))!;
        Assert.Equal(dueDate.AddDays(7), sameDayDto.DueDate);

        // Qua 00:05 ngày hôm sau: dù status DB vẫn Borrowed vẫn phải bị chặn LOAN_OVERDUE
        clock.Now = VnTime.At(2026, 12, 16, 0, 5);
        var nextDayResp = await client.PostAsync(RenewUrl(loanNextDay.LoanId), null);
        Assert.Equal(HttpStatusCode.Conflict, nextDayResp.StatusCode);
        Assert.Equal(ApiErrorCodes.LoanOverdue, (await ErrorOf(nextDayResp)).Code);

        await using var db = NewDb();
        var untouched = await db.Loans.SingleAsync(l => l.LoanId == loanNextDay.LoanId);
        Assert.Equal(dueDate, untouched.DueDate);
        Assert.Equal(0, untouched.RenewCount);
    }

    // ================= Nợ phạt, đặt giữ của người khác, đã trả, sách IsActive=false =================

    [Fact]
    public async Task BE_305_BR_03_UnpaidFineOnAnotherLoan_BlocksRenewal_PaidFineDoesNot()
    {
        var now = DateTimeOffset.UtcNow;
        var (_, _, targetLoan) = await SeedLoanAsync(now.AddDays(-2), now.AddDays(12));
        var (_, _, oldLoan) = await SeedLoanAsync(now.AddDays(-20), now.AddDays(-6), LoanStatus.Returned);

        long fineId;
        await using (var db = NewDb())
        {
            var fine = new Fine
            {
                LoanId = oldLoan.LoanId,
                FineType = FineType.Overdue,
                OverdueDays = 1,
                Amount = 5_000m,
                Reason = "Nợ phạt kiểm thử",
                Status = FineStatus.Unpaid,
                AssessedAt = now.AddDays(-5)
            };
            db.Fines.Add(fine);
            await db.SaveChangesAsync();
            fineId = fine.FineId;
        }

        var blocked = await Reader().PostAsync(RenewUrl(targetLoan.LoanId), null);
        Assert.Equal(HttpStatusCode.Conflict, blocked.StatusCode);
        Assert.Equal(ApiErrorCodes.ReaderHasUnpaidFines, (await ErrorOf(blocked)).Code);

        // Khi khoản phạt đã Paid thì gia hạn được bình thường
        await using (var db = NewDb())
        {
            await db.Fines.Where(f => f.FineId == fineId)
                .ExecuteUpdateAsync(u => u
                    .SetProperty(f => f.Status, FineStatus.Paid)
                    .SetProperty(f => f.PaidAt, now)
                    .SetProperty(f => f.CollectedBy, _librarianId)
                    .SetProperty(f => f.PaymentMethod, "Cash"));
        }

        var allowed = await Reader().PostAsync(RenewUrl(targetLoan.LoanId), null);
        Assert.Equal(HttpStatusCode.OK, allowed.StatusCode);
    }

    [Theory]
    [InlineData(ReservationStatus.Pending)]
    [InlineData(ReservationStatus.Confirmed)]
    public async Task BE_305_BR_03_ActiveReservationByOtherReader_Returns409BookReservedByOthers(ReservationStatus status)
    {
        var now = DateTimeOffset.UtcNow;
        var (book, copies, loan) = await SeedLoanAsync(now.AddDays(-2), now.AddDays(12), totalCopies: 2);

        await using (var db = NewDb())
        {
            var res = Seed.NewReservation(_reader2Id, book.BookId, copies[1].BookCopyId, now);
            res.Status = status;
            if (status == ReservationStatus.Confirmed)
            {
                res.ConfirmedBy = _librarianId;
                res.ConfirmedAt = now;
            }
            db.Attach(copies[1]);
            copies[1].Status = CopyStatus.Reserved;
            db.Attach(book);
            book.AvailableCopies = 0;
            db.Reservations.Add(res);
            await db.SaveChangesAsync();
        }

        var resp = await Reader().PostAsync(RenewUrl(loan.LoanId), null);
        Assert.Equal(HttpStatusCode.Conflict, resp.StatusCode);
        Assert.Equal(ApiErrorCodes.BookReservedByOthers, (await ErrorOf(resp)).Code);
    }

    [Fact]
    public async Task BE_305_BR_03_ExpiredReservationOfOtherReader_DoesNotBlockRenewal_AndCanRenewMatches()
    {
        var clock = new FakeTimeProvider(VnTime.At(2026, 12, 10, 10, 0));
        await using var timedFactory = _factory.WithWebHostBuilder(b =>
            b.ConfigureTestServices(s =>
            {
                s.RemoveAll<TimeProvider>();
                s.AddSingleton<TimeProvider>(clock);
            }));

        var (book, copies, loan) = await SeedLoanAsync(
            VnTime.At(2026, 12, 1, 9, 0),
            VnTime.At(2026, 12, 15, 9, 0),
            totalCopies: 2);

        await using (var db = NewDb())
        {
            // Đơn của reader2 đã quá ExpirationDate nhưng job 15 phút chưa đóng
            var expired = Seed.NewReservation(_reader2Id, book.BookId, copies[1].BookCopyId, clock.GetUtcNow().AddHours(-30));
            expired.ExpirationDate = clock.GetUtcNow().AddMinutes(-5);
            db.Reservations.Add(expired);
            await db.SaveChangesAsync();
        }

        var resp = await timedFactory.CreateClient().AsRole(UserRole.Reader, _readerId).PostAsync(RenewUrl(loan.LoanId), null);
        Assert.Equal(HttpStatusCode.OK, resp.StatusCode);
        var dto = (await resp.Content.ReadFromJsonAsync<LoanDto>(Web))!;
        Assert.Equal(1, dto.RenewCount);
    }

    [Fact]
    public async Task BE_305_BR_03_BR_21_ReturnedLoanReturns409_InactiveBookLoanStillRenews()
    {
        var now = DateTimeOffset.UtcNow;
        var (_, _, returnedLoan) = await SeedLoanAsync(now.AddDays(-5), now.AddDays(9), LoanStatus.Returned);
        var (_, _, inactiveBookLoan) = await SeedLoanAsync(now.AddDays(-2), now.AddDays(12), LoanStatus.Borrowed, isActiveBook: false);

        var retResp = await Reader().PostAsync(RenewUrl(returnedLoan.LoanId), null);
        Assert.Equal(HttpStatusCode.Conflict, retResp.StatusCode);
        Assert.Equal(ApiErrorCodes.LoanAlreadyReturned, (await ErrorOf(retResp)).Code);

        var inactiveResp = await Reader().PostAsync(RenewUrl(inactiveBookLoan.LoanId), null);
        Assert.Equal(HttpStatusCode.OK, inactiveResp.StatusCode);
    }
}
