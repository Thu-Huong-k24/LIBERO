using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using LIBERO.Api.Auditing;
using LIBERO.Api.Data;
using LIBERO.Api.Data.Entities;
using LIBERO.Api.Domain;
using LIBERO.Api.Jobs;
using LIBERO.Api.Persistence;
using LIBERO.Api.Tests.Domain;
using LIBERO.Api.Tests.Infrastructure;
using LIBERO.Contracts.Books;
using LIBERO.Contracts.Common;
using LIBERO.Contracts.Loans;
using LIBERO.Contracts.Reservations;
using LIBERO.Contracts.Users;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace LIBERO.Api.Tests.Concurrency;

/// <summary>
/// BE-311 (phần 2): bộ kiểm thử đồng thời chuyên sâu trên PostgreSQL thật cho mượn, trả và gia hạn sách
/// (<c>AC-04</c>, <c>AC-05</c>, <c>BR-01</c>, <c>BR-03</c>, <c>BR-09</c>, <c>BR-13</c>, <c>BR-18</c>, <c>BR-38</c>, <c>BR-39</c>, <c>NFR-08</c>).
/// </summary>
[Collection(PostgresFixture.CollectionName)]
public class LoanConcurrencyTests(PostgresFixture postgres) : IAsyncLifetime
{
    private static readonly JsonSerializerOptions Web = new(JsonSerializerDefaults.Web);

    private string _connectionString = null!;
    private PostgresApiFactory _factory = null!;
    private readonly List<(int Id, string Code)> _readers = [];
    private readonly List<int> _librarians = [];

    public async Task InitializeAsync()
    {
        _connectionString = await postgres.CreateMigratedDatabaseAsync();
        _factory = new PostgresApiFactory(_connectionString);

        await using var db = NewDb();
        for (var i = 0; i < 4; i++)
        {
            var r = Seed.NewUser(UserRole.Reader);
            db.Users.Add(r);
            await db.SaveChangesAsync();
            _readers.Add((IdConversion.ToContract(r.UserId), r.UserCode));
        }

        for (var i = 0; i < 4; i++)
        {
            var lib = Seed.NewUser(UserRole.Librarian);
            db.Users.Add(lib);
            await db.SaveChangesAsync();
            _librarians.Add(IdConversion.ToContract(lib.UserId));
        }
    }

    public async Task DisposeAsync() => await _factory.DisposeAsync();

    private LiberoDbContext NewDb() => PostgresFixture.NewContext(_connectionString);

    private HttpClient ReaderClient(int index) => _factory.CreateClient().AsRole(UserRole.Reader, _readers[index].Id);

    private HttpClient LibrarianClient(int index) => _factory.CreateClient().AsRole(UserRole.Librarian, _librarians[index]);

    private static Task<HttpResponseMessage> PostLoansAsync(HttpClient client, string readerCode, params long[] copyIds)
        => client.PostAsJsonAsync("/api/loans", new CreateLoansRequest
        {
            UserCode = readerCode,
            BookCopyIds = copyIds.Select(IdConversion.ToContract).ToList()
        }, Web);

    private static Task<HttpResponseMessage> PostReturnAsync(HttpClient client, long loanId, ReturnCondition condition, bool cashCollected)
        => client.PostAsJsonAsync($"/api/loans/{loanId}/return", new ReturnLoanRequest
        {
            Condition = condition,
            CashCollected = cashCollected
        }, Web);

    private static async Task<ApiError> ReadErrorAsync(HttpResponseMessage response)
        => await response.Content.ReadFromJsonAsync<ApiError>(Web) ?? throw new InvalidOperationException("Không đọc được ApiError.");

    private async Task<(Book Book, List<BookCopy> Copies)> AddBookAsync(int copies = 1)
    {
        await using var db = NewDb();
        return await Seed.AddBookWithCopiesAsync(db, copies);
    }

