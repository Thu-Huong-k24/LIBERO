using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using LIBERO.Api.Auditing;
using LIBERO.Api.Data;
using LIBERO.Api.Data.Entities;
using LIBERO.Api.Persistence;
using LIBERO.Api.Tests.Infrastructure;
using LIBERO.Contracts.Books;
using LIBERO.Contracts.Common;
using LIBERO.Contracts.Loans;
using LIBERO.Contracts.Reservations;
using LIBERO.Contracts.Users;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace LIBERO.Api.Tests.Loans;

/// <summary>
/// BE-302 (phần DB, #33): <c>POST /api/loans</c> trên PostgreSQL thật
/// (FR-DESK-01/02/03, BR-01, BR-02, BR-07, BR-09, BR-12, BR-13, BR-32, BR-36, BR-38, BR-39, D-03, D-04, AC-03, AC-05).
/// </summary>
[Collection(PostgresFixture.CollectionName)]
public class CreateLoansEndpointsTests(PostgresFixture postgres) : IAsyncLifetime
{
    private static readonly JsonSerializerOptions Web = new(JsonSerializerDefaults.Web);
    private const string Url = "/api/loans";

    private string _connectionString = null!;
    private PostgresApiFactory _factory = null!;
    private int _librarianId;
    private int _librarian2Id;
    private int _adminId;
    private int _readerId;
    private string _readerCode = null!;
    private int _reader2Id;
    private string _reader2Code = null!;

    public async Task InitializeAsync()
    {
        _connectionString = await postgres.CreateMigratedDatabaseAsync();
        _factory = new PostgresApiFactory(_connectionString);

        await using var db = NewDb();
        var librarian = Seed.NewUser(UserRole.Librarian);
        var librarian2 = Seed.NewUser(UserRole.Librarian);
        var admin = Seed.NewUser(UserRole.Admin);
        var reader = Seed.NewUser(UserRole.Reader);
        var reader2 = Seed.NewUser(UserRole.Reader);
        db.Users.AddRange(librarian, librarian2, admin, reader, reader2);
        await db.SaveChangesAsync();

        _librarianId = IdConversion.ToContract(librarian.UserId);
        _librarian2Id = IdConversion.ToContract(librarian2.UserId);
        _adminId = IdConversion.ToContract(admin.UserId);
        _readerId = IdConversion.ToContract(reader.UserId);
        _readerCode = reader.UserCode;
        _reader2Id = IdConversion.ToContract(reader2.UserId);
        _reader2Code = reader2.UserCode;
    }

    public async Task DisposeAsync() => await _factory.DisposeAsync();

    private LiberoDbContext NewDb() => PostgresFixture.NewContext(_connectionString);

    private HttpClient Librarian(int? id = null) => _factory.CreateClient().AsRole(UserRole.Librarian, id ?? _librarianId);

    private static Task<HttpResponseMessage> Post(HttpClient client, string userCode, params long[] copyIds)
        => client.PostAsJsonAsync(Url, new CreateLoansRequest
        {
            UserCode = userCode,
            BookCopyIds = copyIds.Select(IdConversion.ToContract).ToList()
        }, Web);

    private static async Task<ApiError> ErrorOf(HttpResponseMessage response)
        => await response.Content.ReadFromJsonAsync<ApiError>(Web) ?? throw new InvalidOperationException("Không đọc được ApiError.");

    private static async Task<CreateLoansResponse> BodyOf(HttpResponseMessage response)
        => await response.Content.ReadFromJsonAsync<CreateLoansResponse>(Web) ?? throw new InvalidOperationException("Không đọc được CreateLoansResponse.");

    private async Task<(Book Book, List<BookCopy> Copies)> NewBookAsync(int copies = 1)
    {
        await using var db = NewDb();
        return await Seed.AddBookWithCopiesAsync(db, copies);
    }

    private async Task<int> AvailableOf(long bookId)
    {
        await using var db = NewDb();
        return await db.Books.Where(b => b.BookId == bookId).Select(b => b.AvailableCopies).SingleAsync();
    }