    private static async Task AssertLoanInvariantsAsync(LiberoDbContext db, params long[] bookIds)
    {
        foreach (var bookId in bookIds)
        {
            var book = await db.Books.SingleAsync(b => b.BookId == bookId);
            var copies = await db.BookCopies.Where(c => c.BookId == bookId).ToListAsync();
            var copyIds = copies.Select(c => c.BookCopyId).ToArray();

            Assert.InRange(book.AvailableCopies, 0, book.TotalCopies);
            Assert.Equal(copies.Count(c => c.Status == CopyStatus.Available), book.AvailableCopies);

            var openLoans = await db.Loans
                .Where(l => copyIds.Contains(l.BookCopyId) && (l.Status == LoanStatus.Borrowed || l.Status == LoanStatus.Overdue))
                .ToListAsync();
            Assert.Equal(openLoans.Count, openLoans.Select(l => l.BookCopyId).Distinct().Count());
            Assert.Equal(
                copies.Where(c => c.Status == CopyStatus.Borrowed).Select(c => c.BookCopyId).Order().ToList(),
                openLoans.Select(l => l.BookCopyId).Order().ToList());

            var openReservations = await db.Reservations
                .Where(r => r.BookId == bookId && (r.Status == ReservationStatus.Pending || r.Status == ReservationStatus.Confirmed))
                .ToListAsync();
            Assert.All(openReservations, r => Assert.NotNull(r.BookCopyId));
            Assert.Equal(
                copies.Where(c => c.Status == CopyStatus.Reserved).Select(c => c.BookCopyId).Order().ToList(),
                openReservations.Select(r => r.BookCopyId!.Value).Order().ToList());
        }

        var allLoans = await db.Loans.AsNoTracking().ToListAsync();
        Assert.All(allLoans, l => Assert.InRange(l.RenewCount, 0, 1));
        Assert.All(
            allLoans.Where(l => l.Status is LoanStatus.Borrowed or LoanStatus.Overdue).GroupBy(l => l.UserId),
            g => Assert.InRange(g.Count(), 1, BusinessParameters.Default.MaxBooks));

        var allFines = await db.Fines.AsNoTracking().ToListAsync();
        Assert.All(allFines.GroupBy(f => (f.LoanId, f.FineType)), g => Assert.Single(g));
        Assert.All(allFines, f => Assert.True(f.Amount > 0m));
    }

    // ================= 1. Giỏ ngược thứ tự lặp 5 vòng (BR-38, AC-05) =================

    [Fact]
    public async Task BE_311_AC_05_BR_38_TwoOppositeOrderLoanBaskets_RepeatedFiveRounds_NoDeadlock_NonNegativeStock()
    {
        for (var round = 0; round < 5; round++)
        {
            var (book1, c1) = await AddBookAsync(1);
            var (book2, c2) = await AddBookAsync(1);
            var (id1, id2) = (c1[0].BookCopyId, c2[0].BookCopyId);

            User rA, rB;
            await using (var db = NewDb())
            {
                rA = await Seed.AddUserAsync(db, UserRole.Reader);
                rB = await Seed.AddUserAsync(db, UserRole.Reader);
            }

            var responses = await Concurrent.SendTogetherAsync(
                () => PostLoansAsync(LibrarianClient(0), rA.UserCode, id1, id2),
                () => PostLoansAsync(LibrarianClient(1), rB.UserCode, id2, id1));

            Assert.Single(responses, r => r.StatusCode == HttpStatusCode.Created);
            var conflict = Assert.Single(responses, r => r.StatusCode == HttpStatusCode.Conflict);
            Assert.Equal(ApiErrorCodes.CopyNotAvailable, (await ReadErrorAsync(conflict)).Code);

            await using (var db = NewDb())
                await AssertLoanInvariantsAsync(db, book1.BookId, book2.BookId);
        }
    }

    // ================= 2. 4 thủ thư tranh bản cuối (BR-38, BR-39, AC-05) =================

    [Fact]
    public async Task BE_311_AC_05_BR_38_BR_39_FourLibrariansRaceLastCopy_ExactlyOne201_Three409_ZeroStock()
    {
        var (book, copies) = await AddBookAsync(1);
        var copyId = copies[0].BookCopyId;

        var responses = await Concurrent.SendTogetherAsync(
            Enumerable.Range(0, 4)
                .Select(i => (Func<Task<HttpResponseMessage>>)(() => PostLoansAsync(LibrarianClient(i), _readers[i].Code, copyId)))
                .ToArray());

        Assert.Single(responses, r => r.StatusCode == HttpStatusCode.Created);
        var conflicts = responses.Where(r => r.StatusCode != HttpStatusCode.Created).ToList();
        Assert.Equal(3, conflicts.Count);
        foreach (var loser in conflicts)
        {
            Assert.Equal(HttpStatusCode.Conflict, loser.StatusCode);
            var code = (await ReadErrorAsync(loser)).Code;
            Assert.True(code is ApiErrorCodes.CopyNotAvailable or ApiErrorCodes.ConcurrencyConflict, $"Mã lỗi ngoài kỳ vọng: {code}");
        }

        await using var db = NewDb();
        Assert.Equal(0, await db.Books.Where(b => b.BookId == book.BookId).Select(b => b.AvailableCopies).SingleAsync());
        await AssertLoanInvariantsAsync(db, book.BookId);
    }