    private async Task<int> LoanCountOf(long userId)
    {
        await using var db = NewDb();
        return await db.Loans.CountAsync(l => l.UserId == userId);
    }

    /// <summary>Tạo <paramref name="count"/> phiếu đang mượn có sẵn (đã trừ tồn) cho độc giả.</summary>
    private async Task SeedOpenLoansAsync(int readerId, int count, DateTimeOffset? dueDate = null)
    {
        for (var i = 0; i < count; i++)
        {
            var (book, copies) = await NewBookAsync();
            await using var db = NewDb();
            var copy = await db.BookCopies.SingleAsync(c => c.BookCopyId == copies[0].BookCopyId);
            copy.Status = CopyStatus.Borrowed;
            var b = await db.Books.SingleAsync(x => x.BookId == book.BookId);
            b.AvailableCopies = 0;
            var due = dueDate ?? DateTimeOffset.UtcNow.AddDays(11);
            db.Loans.Add(new Loan
            {
                UserId = readerId,
                BookCopyId = copy.BookCopyId,
                BorrowDate = due.AddDays(-14), // ck_loan_dates: hạn không được trước ngày mượn
                DueDate = due
            });
            await db.SaveChangesAsync();
        }
    }

    /// <summary>Đặt giữ có sẵn: bản sao → Reserved, tồn −1, đơn ở trạng thái chỉ định.</summary>
    private async Task<long> SeedReservationAsync(
        long readerId, Book book, BookCopy copy, ReservationStatus status, TimeSpan? expiresIn = null)
    {
        await using var db = NewDb();
        var entity = await db.BookCopies.SingleAsync(c => c.BookCopyId == copy.BookCopyId);
        entity.Status = CopyStatus.Reserved;
        var b = await db.Books.SingleAsync(x => x.BookId == book.BookId);
        b.AvailableCopies -= 1;

        var reservation = Seed.NewReservation(readerId, book.BookId, copy.BookCopyId);
        reservation.Status = status;
        reservation.ExpirationDate = DateTimeOffset.UtcNow.Add(expiresIn ?? TimeSpan.FromHours(24));
        if (status == ReservationStatus.Confirmed)
        {
            reservation.ConfirmedBy = _librarianId;
            reservation.ConfirmedAt = DateTimeOffset.UtcNow;
        }
        db.Reservations.Add(reservation);
        await db.SaveChangesAsync();
        return reservation.ReservationId;
    }

    // ================= Happy path =================

    [Fact]
    public async Task FR_DESK_02_BR_02_BR_09_Create_TwoBooks_Returns201_WithDtoInRequestOrder()
    {
        var (book1, copies1) = await NewBookAsync(2);
        var (book2, copies2) = await NewBookAsync(1);
        var before = DateTimeOffset.UtcNow;

        // Thứ tự yêu cầu cố ý đảo (id lớn trước) để kiểm tra danh sách trả về theo thứ tự yêu cầu.
        var response = await Post(Librarian(), _readerCode, copies2[0].BookCopyId, copies1[0].BookCopyId);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var loans = (await BodyOf(response)).Loans;
        Assert.Equal(2, loans.Count);
        Assert.Equal(copies2[0].Barcode, loans[0].Barcode);
        Assert.Equal(copies1[0].Barcode, loans[1].Barcode);

        var first = loans[0];
        Assert.Matches(@"^TX-\d{4,}$", first.LoanCode);
        Assert.Equal(_readerCode, first.ReaderUserCode);
        Assert.Equal(book2.Title, first.BookTitle);
        Assert.Equal(book2.Isbn, first.Isbn);
        Assert.Equal(LoanStatus.Borrowed, first.Status);
        Assert.Equal(0, first.RenewCount);
        Assert.Equal(0, first.OverdueDays);
        Assert.Equal(0m, first.FineAmount);
        Assert.True(first.CanRenew);
        Assert.Null(first.ReturnDate);
        Assert.InRange(first.BorrowDate, before.AddSeconds(-5), DateTimeOffset.UtcNow.AddSeconds(5));
        Assert.Equal(first.BorrowDate.AddDays(14), first.DueDate); // BR-02

        await using var db = NewDb();
        var rows = await db.Loans.Where(l => l.UserId == _readerId).ToListAsync();
        Assert.Equal(2, rows.Count);
        Assert.All(rows, l =>
        {
            Assert.Equal(LoanStatus.Borrowed, l.Status);
            Assert.Equal(_librarianId, l.LibrarianId); // danh tính thủ thư lấy từ JWT
            Assert.Null(l.ReservationId);
        });

        var copyStatuses = await db.BookCopies
            .Where(c => c.BookCopyId == copies1[0].BookCopyId || c.BookCopyId == copies2[0].BookCopyId)
            .Select(c => c.Status).ToListAsync();
        Assert.All(copyStatuses, s => Assert.Equal(CopyStatus.Borrowed, s));
        Assert.Equal(1, await AvailableOf(book1.BookId)); // BR-09: 2 → 1
        Assert.Equal(0, await AvailableOf(book2.BookId)); // 1 → 0
    }

    [Fact]
    public async Task FR_DESK_02_BR_36_Create_WritesOneAuditRowPerLoan_WithActor()
    {
        var (_, copies) = await NewBookAsync(2);
        var (_, copies2) = await NewBookAsync(1);

        var response = await Post(Librarian(), _readerCode, copies[0].BookCopyId, copies2[0].BookCopyId);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var codes = (await BodyOf(response)).Loans.Select(l => l.LoanCode).ToList();

        await using var db = NewDb();
        var logs = await db.AuditLogs.Where(a => a.Action == AuditActions.LoanCreated && codes.Contains(a.EntityId!)).ToListAsync();
        Assert.Equal(2, logs.Count);
        Assert.All(logs, a =>
        {
            Assert.Equal("Loan", a.EntityType);
            Assert.Equal(_librarianId, (int)a.UserId!.Value);
        });
    }

    // ================= 401 / 403 =================

    [Fact]
    public async Task BE_302_BR_41_Create_WithoutToken_Returns401_AndCreatesNothing()
    {
        var (_, copies) = await NewBookAsync();

        var response = await Post(_factory.CreateClient(), _readerCode, copies[0].BookCopyId);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.Equal(401, (await ErrorOf(response)).Status);
        Assert.Equal(0, await LoanCountOf(_readerId));
    }

    [Theory]
    [InlineData(UserRole.Reader)]
    [InlineData(UserRole.Admin)]
    public async Task BE_302_BR_32_Create_NonLibrarian_Returns403_AndCreatesNothing(UserRole role)
    {
        var (_, copies) = await NewBookAsync();
        var client = _factory.CreateClient().AsRole(role, role == UserRole.Reader ? _readerId : _adminId);

        var response = await Post(client, _readerCode, copies[0].BookCopyId);

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        Assert.Equal(403, (await ErrorOf(response)).Status);
        Assert.Equal(0, await LoanCountOf(_readerId));
    }

    // ================= 400 / 404 =================

    [Fact]
    public async Task BE_302_BR_45_Create_EmptyCopyIds_Returns400_WithFieldErrors()
    {
        var response = await Post(Librarian(), _readerCode);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var error = await ErrorOf(response);
        Assert.Equal(ApiErrorCodes.ValidationFailed, error.Code);
        Assert.True(error.FieldErrors!.ContainsKey(nameof(CreateLoansRequest.BookCopyIds)));
    }

    [Fact]
    public async Task BE_302_BR_45_Create_BlankUserCode_Returns400_WithFieldErrors()
    {
        var (_, copies) = await NewBookAsync();

        var response = await Post(Librarian(), "   ", copies[0].BookCopyId);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var error = await ErrorOf(response);
        Assert.Equal(ApiErrorCodes.ValidationFailed, error.Code);
        Assert.True(error.FieldErrors!.ContainsKey(nameof(CreateLoansRequest.UserCode)));
    }