    // ================= 3. Cùng độc giả chạm hạn mức 4/5 cuốn (BR-01, BR-38) =================

    [Fact]
    public async Task BE_311_BR_01_BR_38_ConcurrentLoansSameReaderAtLimit_ExactlyOne201_One409LoanLimit()
    {
        var seededBookIds = new List<long>();
        for (var i = 0; i < 4; i++)
        {
            var (b, c) = await AddBookAsync(1);
            seededBookIds.Add(b.BookId);
            var res = await PostLoansAsync(LibrarianClient(0), _readers[0].Code, c[0].BookCopyId);
            Assert.Equal(HttpStatusCode.Created, res.StatusCode);
        }

        var (bookA, copiesA) = await AddBookAsync(1);
        var (bookB, copiesB) = await AddBookAsync(1);
        seededBookIds.AddRange([bookA.BookId, bookB.BookId]);

        var responses = await Concurrent.SendTogetherAsync(
            () => PostLoansAsync(LibrarianClient(0), _readers[0].Code, copiesA[0].BookCopyId),
            () => PostLoansAsync(LibrarianClient(1), _readers[0].Code, copiesB[0].BookCopyId));

        Assert.Single(responses, r => r.StatusCode == HttpStatusCode.Created);
        var conflict = Assert.Single(responses, r => r.StatusCode == HttpStatusCode.Conflict);
        Assert.Equal(ApiErrorCodes.LoanLimitExceeded, (await ReadErrorAsync(conflict)).Code);

        await using var db = NewDb();
        Assert.Equal(5, await db.Loans.CountAsync(l => l.UserId == _readers[0].Id && l.Status != LoanStatus.Returned));
        await AssertLoanInvariantsAsync(db, seededBookIds.ToArray());
    }

    // ================= 4. Mượn từ đơn Confirmed song song Hủy đơn (BR-13, BR-38, AC-04) =================

    [Fact]
    public async Task BE_311_AC_04_BR_13_BR_38_ConcurrentBorrowFromReservationAndReaderCancel_NoDeadlock_Consistent()
    {
        var (book, copies) = await AddBookAsync(1);
        var reserveResp = await ReaderClient(0).PostAsJsonAsync("/api/reservations", new CreateReservationRequest { BookId = IdConversion.ToContract(book.BookId) }, Web);
        Assert.Equal(HttpStatusCode.Created, reserveResp.StatusCode);
        var reservation = (await reserveResp.Content.ReadFromJsonAsync<ReservationDto>(Web))!;

        var confirmResp = await LibrarianClient(0).PutAsync($"/api/reservations/{reservation.ReservationId}/confirm", null);
        Assert.Equal(HttpStatusCode.OK, confirmResp.StatusCode);

        var responses = await Concurrent.SendTogetherAsync(
            () => PostLoansAsync(LibrarianClient(0), _readers[0].Code, copies[0].BookCopyId),
            () => ReaderClient(0).DeleteAsync($"/api/reservations/{reservation.ReservationId}/cancel"));

        var borrowResp = responses[0];
        var cancelResp = responses[1];

        Assert.Equal(HttpStatusCode.Created, borrowResp.StatusCode);

        await using var db = NewDb();
        var savedRes = await db.Reservations.SingleAsync(r => r.ReservationId == reservation.ReservationId);
        var savedCopy = await db.BookCopies.SingleAsync(c => c.BookCopyId == copies[0].BookCopyId);
        var savedLoan = await db.Loans.SingleAsync(l => l.BookCopyId == copies[0].BookCopyId);

        if (cancelResp.StatusCode == HttpStatusCode.Conflict)
        {
            Assert.Equal(ApiErrorCodes.ReservationNotActionable, (await ReadErrorAsync(cancelResp)).Code);
            Assert.Equal(ReservationStatus.Completed, savedRes.Status);
            Assert.Equal(reservation.ReservationId, savedLoan.ReservationId);
        }
        else
        {
            Assert.Equal(HttpStatusCode.OK, cancelResp.StatusCode);
            Assert.Equal(ReservationStatus.Cancelled, savedRes.Status);
            Assert.Null(savedLoan.ReservationId);
        }

        Assert.Equal(CopyStatus.Borrowed, savedCopy.Status);
        Assert.Equal(0, await db.Books.Where(b => b.BookId == book.BookId).Select(b => b.AvailableCopies).SingleAsync());
        await AssertLoanInvariantsAsync(db, book.BookId);
    }