    [Fact]
    public async Task BE_302_BR_45_Create_DuplicateOrNonPositiveCopyIds_Returns400_AndCreatesNothing()
    {
        var (_, copies) = await NewBookAsync();
        var id = copies[0].BookCopyId;

        foreach (var ids in new[] { new[] { id, id }, new[] { id, 0L } })
        {
            var response = await Post(Librarian(), _readerCode, ids);
            Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
            Assert.True((await ErrorOf(response)).FieldErrors!.ContainsKey(nameof(CreateLoansRequest.BookCopyIds)));
        }

        Assert.Equal(0, await LoanCountOf(_readerId));
    }

    [Fact]
    public async Task FR_DESK_01_Create_UnknownReader_Returns404()
    {
        var (_, copies) = await NewBookAsync();

        var response = await Post(Librarian(), "KHONG-CO", copies[0].BookCopyId);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task FR_DESK_02_Create_UnknownCopy_Returns404_AndRollsBackTheRest()
    {
        var (book, copies) = await NewBookAsync(2);

        var response = await Post(Librarian(), _readerCode, copies[0].BookCopyId, 999_999_999L);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Equal(0, await LoanCountOf(_readerId));
        Assert.Equal(2, await AvailableOf(book.BookId));
    }

    // ================= 409: điều kiện độc giả (BR-07, BR-01, D-04) =================

    [Fact]
    public async Task FR_DESK_01_BR_01_Create_ExceedingLimit_Returns409_LoanLimitExceeded()
    {
        await SeedOpenLoansAsync(_readerId, 4);
        var (_, a) = await NewBookAsync();
        var (_, b) = await NewBookAsync();

        var response = await Post(Librarian(), _readerCode, a[0].BookCopyId, b[0].BookCopyId); // 4 + 2 > 5

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Equal(ApiErrorCodes.LoanLimitExceeded, (await ErrorOf(response)).Code);
        Assert.Equal(4, await LoanCountOf(_readerId));
    }

    [Fact]
    public async Task FR_DESK_01_BR_01_Create_ExactlyFillingTheLimit_Succeeds()
    {
        await SeedOpenLoansAsync(_readerId, 4);
        var (_, a) = await NewBookAsync();

        var response = await Post(Librarian(), _readerCode, a[0].BookCopyId); // 4 + 1 = 5, đúng hạn mức

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
    }

    [Fact]
    public async Task FR_DESK_01_BR_07_Create_UnpaidFines_Returns409()
    {
        await SeedOpenLoansAsync(_readerId, 1);
        await using (var db = NewDb())
        {
            var loan = await db.Loans.FirstAsync(l => l.UserId == _readerId);
            db.Fines.Add(new Fine
            {
                LoanId = loan.LoanId, FineType = FineType.Overdue, OverdueDays = 2, Amount = 10_000m,
                Reason = "Kiểm thử", Status = FineStatus.Unpaid, AssessedAt = DateTimeOffset.UtcNow
            });
            await db.SaveChangesAsync();
        }
        var (_, a) = await NewBookAsync();

        var response = await Post(Librarian(), _readerCode, a[0].BookCopyId);

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Equal(ApiErrorCodes.ReaderHasUnpaidFines, (await ErrorOf(response)).Code);
    }

    [Fact]
    public async Task FR_DESK_01_BR_07_Create_OverdueLoan_Returns409()
    {
        await SeedOpenLoansAsync(_readerId, 1, dueDate: DateTimeOffset.UtcNow.AddDays(-3));
        var (_, a) = await NewBookAsync();

        var response = await Post(Librarian(), _readerCode, a[0].BookCopyId);

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Equal(ApiErrorCodes.ReaderHasOverdueLoans, (await ErrorOf(response)).Code);
    }

    [Fact]
    public async Task FR_DESK_01_BR_07_D_04_Create_LockedReader_Returns409_AccountLocked()
    {
        await using (var db = NewDb())
        {
            var reader = await db.Users.SingleAsync(u => u.UserId == _readerId);
            reader.Status = UserStatus.Locked;
            reader.LockReason = "Khóa kiểm thử";
            reader.LockedAt = DateTimeOffset.UtcNow;
            await db.SaveChangesAsync();
        }
        var (_, a) = await NewBookAsync();

        var response = await Post(Librarian(), _readerCode, a[0].BookCopyId);

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Equal(ApiErrorCodes.AccountLocked, (await ErrorOf(response)).Code);
    }

    // ================= 409: bản sao (BR-07 điều kiện 1, BR-13) =================

    [Fact]
    public async Task FR_DESK_02_BR_38_Create_OneUnavailableCopy_Returns409_AndNothingIsCreated()
    {
        var (bookGood, good) = await NewBookAsync();
        var (_, taken) = await NewBookAsync();
        await using (var db = NewDb())
        {
            var copy = await db.BookCopies.SingleAsync(c => c.BookCopyId == taken[0].BookCopyId);
            copy.Status = CopyStatus.Borrowed;
            await db.SaveChangesAsync();
        }

        var response = await Post(Librarian(), _readerCode, good[0].BookCopyId, taken[0].BookCopyId);

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Equal(ApiErrorCodes.CopyNotAvailable, (await ErrorOf(response)).Code);
        Assert.Equal(0, await LoanCountOf(_readerId)); // UC-10 [E6]: hoặc tất cả hoặc không phiếu nào
        Assert.Equal(1, await AvailableOf(bookGood.BookId));
        await using var check = NewDb();
        Assert.Equal(CopyStatus.Available,
            await check.BookCopies.Where(c => c.BookCopyId == good[0].BookCopyId).Select(c => c.Status).SingleAsync());
    }

    [Fact]
    public async Task FR_DESK_02_BR_13_BR_09_Create_FromOwnConfirmedReservation_CompletesIt_AndKeepsStock()
    {
        var (book, copies) = await NewBookAsync(3);
        var reservationId = await SeedReservationAsync(_readerId, book, copies[0], ReservationStatus.Confirmed);
        Assert.Equal(2, await AvailableOf(book.BookId));

        var response = await Post(Librarian(), _readerCode, copies[0].BookCopyId);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        Assert.Equal(2, await AvailableOf(book.BookId)); // BR-09: mượn từ đơn không trừ lần hai

        await using var db = NewDb();
        var reservation = await db.Reservations.SingleAsync(r => r.ReservationId == reservationId);
        Assert.Equal(ReservationStatus.Completed, reservation.Status);
        Assert.NotNull(reservation.ClosedAt);
        var loan = await db.Loans.SingleAsync(l => l.UserId == _readerId);
        Assert.Equal(reservationId, loan.ReservationId);
        Assert.Equal(CopyStatus.Borrowed,
            await db.BookCopies.Where(c => c.BookCopyId == copies[0].BookCopyId).Select(c => c.Status).SingleAsync());
    }

    [Theory]
    [InlineData(false)] // giữ cho độc giả khác
    [InlineData(true)]  // của chính độc giả nhưng còn Pending (chưa xác nhận)
    public async Task FR_DESK_02_BR_13_Create_ReservedCopyNotBorrowable_Returns409_AndLeavesReservationUntouched(bool ownButPending)
    {
        var (book, copies) = await NewBookAsync(2);
        var status = ownButPending ? ReservationStatus.Pending : ReservationStatus.Confirmed;
        var owner = ownButPending ? _readerId : _reader2Id;
        var reservationId = await SeedReservationAsync(owner, book, copies[0], status);

        var response = await Post(Librarian(), _readerCode, copies[0].BookCopyId);

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Equal(ApiErrorCodes.CopyNotAvailable, (await ErrorOf(response)).Code);
        await using var db = NewDb();
        Assert.Equal(status, await db.Reservations.Where(r => r.ReservationId == reservationId).Select(r => r.Status).SingleAsync());
        Assert.Equal(CopyStatus.Reserved,
            await db.BookCopies.Where(c => c.BookCopyId == copies[0].BookCopyId).Select(c => c.Status).SingleAsync());
        Assert.Equal(0, await LoanCountOf(_readerId));
    }

    // ================= Đồng thời (BR-38, BR-39, AC-05) =================

    [Fact]
    public async Task FR_DESK_02_BR_38_BR_39_Concurrent_TwoReadersSameLastCopy_ExactlyOneSucceeds_OtherGets409()
    {
        var (book, copies) = await NewBookAsync();
        var id = copies[0].BookCopyId;

        var responses = await Concurrent.SendTogetherAsync(
            () => Post(Librarian(_librarianId), _readerCode, id),
            () => Post(Librarian(_librarian2Id), _reader2Code, id));

        Assert.Single(responses, r => r.StatusCode == HttpStatusCode.Created);
        var loser = Assert.Single(responses, r => r.StatusCode == HttpStatusCode.Conflict);
        var code = (await ErrorOf(loser)).Code;
        Assert.True(code is ApiErrorCodes.CopyNotAvailable or ApiErrorCodes.ConcurrencyConflict, $"Mã lỗi: {code}");

        await using var db = NewDb();
        Assert.Equal(1, await db.Loans.CountAsync(l => l.BookCopyId == id));
        Assert.Equal(0, await AvailableOf(book.BookId)); // không âm
    }

    [Fact]
    public async Task FR_DESK_02_BR_01_BR_38_Concurrent_SameReaderDifferentCopies_CannotExceedLimit()
    {
        await SeedOpenLoansAsync(_readerId, 4);
        var (_, a) = await NewBookAsync();
        var (_, b) = await NewBookAsync();

        // Hai phiếu mượn các bản sao KHÁC nhau của cùng độc giả: khóa bản sao không chặn được, chỉ khóa độc giả mới chặn.
        var responses = await Concurrent.SendTogetherAsync(
            () => Post(Librarian(_librarianId), _readerCode, a[0].BookCopyId),
            () => Post(Librarian(_librarian2Id), _readerCode, b[0].BookCopyId));

        Assert.Single(responses, r => r.StatusCode == HttpStatusCode.Created);
        var loser = Assert.Single(responses, r => r.StatusCode == HttpStatusCode.Conflict);
        Assert.Equal(ApiErrorCodes.LoanLimitExceeded, (await ErrorOf(loser)).Code);
        Assert.Equal(5, await LoanCountOf(_readerId));
    }

    [Fact]
    public async Task FR_DESK_02_BR_38_Concurrent_OppositeOrderBaskets_NoDeadlock_StockNeverNegative()
    {
        var (book1, c1) = await NewBookAsync();
        var (book2, c2) = await NewBookAsync();
        var (id1, id2) = (c1[0].BookCopyId, c2[0].BookCopyId);

        // Cùng tập bản sao, thứ tự ngược nhau. Khóa luôn theo BookCopyId tăng dần nên không có vòng chờ.
        var responses = await Concurrent.SendTogetherAsync(
            () => Post(Librarian(_librarianId), _readerCode, id1, id2),
            () => Post(Librarian(_librarian2Id), _reader2Code, id2, id1));

        Assert.Single(responses, r => r.StatusCode == HttpStatusCode.Created);
        Assert.Single(responses, r => r.StatusCode == HttpStatusCode.Conflict);

        await using var db = NewDb();
        Assert.Equal(2, await db.Loans.CountAsync(l => l.BookCopyId == id1 || l.BookCopyId == id2)); // đúng một phiếu cho mỗi bản
        Assert.Equal(0, await AvailableOf(book1.BookId));
        Assert.Equal(0, await AvailableOf(book2.BookId));
    }
}