    // ================= 5. Đặt giữ online song song Mượn tại quầy trên bản cuối (BR-38, BR-39, AC-05) =================

    [Fact]
    public async Task BE_311_AC_05_BR_38_BR_39_ConcurrentReserveAndCounterBorrowLastCopy_ExactlyOneWins_ZeroStock()
    {
        var (book, copies) = await AddBookAsync(1);
        var bookId = IdConversion.ToContract(book.BookId);

        var responses = await Concurrent.SendTogetherAsync(
            () => ReaderClient(0).PostAsJsonAsync("/api/reservations", new CreateReservationRequest { BookId = bookId }, Web),
            () => PostLoansAsync(LibrarianClient(0), _readers[1].Code, copies[0].BookCopyId));

        Assert.Single(responses, r => r.StatusCode == HttpStatusCode.Created);
        Assert.Single(responses, r => r.StatusCode == HttpStatusCode.Conflict);

        await using var db = NewDb();
        Assert.Equal(0, await db.Books.Where(b => b.BookId == book.BookId).Select(b => b.AvailableCopies).SingleAsync());
        await AssertLoanInvariantsAsync(db, book.BookId);
    }

    // ================= 6. Trả sách đồng thời Good & Damaged+Overdue (AC-04, BR-09, BR-18, BR-38) =================

    [Fact]
    public async Task BE_311_AC_04_BR_09_BR_18_BR_38_ConcurrentDoubleReturn_GoodAndDamagedOverdue_One200_One409_SingleFineAndStock()
    {
        // Case A: Trả Good song song
        var (bookGood, copiesGood) = await AddBookAsync(1);
        var borrowGood = await PostLoansAsync(LibrarianClient(0), _readers[0].Code, copiesGood[0].BookCopyId);
        var goodLoan = (await borrowGood.Content.ReadFromJsonAsync<CreateLoansResponse>(Web))!.Loans.Single();

        var goodResponses = await Concurrent.SendTogetherAsync(
            () => PostReturnAsync(LibrarianClient(0), goodLoan.LoanId, ReturnCondition.Good, cashCollected: false),
            () => PostReturnAsync(LibrarianClient(1), goodLoan.LoanId, ReturnCondition.Good, cashCollected: false));

        Assert.Single(goodResponses, r => r.StatusCode == HttpStatusCode.OK);
        var goodConflict = Assert.Single(goodResponses, r => r.StatusCode == HttpStatusCode.Conflict);
        Assert.Equal(ApiErrorCodes.LoanAlreadyReturned, (await ReadErrorAsync(goodConflict)).Code);

        // Case B: Trả Damaged + quá hạn + thu tiền mặt song song
        var (bookDamaged, copiesDamaged) = await AddBookAsync(1);
        Loan overdueLoan;
        await using (var db = NewDb())
        {
            var c = await db.BookCopies.SingleAsync(x => x.BookCopyId == copiesDamaged[0].BookCopyId);
            c.Status = CopyStatus.Borrowed;
            var b = await db.Books.SingleAsync(x => x.BookId == bookDamaged.BookId);
            b.AvailableCopies = 0;

            var past = DateTimeOffset.UtcNow.AddDays(-20);
            overdueLoan = Seed.NewLoan(_readers[1].Id, c.BookCopyId, past);
            overdueLoan.DueDate = past.AddDays(14); // quá hạn 6 ngày
            db.Loans.Add(overdueLoan);
            await db.SaveChangesAsync();
        }

        var damagedResponses = await Concurrent.SendTogetherAsync(
            () => PostReturnAsync(LibrarianClient(0), overdueLoan.LoanId, ReturnCondition.Damaged, cashCollected: true),
            () => PostReturnAsync(LibrarianClient(1), overdueLoan.LoanId, ReturnCondition.Damaged, cashCollected: true));

        Assert.Single(damagedResponses, r => r.StatusCode == HttpStatusCode.OK);
        var damagedConflict = Assert.Single(damagedResponses, r => r.StatusCode == HttpStatusCode.Conflict);
        Assert.Equal(ApiErrorCodes.LoanAlreadyReturned, (await ReadErrorAsync(damagedConflict)).Code);

        await using (var db = NewDb())
        {
            var b1 = await db.Books.SingleAsync(x => x.BookId == bookGood.BookId);
            Assert.Equal(1, b1.AvailableCopies);

            var b2 = await db.Books.SingleAsync(x => x.BookId == bookDamaged.BookId);
            Assert.Equal(0, b2.AvailableCopies);
            var c2 = await db.BookCopies.SingleAsync(x => x.BookCopyId == copiesDamaged[0].BookCopyId);
            Assert.Equal(CopyStatus.Withdrawn, c2.Status);

            var fines = await db.Fines.Where(f => f.LoanId == overdueLoan.LoanId).ToListAsync();
            Assert.Equal(2, fines.Count); // Overdue + Damaged, không nhân đôi
            Assert.All(fines, f => Assert.Equal(FineStatus.Paid, f.Status));

            var audits = await db.AuditLogs
                .Where(a => a.Action == AuditActions.FineCollected && a.EntityType == "Fine")
                .ToListAsync();
            Assert.Equal(2, audits.Count);

            await AssertLoanInvariantsAsync(db, bookGood.BookId, bookDamaged.BookId);
        }
    }

    // ================= 7. Gia hạn đồng thời cùng 1 phiếu (BR-03, BR-38) =================

    [Fact]
    public async Task BE_311_BR_03_BR_38_ConcurrentDoubleRenew_One200_One409_DueDateExtendedOnce()
    {
        var (book, copies) = await AddBookAsync(1);
        var borrowResp = await PostLoansAsync(LibrarianClient(0), _readers[0].Code, copies[0].BookCopyId);
        var created = (await borrowResp.Content.ReadFromJsonAsync<CreateLoansResponse>(Web))!.Loans.Single();

        var responses = await Concurrent.SendTogetherAsync(
            () => ReaderClient(0).PostAsync($"/api/loans/{created.LoanId}/renew", null),
            () => ReaderClient(0).PostAsync($"/api/loans/{created.LoanId}/renew", null));

        Assert.Single(responses, r => r.StatusCode == HttpStatusCode.OK);
        var conflict = Assert.Single(responses, r => r.StatusCode == HttpStatusCode.Conflict);
        Assert.Equal(ApiErrorCodes.RenewalLimitReached, (await ReadErrorAsync(conflict)).Code);

        await using var db = NewDb();
        var saved = await db.Loans.SingleAsync(l => l.LoanId == created.LoanId);
        Assert.Equal(1, saved.RenewCount);
        Assert.Equal(created.DueDate.AddDays(7), saved.DueDate);
        await AssertLoanInvariantsAsync(db, book.BookId);
    }

    // ================= 8. Gia hạn song song Trả sách trên cùng 1 phiếu (AC-04, BR-03, BR-38) =================

    [Fact]
    public async Task BE_311_AC_04_BR_03_BR_38_ConcurrentRenewAndReturn_NoDeadlock_LoanEndsReturned()
    {
        var (book, copies) = await AddBookAsync(1);
        var borrowResp = await PostLoansAsync(LibrarianClient(0), _readers[0].Code, copies[0].BookCopyId);
        var created = (await borrowResp.Content.ReadFromJsonAsync<CreateLoansResponse>(Web))!.Loans.Single();

        var responses = await Concurrent.SendTogetherAsync(
            () => ReaderClient(0).PostAsync($"/api/loans/{created.LoanId}/renew", null),
            () => PostReturnAsync(LibrarianClient(0), created.LoanId, ReturnCondition.Good, cashCollected: false));

        var renewResp = responses[0];
        var returnResp = responses[1];
        Assert.Equal(HttpStatusCode.OK, returnResp.StatusCode);

        if (renewResp.StatusCode != HttpStatusCode.OK)
        {
            Assert.Equal(HttpStatusCode.Conflict, renewResp.StatusCode);
            Assert.Equal(ApiErrorCodes.LoanAlreadyReturned, (await ReadErrorAsync(renewResp)).Code);
        }

        await using var db = NewDb();
        var savedLoan = await db.Loans.SingleAsync(l => l.LoanId == created.LoanId);
        Assert.Equal(LoanStatus.Returned, savedLoan.Status);
        var savedBook = await db.Books.SingleAsync(b => b.BookId == book.BookId);
        Assert.Equal(1, savedBook.AvailableCopies);
        await AssertLoanInvariantsAsync(db, book.BookId);
    }

    // ================= 9. Gia hạn song song Đặt giữ của độc giả khác trên cùng đầu sách (BR-03, BR-38) =================

    [Fact]
    public async Task BE_311_BR_03_BR_38_ConcurrentRenewAndOtherReaderReserve_NoDeadlock_Consistent()
    {
        var (book, copies) = await AddBookAsync(2);
        var borrowResp = await PostLoansAsync(LibrarianClient(0), _readers[0].Code, copies[0].BookCopyId);
        var created = (await borrowResp.Content.ReadFromJsonAsync<CreateLoansResponse>(Web))!.Loans.Single();

        var responses = await Concurrent.SendTogetherAsync(
            () => ReaderClient(0).PostAsync($"/api/loans/{created.LoanId}/renew", null),
            () => ReaderClient(1).PostAsJsonAsync("/api/reservations", new CreateReservationRequest { BookId = IdConversion.ToContract(book.BookId) }, Web));

        var renewResp = responses[0];
        var reserveResp = responses[1];

        Assert.Equal(HttpStatusCode.Created, reserveResp.StatusCode);
        if (renewResp.StatusCode != HttpStatusCode.OK)
        {
            Assert.Equal(HttpStatusCode.Conflict, renewResp.StatusCode);
            Assert.Equal(ApiErrorCodes.BookReservedByOthers, (await ReadErrorAsync(renewResp)).Code);
        }

        await using var db = NewDb();
        Assert.Equal(0, await db.Books.Where(b => b.BookId == book.BookId).Select(b => b.AvailableCopies).SingleAsync());
        await AssertLoanInvariantsAsync(db, book.BookId);
    }

    // ===== Ngày 10 (Role C): các cặp tranh chấp khác thao tác chưa có test (job nền × thao tác tại quầy, thu phạt × gia hạn) =====

    /// <summary>Đơn Confirmed của <paramref name="readerIndex"/> đã quá hạn giữ nhưng job chưa chạy: bản sao vẫn Reserved, kho 0.</summary>
    private async Task<(Book Book, long CopyId, long ReservationId)> AddOverdueConfirmedReservationAsync(int readerIndex)
    {
        await using var db = NewDb();
        var (book, copies) = await Seed.AddBookWithCopiesAsync(db, 1);
        copies[0].Status = CopyStatus.Reserved;
        book.AvailableCopies = 0;

        var reservation = Seed.NewReservation(_readers[readerIndex].Id, book.BookId, copies[0].BookCopyId, DateTimeOffset.UtcNow.AddDays(-3));
        reservation.Status = ReservationStatus.Confirmed;
        reservation.ConfirmedAt = reservation.ReservedAt.AddHours(1);
        reservation.ExpirationDate = DateTimeOffset.UtcNow.AddHours(-1);
        db.Reservations.Add(reservation);
        await db.SaveChangesAsync();
        return (book, copies[0].BookCopyId, reservation.ReservationId);
    }

    private async Task<object?> RunExpireJobAsync()
    {
        await using var scope = _factory.Services.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<CirculationJobRunner>().ExpireReservationsAsync();
    }

    private async Task<object?> RunMarkOverdueJobAsync()
    {
        await using var scope = _factory.Services.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<CirculationJobRunner>().MarkOverdueLoansAsync();
    }

    // ================= 10. Job hết hạn giữ song song Mượn tại quầy bản đó cho độc giả khác (BR-04, BR-09, BR-38) =================

    [Fact]
    public async Task BE_311_AC_04_BR_04_BR_09_BR_38_ExpireJobAndCounterBorrowOfExpiredReservedCopy_RepeatedFiveRounds_StockCountedOnce()
    {
        for (var round = 0; round < 5; round++)
        {
            var (book, copyId, reservationId) = await AddOverdueConfirmedReservationAsync(readerIndex: 0);

            var outcomes = await Concurrent.RunTogetherAsync<object?>(
                RunExpireJobAsync,
                async () => await PostLoansAsync(LibrarianClient(0), _readers[1].Code, copyId));
            var borrow = Assert.IsType<HttpResponseMessage>(outcomes[1]);

            await using var db = NewDb();
            Assert.Equal(ReservationStatus.Expired, (await db.Reservations.SingleAsync(r => r.ReservationId == reservationId)).Status);
            var copy = await db.BookCopies.SingleAsync(c => c.BookCopyId == copyId);
            var stock = await db.Books.Where(b => b.BookId == book.BookId).Select(b => b.AvailableCopies).SingleAsync();

            if (borrow.StatusCode == HttpStatusCode.Created)
            {
                // Job hoàn kho trước (0 → 1), mượn tại quầy trừ lại (1 → 0): không cộng hai lần, không âm.
                Assert.Equal(CopyStatus.Borrowed, copy.Status);
                Assert.Equal(0, stock);
                Assert.Null((await db.Loans.SingleAsync(l => l.BookCopyId == copyId)).ReservationId);
            }
            else
            {
                // Mượn khóa bản sao trước khi job hoàn kho: bản còn Reserved nên bị từ chối; sau đó job trả bản về kho.
                Assert.Equal(HttpStatusCode.Conflict, borrow.StatusCode);
                Assert.Equal(ApiErrorCodes.CopyNotAvailable, (await ReadErrorAsync(borrow)).Code);
                Assert.Equal(CopyStatus.Available, copy.Status);
                Assert.Equal(1, stock);
                Assert.False(await db.Loans.AnyAsync(l => l.BookCopyId == copyId));
            }

            await AssertLoanInvariantsAsync(db, book.BookId);
        }
    }

    // ================= 11. Job hết hạn giữ song song Chủ đơn tới quầy mượn khi đơn vừa quá hạn (BR-04, BR-13, BR-38) =================

    [Fact]
    public async Task BE_311_AC_04_BR_04_BR_13_BR_38_ExpireJobAndOwnerBorrowAfterHoldExpired_Borrow409_StockRestoredOnce()
    {
        var (book, copyId, reservationId) = await AddOverdueConfirmedReservationAsync(readerIndex: 0);

        var outcomes = await Concurrent.RunTogetherAsync<object?>(
            RunExpireJobAsync,
            async () => await PostLoansAsync(LibrarianClient(0), _readers[0].Code, copyId));
        var borrow = Assert.IsType<HttpResponseMessage>(outcomes[1]);

        // Dù ai lấy khóa trước: đơn đã quá ExpiresAt nên không được hoàn tất (BR-04), mà job cũng không để bản sao "lơ lửng".
        // Nếu job xong trước, bản về Available rồi mượn tại quầy (201) cũng hợp lệ; khi đó phiếu không gắn với đơn đã hết hạn.
        await using var db = NewDb();
        Assert.Equal(ReservationStatus.Expired, (await db.Reservations.SingleAsync(r => r.ReservationId == reservationId)).Status);
        if (borrow.StatusCode == HttpStatusCode.Created)
        {
            Assert.Null((await db.Loans.SingleAsync(l => l.BookCopyId == copyId)).ReservationId);
            Assert.Equal(0, await db.Books.Where(b => b.BookId == book.BookId).Select(b => b.AvailableCopies).SingleAsync());
        }
        else
        {
            Assert.Equal(HttpStatusCode.Conflict, borrow.StatusCode);
            Assert.Equal(ApiErrorCodes.CopyNotAvailable, (await ReadErrorAsync(borrow)).Code);
            Assert.Equal(1, await db.Books.Where(b => b.BookId == book.BookId).Select(b => b.AvailableCopies).SingleAsync());
        }

        Assert.False(await db.Loans.AnyAsync(l => l.ReservationId == reservationId));
        await AssertLoanInvariantsAsync(db, book.BookId);
    }

    // ================= 12. Job đánh dấu quá hạn song song Gia hạn phiếu đã quá hạn (BR-03, BR-17, BR-38) =================

    [Fact]
    public async Task BE_311_BR_03_BR_17_BR_38_MarkOverdueJobAndRenewOfOverdueLoan_Renew409LoanOverdue_DueDateUnchanged()
    {
        var (book, copies) = await AddBookAsync(1);
        Loan loan;
        await using (var db = NewDb())
        {
            var copy = await db.BookCopies.SingleAsync(c => c.BookCopyId == copies[0].BookCopyId);
            copy.Status = CopyStatus.Borrowed;
            (await db.Books.SingleAsync(b => b.BookId == book.BookId)).AvailableCopies = 0;

            loan = Seed.NewLoan(_readers[0].Id, copy.BookCopyId, DateTimeOffset.UtcNow.AddDays(-10));
            loan.DueDate = DateTimeOffset.UtcNow.AddDays(-3); // quá hạn theo ngày lịch Việt Nam, job chưa chạy: vẫn Borrowed
            db.Loans.Add(loan);
            await db.SaveChangesAsync();
        }

        var outcomes = await Concurrent.RunTogetherAsync<object?>(
            RunMarkOverdueJobAsync,
            async () => await ReaderClient(0).PostAsync($"/api/loans/{loan.LoanId}/renew", null));
        var renew = Assert.IsType<HttpResponseMessage>(outcomes[1]);

        Assert.Equal(HttpStatusCode.Conflict, renew.StatusCode);
        Assert.Equal(ApiErrorCodes.LoanOverdue, (await ReadErrorAsync(renew)).Code);

        await using (var db = NewDb())
        {
            var saved = await db.Loans.SingleAsync(l => l.LoanId == loan.LoanId);
            Assert.Equal(LoanStatus.Overdue, saved.Status);
            Assert.Equal(0, saved.RenewCount);
            Assert.Equal(loan.DueDate, saved.DueDate, TimeSpan.FromMilliseconds(1)); // timestamptz lưu tới micro giây
            await AssertLoanInvariantsAsync(db, book.BookId);
        }
    }

    // ================= 13. Thu phạt song song Gia hạn của chính độc giả đang nợ (BR-03, BR-16, BR-38) =================

    [Fact]
    public async Task BE_311_BR_03_BR_16_BR_38_CollectFineAndRenew_RepeatedFiveRounds_FinePaidOnce_RenewOkOr409UnpaidFines()
    {
        for (var round = 0; round < 5; round++)
        {
            var reader = round % _readers.Count;
            var (book, copies) = await AddBookAsync(2);
            var borrow = await PostLoansAsync(LibrarianClient(0), _readers[reader].Code, copies[0].BookCopyId);
            Assert.Equal(HttpStatusCode.Created, borrow.StatusCode);
            var open = (await borrow.Content.ReadFromJsonAsync<CreateLoansResponse>(Web))!.Loans.Single();

            long fineId;
            await using (var db = NewDb())
            {
                var now = DateTimeOffset.UtcNow;
                var returned = Seed.NewLoan(_readers[reader].Id, copies[1].BookCopyId, now.AddDays(-12));
                returned.DueDate = now.AddDays(-5);
                returned.ReturnDate = now.AddDays(-2);
                returned.ReturnCondition = ReturnCondition.Good;
                returned.Status = LoanStatus.Returned;
                db.Loans.Add(returned);
                await db.SaveChangesAsync();

                var fine = new Fine
                {
                    LoanId = returned.LoanId,
                    FineType = FineType.Overdue,
                    OverdueDays = 3,
                    Amount = 15_000m,
                    Reason = "Trả sách quá hạn 3 ngày",
                    Status = FineStatus.Unpaid,
                    AssessedAt = now.AddDays(-2)
                };
                db.Fines.Add(fine);
                await db.SaveChangesAsync();
                fineId = fine.FineId;
            }

            var responses = await Concurrent.SendTogetherAsync(
                () => LibrarianClient(1).PutAsync($"/api/fines/{fineId}/collect", null),
                () => ReaderClient(reader).PostAsync($"/api/loans/{open.LoanId}/renew", null));
            var (collect, renew) = (responses[0], responses[1]);

            Assert.Equal(HttpStatusCode.OK, collect.StatusCode);
            await using (var db = NewDb())
            {
                var saved = await db.Loans.SingleAsync(l => l.LoanId == open.LoanId);
                if (renew.StatusCode == HttpStatusCode.OK)
                {
                    Assert.Equal(1, saved.RenewCount);
                    Assert.Equal(open.DueDate.AddDays(7), saved.DueDate);
                }
                else
                {
                    // Gia hạn đọc nợ trước khi khoản thu commit: bị chặn đúng BR-03 (3), phiếu không đổi.
                    Assert.Equal(HttpStatusCode.Conflict, renew.StatusCode);
                    Assert.Equal(ApiErrorCodes.ReaderHasUnpaidFines, (await ReadErrorAsync(renew)).Code);
                    Assert.Equal(0, saved.RenewCount);
                    Assert.Equal(open.DueDate, saved.DueDate);
                }

                var savedFine = await db.Fines.SingleAsync(f => f.FineId == fineId);
                Assert.Equal(FineStatus.Paid, savedFine.Status);
                Assert.Equal(1, await db.AuditLogs.CountAsync(a => a.Action == AuditActions.FineCollected && a.EntityId == savedFine.FineId.ToString()));
                await AssertLoanInvariantsAsync(db, book.BookId);
            }
        }
    }
}

