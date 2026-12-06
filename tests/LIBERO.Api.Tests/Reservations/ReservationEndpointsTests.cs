using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using LIBERO.Api.Data;
using LIBERO.Api.Data.Entities;
using LIBERO.Api.Notifications;
using LIBERO.Api.Persistence;
using LIBERO.Api.Tests.Infrastructure;
using LIBERO.Contracts.Books;
using LIBERO.Contracts.Common;
using LIBERO.Contracts.Notifications;
using LIBERO.Contracts.Reservations;
using LIBERO.Contracts.Users;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace LIBERO.Api.Tests.Reservations;

/// <summary>
/// BE-301 (phần DB): kiểm thử tích hợp trên PostgreSQL thật cho <c>POST /api/reservations</c>
/// (FR-RES-01, BR-04, BR-05, BR-09, BR-15, BR-21, BR-25, BR-29, BR-32, BR-35, BR-38, BR-39, AC-05, CONTRACT_MAPPING #21).
/// </summary>
[Collection(PostgresFixture.CollectionName)]
public class ReservationEndpointsTests(PostgresFixture postgres) : IAsyncLifetime
{
    private static readonly JsonSerializerOptions Web = new(JsonSerializerDefaults.Web);

    private string _connectionString = null!;
    private PostgresApiFactory _factory = null!;
    private int _readerId;
    private int _otherReaderId;
    private int _lockedReaderId;
    private int _librarianId;
    private int _lockedLibrarianId;
    private int _adminId;
    private int _bookId;
    private int _singleCopyBookId;
    private int _unavailableBookId;
    private int _inactiveBookId;
    private long _firstCopyId;

    public async Task InitializeAsync()
    {
        _connectionString = await postgres.CreateMigratedDatabaseAsync();
        _factory = new PostgresApiFactory(_connectionString);

        await using var db = PostgresFixture.NewContext(_connectionString);

        var reader = Seed.NewUser(UserRole.Reader);
        var otherReader = Seed.NewUser(UserRole.Reader);
        var lockedReader = Seed.NewUser(UserRole.Reader);
        lockedReader.Status = UserStatus.Locked;
        lockedReader.LockReason = "Khóa kiểm thử";
        lockedReader.LockedAt = DateTimeOffset.UtcNow;

        var librarian = Seed.NewUser(UserRole.Librarian);
        var lockedLibrarian = Seed.NewUser(UserRole.Librarian);
        lockedLibrarian.Status = UserStatus.Locked;
        lockedLibrarian.LockReason = "Nghỉ việc";
        lockedLibrarian.LockedAt = DateTimeOffset.UtcNow;

        var admin = Seed.NewUser(UserRole.Admin);

        db.Users.AddRange(reader, otherReader, lockedReader, librarian, lockedLibrarian, admin);
        await db.SaveChangesAsync();

        _readerId = IdConversion.ToContract(reader.UserId);
        _otherReaderId = IdConversion.ToContract(otherReader.UserId);
        _lockedReaderId = IdConversion.ToContract(lockedReader.UserId);
        _librarianId = IdConversion.ToContract(librarian.UserId);
        _lockedLibrarianId = IdConversion.ToContract(lockedLibrarian.UserId);
        _adminId = IdConversion.ToContract(admin.UserId);

        var (book, copies) = await Seed.AddBookWithCopiesAsync(db, copies: 3);
        _bookId = IdConversion.ToContract(book.BookId);
        _firstCopyId = copies.Min(c => c.BookCopyId);

        var (singleBook, _) = await Seed.AddBookWithCopiesAsync(db, copies: 1);
        _singleCopyBookId = IdConversion.ToContract(singleBook.BookId);

        var (emptyBook, emptyCopies) = await Seed.AddBookWithCopiesAsync(db, copies: 1);
        emptyCopies[0].Status = CopyStatus.Borrowed;
        emptyBook.AvailableCopies = 0;
        await db.SaveChangesAsync();
        _unavailableBookId = IdConversion.ToContract(emptyBook.BookId);

        var (inactiveBook, _) = await Seed.AddBookWithCopiesAsync(db, copies: 2);
        inactiveBook.IsActive = false;
        await db.SaveChangesAsync();
        _inactiveBookId = IdConversion.ToContract(inactiveBook.BookId);
    }

    public async Task DisposeAsync() => await _factory.DisposeAsync();

    private LiberoDbContext NewDb() => PostgresFixture.NewContext(_connectionString);

    private Task<HttpResponseMessage> PostReservationAsync(HttpClient client, int bookId)
        => client.PostAsJsonAsync("/api/reservations", new CreateReservationRequest { BookId = bookId }, Web);

    private static async Task<ApiError> ReadErrorAsync(HttpResponseMessage response)
    {
        var error = await response.Content.ReadFromJsonAsync<ApiError>(Web);
        Assert.NotNull(error);
        return error;
    }

    // ================= 401 / 403 / 400 =================

    [Fact]
    public async Task BE_301_BR_41_WithoutToken_Returns401ApiError()
    {
        var response = await PostReservationAsync(_factory.CreateClient(), _bookId);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        var error = await ReadErrorAsync(response);
        Assert.Equal(401, error.Status);
    }

    [Theory]
    [InlineData(UserRole.Librarian)]
    [InlineData(UserRole.Admin)]
    public async Task BE_301_BR_32_BE_301_NonReaderRole_Returns403Forbidden(UserRole role)
    {
        var userId = role == UserRole.Librarian ? _librarianId : _adminId;
        var response = await PostReservationAsync(_factory.CreateClient().AsRole(role, userId), _bookId);

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        var error = await ReadErrorAsync(response);
        Assert.Equal(403, error.Status);
    }

    [Fact]
    public async Task BE_301_BR_29_D_27_LockedReader_Returns403AccountLocked()
    {
        var response = await PostReservationAsync(_factory.CreateClient().AsRole(UserRole.Reader, _lockedReaderId), _bookId);

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        var error = await ReadErrorAsync(response);
        Assert.Equal(403, error.Status);
        Assert.Equal(ApiErrorCodes.AccountLocked, error.Code);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-5)]
    public async Task BE_301_BR_45_InvalidBookId_Returns400WithFieldErrors(int invalidBookId)
    {
        var response = await PostReservationAsync(_factory.CreateClient().AsRole(UserRole.Reader, _readerId), invalidBookId);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var error = await ReadErrorAsync(response);
        Assert.Equal(ApiErrorCodes.ValidationFailed, error.Code);
        Assert.NotNull(error.FieldErrors);
        Assert.True(error.FieldErrors.ContainsKey(nameof(CreateReservationRequest.BookId)));
    }

    [Fact]
    public async Task BE_301_BR_45_MalformedJsonBody_Returns400WithFieldErrors()
    {
        using var content = new StringContent("{", System.Text.Encoding.UTF8, "application/json");
        var response = await _factory.CreateClient().AsRole(UserRole.Reader, _readerId).PostAsync("/api/reservations", content);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var error = await ReadErrorAsync(response);
        Assert.Equal(ApiErrorCodes.ValidationFailed, error.Code);
        Assert.NotNull(error.FieldErrors);
        Assert.NotEmpty(error.FieldErrors);
    }

    // ================= Happy path & DB side effects =================

    [Fact]
    public async Task BE_301_FR_RES_01_BR_04_BR_09_BR_25_Create_Returns201_ReservesLowestCopy_UpdatesStock_AndNotifiesActiveLibrarians()
    {
        var response = await PostReservationAsync(_factory.CreateClient().AsRole(UserRole.Reader, _readerId), _bookId);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var dto = await response.Content.ReadFromJsonAsync<ReservationDto>(Web);
        Assert.NotNull(dto);
        Assert.True(dto.ReservationId > 0);
        Assert.Matches(@"^RS-\d{4,}$", dto.ReservationCode);
        Assert.Equal(_bookId, dto.BookId);
        Assert.Equal(ReservationStatus.Pending, dto.Status);
        Assert.Null(dto.ProcessedAt);
        Assert.Equal(TimeSpan.FromHours(72), dto.ExpirationDate - dto.ReservedAt);
        Assert.False(string.IsNullOrWhiteSpace(dto.BookTitle));
        Assert.False(string.IsNullOrWhiteSpace(dto.ReaderUserCode));
        Assert.False(string.IsNullOrWhiteSpace(dto.ReaderName));
        Assert.False(string.IsNullOrWhiteSpace(dto.CopyBarcode));

        await using var db = NewDb();
        var book = await db.Books.SingleAsync(b => b.BookId == _bookId);
        Assert.Equal(2, book.AvailableCopies);
        Assert.Equal(3, book.TotalCopies);

        var reservedCopy = await db.BookCopies.SingleAsync(c => c.BookCopyId == _firstCopyId);
        Assert.Equal(CopyStatus.Reserved, reservedCopy.Status);
        Assert.Equal(reservedCopy.Barcode, dto.CopyBarcode);

        var row = await db.Reservations.SingleAsync(r => r.ReservationId == dto.ReservationId);
        Assert.Equal(_firstCopyId, row.BookCopyId);
        Assert.Null(row.ClosedAt);
        Assert.Null(row.ConfirmedAt);

        // BR-25: thông báo chỉ gửi cho Librarian đang Active (không gửi Librarian Locked)
        var notifications = await db.Notifications.ToListAsync();
        var notif = Assert.Single(notifications);
        Assert.Equal(_librarianId, notif.UserId);
        Assert.NotEqual(_lockedLibrarianId, notif.UserId);
        Assert.Equal(NotificationTargets.Desk, notif.TargetScreen);
        Assert.Equal(NotificationTargets.DeskReservations, notif.TargetTab);
        Assert.Equal(dto.ReservationCode, notif.TargetRefId);
    }

    [Fact]
    public async Task BE_301_BR_04_BR_35_Create_ReadsReserveHoursFromSystemConfigs_WithoutRetroactiveChange()
    {
        var firstRes = await PostReservationAsync(_factory.CreateClient().AsRole(UserRole.Reader, _readerId), _bookId);
        Assert.Equal(HttpStatusCode.Created, firstRes.StatusCode);
        var first = (await firstRes.Content.ReadFromJsonAsync<ReservationDto>(Web))!;
        Assert.Equal(TimeSpan.FromHours(72), first.ExpirationDate - first.ReservedAt);

        await using (var db = NewDb())
        {
            db.SystemConfigs.Add(new SystemConfig
            {
                ConfigKey = "ReserveHours",
                ConfigValue = "24",
                Description = "Test override",
                IsSecret = false
            });
            await db.SaveChangesAsync();
        }

        var secondRes = await PostReservationAsync(_factory.CreateClient().AsRole(UserRole.Reader, _otherReaderId), _bookId);
        Assert.Equal(HttpStatusCode.Created, secondRes.StatusCode);
        var second = (await secondRes.Content.ReadFromJsonAsync<ReservationDto>(Web))!;
        Assert.Equal(TimeSpan.FromHours(24), second.ExpirationDate - second.ReservedAt);

        await using (var db = NewDb())
        {
            var persistedFirst = await db.Reservations.SingleAsync(r => r.ReservationId == first.ReservationId);
            Assert.Equal(TimeSpan.FromHours(72), persistedFirst.ExpirationDate - persistedFirst.ReservedAt);
        }
    }

    // ================= 404 / 409 business rules =================

    [Fact]
    public async Task BE_301_BR_43_MissingBook_Returns404()
    {
        var response = await PostReservationAsync(_factory.CreateClient().AsRole(UserRole.Reader, _readerId), 999_999);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        var error = await ReadErrorAsync(response);
        Assert.Equal(404, error.Status);
    }

    [Fact]
    public async Task BE_301_BR_21_InactiveBook_Returns404()
    {
        var response = await PostReservationAsync(_factory.CreateClient().AsRole(UserRole.Reader, _readerId), _inactiveBookId);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        var error = await ReadErrorAsync(response);
        Assert.Equal(404, error.Status);
    }

    [Fact]
    public async Task BE_301_BR_05_BR_15_ReaderWithUnpaidFines_Returns409_PaidFineAllowsReservation()
    {
        long fineId;
        await using (var db = NewDb())
        {
            var (_, copies) = await Seed.AddBookWithCopiesAsync(db, copies: 1);
            copies[0].Status = CopyStatus.Available;
            var loan = Seed.NewLoan(_readerId, copies[0].BookCopyId, DateTimeOffset.UtcNow.AddDays(-20));
            loan.Status = LIBERO.Contracts.Loans.LoanStatus.Returned;
            loan.ReturnDate = DateTimeOffset.UtcNow.AddDays(-1);
            loan.ReturnCondition = LIBERO.Contracts.Loans.ReturnCondition.Good;
            db.Loans.Add(loan);
            await db.SaveChangesAsync();

            var fine = new Fine
            {
                LoanId = loan.LoanId,
                FineType = LIBERO.Contracts.Loans.FineType.Overdue,
                OverdueDays = 2,
                Amount = 10_000m,
                Reason = "Quá hạn 2 ngày",
                Status = LIBERO.Contracts.Loans.FineStatus.Unpaid,
                AssessedAt = DateTimeOffset.UtcNow.AddDays(-1)
            };
            db.Fines.Add(fine);
            await db.SaveChangesAsync();
            fineId = fine.FineId;
        }

        var client = _factory.CreateClient().AsRole(UserRole.Reader, _readerId);
        var blocked = await PostReservationAsync(client, _bookId);
        Assert.Equal(HttpStatusCode.Conflict, blocked.StatusCode);
        var error = await ReadErrorAsync(blocked);
        Assert.Equal(ApiErrorCodes.ReaderHasUnpaidFines, error.Code);

        // Sau khi thanh toán phạt (Paid), độc giả được đặt giữ bình thường
        await using (var db = NewDb())
        {
            var fine = await db.Fines.SingleAsync(f => f.FineId == fineId);
            fine.Status = LIBERO.Contracts.Loans.FineStatus.Paid;
            fine.PaidAt = DateTimeOffset.UtcNow;
            fine.PaymentMethod = "Cash";
            await db.SaveChangesAsync();
        }

        var allowed = await PostReservationAsync(client, _bookId);
        Assert.Equal(HttpStatusCode.Created, allowed.StatusCode);
    }

    [Fact]
    public async Task BE_301_BR_15_BookUnavailable_Returns409BookUnavailable()
    {
        var response = await PostReservationAsync(_factory.CreateClient().AsRole(UserRole.Reader, _readerId), _unavailableBookId);

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        var error = await ReadErrorAsync(response);
        Assert.Equal(ApiErrorCodes.BookUnavailable, error.Code);
    }

    [Fact]
    public async Task BE_301_BR_15_DuplicateOpenReservation_Returns409_ClosedReservationAllowsNewOne()
    {
        var client = _factory.CreateClient().AsRole(UserRole.Reader, _readerId);
        var first = await PostReservationAsync(client, _bookId);
        Assert.Equal(HttpStatusCode.Created, first.StatusCode);
        var created = (await first.Content.ReadFromJsonAsync<ReservationDto>(Web))!;

        var duplicate = await PostReservationAsync(client, _bookId);
        Assert.Equal(HttpStatusCode.Conflict, duplicate.StatusCode);
        var error = await ReadErrorAsync(duplicate);
        Assert.Equal(ApiErrorCodes.DuplicateReservation, error.Code);

        // Chuyển đơn cũ sang Cancelled và nhả bản sao → cho phép đặt lại
        await using (var db = NewDb())
        {
            var r = await db.Reservations.SingleAsync(x => x.ReservationId == created.ReservationId);
            r.Status = ReservationStatus.Cancelled;
            r.ClosedAt = DateTimeOffset.UtcNow;
            var copy = await db.BookCopies.SingleAsync(c => c.BookCopyId == r.BookCopyId);
            copy.Status = CopyStatus.Available;
            var book = await db.Books.SingleAsync(b => b.BookId == _bookId);
            book.AvailableCopies += 1;
            await db.SaveChangesAsync();
        }

        var second = await PostReservationAsync(client, _bookId);
        Assert.Equal(HttpStatusCode.Created, second.StatusCode);
    }

    // ================= Concurrency on real PostgreSQL (AC-05, BR-38, BR-39) =================

    [Fact]
    public async Task BE_301_AC_05_BR_38_BR_39_ConcurrentLastCopyReservations_OneCreated_One409_NonNegativeStock()
    {
        var c1 = _factory.CreateClient().AsRole(UserRole.Reader, _readerId);
        var c2 = _factory.CreateClient().AsRole(UserRole.Reader, _otherReaderId);

        var responses = await Concurrent.SendTogetherAsync(
            () => PostReservationAsync(c1, _singleCopyBookId),
            () => PostReservationAsync(c2, _singleCopyBookId));

        Assert.Single(responses, r => r.StatusCode == HttpStatusCode.Created);
        var conflict = Assert.Single(responses, r => r.StatusCode == HttpStatusCode.Conflict);
        var error = await ReadErrorAsync(conflict);
        Assert.Contains(error.Code, new[] { ApiErrorCodes.ConcurrencyConflict, ApiErrorCodes.BookUnavailable });

        await using var db = NewDb();
        var book = await db.Books.SingleAsync(b => b.BookId == _singleCopyBookId);
        Assert.Equal(0, book.AvailableCopies);

        var reservations = await db.Reservations.Where(r => r.BookId == _singleCopyBookId).ToListAsync();
        Assert.Single(reservations);
        var copy = await db.BookCopies.SingleAsync(c => c.BookId == _singleCopyBookId);
        Assert.Equal(CopyStatus.Reserved, copy.Status);
        Assert.Equal(copy.BookCopyId, reservations[0].BookCopyId);
    }

    [Fact]
    public async Task BE_301_BR_15_BR_38_ConcurrentSameReaderSameBook_OneCreated_One409DuplicateReservation()
    {
        var c1 = _factory.CreateClient().AsRole(UserRole.Reader, _readerId);
        var c2 = _factory.CreateClient().AsRole(UserRole.Reader, _readerId);

        var responses = await Concurrent.SendTogetherAsync(
            () => PostReservationAsync(c1, _bookId),
            () => PostReservationAsync(c2, _bookId));

        Assert.Single(responses, r => r.StatusCode == HttpStatusCode.Created);
        var conflict = Assert.Single(responses, r => r.StatusCode == HttpStatusCode.Conflict);
        var error = await ReadErrorAsync(conflict);
        Assert.Equal(ApiErrorCodes.DuplicateReservation, error.Code);

        await using var db = NewDb();
        var book = await db.Books.SingleAsync(b => b.BookId == _bookId);
        Assert.Equal(2, book.AvailableCopies);
        var reservations = await db.Reservations.Where(r => r.UserId == _readerId && r.BookId == _bookId).ToListAsync();
        Assert.Single(reservations);
    }

    [Fact]
    public async Task BE_301_BR_15_BR_38_ConcurrentSameReaderSingleCopyBook_OneCreated_One409DuplicateReservation()
    {
        var c1 = _factory.CreateClient().AsRole(UserRole.Reader, _readerId);
        var c2 = _factory.CreateClient().AsRole(UserRole.Reader, _readerId);

        var responses = await Concurrent.SendTogetherAsync(
            () => PostReservationAsync(c1, _singleCopyBookId),
            () => PostReservationAsync(c2, _singleCopyBookId));

        Assert.Single(responses, r => r.StatusCode == HttpStatusCode.Created);
        var conflict = Assert.Single(responses, r => r.StatusCode == HttpStatusCode.Conflict);
        var error = await ReadErrorAsync(conflict);
        Assert.Equal(ApiErrorCodes.DuplicateReservation, error.Code);

        await using var db = NewDb();
        var book = await db.Books.SingleAsync(b => b.BookId == _singleCopyBookId);
        Assert.Equal(0, book.AvailableCopies);
        var reservations = await db.Reservations.Where(r => r.UserId == _readerId && r.BookId == _singleCopyBookId).ToListAsync();
        Assert.Single(reservations);
    }

    // ================= Email Outbox (BR-11, D-29) =================

    [Fact]
    public async Task BE_301_BR_11_D_29_WithOutboxEmailSender_QueuesConfirmationEmailInSameTransaction_AndSkipsInvalidEmail()
    {
        await using var outboxFactory = _factory.WithWebHostBuilder(builder =>
            builder.ConfigureTestServices(services =>
                services.AddScoped<IEmailSender, OutboxEmailSender>()));

        var readerClient = outboxFactory.CreateClient().AsRole(UserRole.Reader, _readerId);
        var createdResponse = await PostReservationAsync(readerClient, _bookId);
        Assert.Equal(HttpStatusCode.Created, createdResponse.StatusCode);
        var created = (await createdResponse.Content.ReadFromJsonAsync<ReservationDto>(Web))!;

        // Đặt trùng thất bại không được ghi thêm dòng outbox
        var duplicateResponse = await PostReservationAsync(readerClient, _bookId);
        Assert.Equal(HttpStatusCode.Conflict, duplicateResponse.StatusCode);

        await using (var db = NewDb())
        {
            var queued = await db.EmailOutbox.SingleAsync();
            Assert.Equal(EmailStatus.Pending, queued.Status);
            Assert.Equal(_readerId, queued.UserId);
            Assert.Contains(created.ReservationCode, queued.Subject);
            Assert.Contains(created.CopyBarcode!, queued.Body);
            Assert.Equal($"reservation-created:{created.ReservationCode}", queued.DedupeKey);

            // Đặt email không hợp lệ cho độc giả thứ hai → vẫn đặt giữ 201 thành công, không trả 500
            var otherUser = await db.Users.SingleAsync(u => u.UserId == _otherReaderId);
            otherUser.Email = "khong-hop-le";
            await db.SaveChangesAsync();
        }

        var otherClient = outboxFactory.CreateClient().AsRole(UserRole.Reader, _otherReaderId);
        var secondResponse = await PostReservationAsync(otherClient, _bookId);
        Assert.Equal(HttpStatusCode.Created, secondResponse.StatusCode);

        await using (var db = NewDb())
        {
            Assert.Single(await db.EmailOutbox.ToListAsync());
        }
    }

    // ================= GET /api/reservations/mine (#22) =================

    [Fact]
    public async Task BE_301_BR_32_Mine_AuthAndRoleChecks()
    {
        Assert.Equal(HttpStatusCode.Unauthorized, (await _factory.CreateClient().GetAsync("/api/reservations/mine")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await _factory.CreateClient().AsRole(UserRole.Librarian, _librarianId).GetAsync("/api/reservations/mine")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await _factory.CreateClient().AsRole(UserRole.Admin, _adminId).GetAsync("/api/reservations/mine")).StatusCode);
    }

    [Theory]
    [InlineData("?page=0", "Page")]
    [InlineData("?pageSize=0", "PageSize")]
    [InlineData("?pageSize=101", "PageSize")]
    [InlineData("?status=99", "Status")]
    public async Task BE_301_BR_45_Mine_InvalidQuery_Returns400WithFieldErrors(string queryString, string expectedField)
    {
        var response = await _factory.CreateClient().AsRole(UserRole.Reader, _readerId).GetAsync($"/api/reservations/mine{queryString}");

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var error = await ReadErrorAsync(response);
        Assert.Equal(ApiErrorCodes.ValidationFailed, error.Code);
        Assert.NotNull(error.FieldErrors);
        Assert.True(error.FieldErrors.ContainsKey(expectedField));
    }

    [Fact]
    public async Task BE_301_FR_RES_03_BR_32_Mine_ReturnsOnlyOwnReservations_NewestFirst_FilteredAndPaginated()
    {
        var readerClient = _factory.CreateClient().AsRole(UserRole.Reader, _readerId);
        var otherClient = _factory.CreateClient().AsRole(UserRole.Reader, _otherReaderId);

        var r1 = (await (await PostReservationAsync(readerClient, _bookId)).Content.ReadFromJsonAsync<ReservationDto>(Web))!;
        var r2 = (await (await PostReservationAsync(readerClient, _singleCopyBookId)).Content.ReadFromJsonAsync<ReservationDto>(Web))!;
        await PostReservationAsync(otherClient, _bookId); // của độc giả khác: không được xuất hiện

        // Xác nhận r1 để thử lọc Status=Confirmed
        await _factory.CreateClient().AsRole(UserRole.Librarian, _librarianId).PutAsync($"/api/reservations/{r1.ReservationId}/confirm", null);

        var allMine = await readerClient.GetFromJsonAsync<PagedResult<ReservationDto>>("/api/reservations/mine", Web);
        Assert.NotNull(allMine);
        Assert.Equal(2, allMine.TotalCount);
        Assert.Equal([r2.ReservationId, r1.ReservationId], allMine.Items.Select(x => x.ReservationId)); // mới nhất trước

        var onlyConfirmed = await readerClient.GetFromJsonAsync<PagedResult<ReservationDto>>("/api/reservations/mine?status=Confirmed", Web);
        Assert.NotNull(onlyConfirmed);
        Assert.Single(onlyConfirmed.Items);
        Assert.Equal(r1.ReservationId, onlyConfirmed.Items[0].ReservationId);

        var hugePage = await readerClient.GetFromJsonAsync<PagedResult<ReservationDto>>("/api/reservations/mine?page=2147483647&pageSize=100", Web);
        Assert.NotNull(hugePage);
        Assert.Equal(2, hugePage.TotalCount);
        Assert.Empty(hugePage.Items);
    }

    private async Task MakeOverdueAsync(int reservationId)
    {
        await using var db = NewDb();
        var now = DateTimeOffset.UtcNow;
        await db.Reservations.Where(x => x.ReservationId == reservationId)
            .ExecuteUpdateAsync(u => u
                .SetProperty(x => x.ReservedAt, now.AddDays(-4))
                .SetProperty(x => x.ExpirationDate, now.AddDays(-1)));
    }

    [Fact]
    public async Task BE_301_FR_RES_06_BR_04_BR_09_Mine_OverdueReservation_JobNotRunYet_ReportedExpired_StockRestored()
    {
        var readerClient = _factory.CreateClient().AsRole(UserRole.Reader, _readerId);
        var r = (await (await PostReservationAsync(readerClient, _bookId)).Content.ReadFromJsonAsync<ReservationDto>(Web))!;
        await MakeOverdueAsync(r.ReservationId);

        var mine = await readerClient.GetFromJsonAsync<PagedResult<ReservationDto>>("/api/reservations/mine", Web);

        Assert.NotNull(mine);
        Assert.Equal(ReservationStatus.Expired, Assert.Single(mine.Items).Status);
        var pendingOnly = await readerClient.GetFromJsonAsync<PagedResult<ReservationDto>>("/api/reservations/mine?status=Pending", Web);
        Assert.Equal(0, pendingOnly!.TotalCount);

        await using var db = NewDb();
        Assert.Equal(3, (await db.Books.SingleAsync(b => b.BookId == _bookId)).AvailableCopies); // BR-09: hoàn tồn đúng một lần
    }

    [Fact]
    public async Task BE_301_FR_RES_06_BR_04_ListAll_OverdueReservation_NotInPendingQueue_AndReaderCanReserveAgain()
    {
        var readerClient = _factory.CreateClient().AsRole(UserRole.Reader, _readerId);
        var librarianClient = _factory.CreateClient().AsRole(UserRole.Librarian, _librarianId);
        var r = (await (await PostReservationAsync(readerClient, _singleCopyBookId)).Content.ReadFromJsonAsync<ReservationDto>(Web))!;
        await MakeOverdueAsync(r.ReservationId);

        // Thủ thư không còn thấy đơn quá hạn trong hàng đợi Pending.
        var pending = await librarianClient.GetFromJsonAsync<PagedResult<ReservationDto>>("/api/reservations?status=Pending", Web);
        Assert.Equal(0, pending!.TotalCount);

        // Đặt lại cùng sách 1 bản: không còn DUPLICATE_RESERVATION / BOOK_UNAVAILABLE.
        var again = await PostReservationAsync(readerClient, _singleCopyBookId);
        Assert.Equal(HttpStatusCode.Created, again.StatusCode);
    }

    [Fact]
    public async Task BE_301_BR_04_BR_15_Create_OverdueReservationOfSameBook_WithoutAnyListCall_ExpiresItAndSucceeds()
    {
        var readerClient = _factory.CreateClient().AsRole(UserRole.Reader, _readerId);
        var r = (await (await PostReservationAsync(readerClient, _bookId)).Content.ReadFromJsonAsync<ReservationDto>(Web))!;
        await MakeOverdueAsync(r.ReservationId);

        var again = await PostReservationAsync(readerClient, _bookId);

        Assert.Equal(HttpStatusCode.Created, again.StatusCode);
        await using var db = NewDb();
        Assert.Equal(ReservationStatus.Expired, (await db.Reservations.SingleAsync(x => x.ReservationId == r.ReservationId)).Status);
        Assert.Equal(2, (await db.Books.SingleAsync(b => b.BookId == _bookId)).AvailableCopies);
    }

    // ================= GET /api/reservations (#24) =================

    [Fact]
    public async Task BE_301_FR_RES_05_BR_32_ListAll_AuthRoleAndFilter()
    {
        Assert.Equal(HttpStatusCode.Unauthorized, (await _factory.CreateClient().GetAsync("/api/reservations")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await _factory.CreateClient().AsRole(UserRole.Reader, _readerId).GetAsync("/api/reservations")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await _factory.CreateClient().AsRole(UserRole.Admin, _adminId).GetAsync("/api/reservations")).StatusCode);

        await PostReservationAsync(_factory.CreateClient().AsRole(UserRole.Reader, _readerId), _bookId);
        await PostReservationAsync(_factory.CreateClient().AsRole(UserRole.Reader, _otherReaderId), _singleCopyBookId);

        var librarianClient = _factory.CreateClient().AsRole(UserRole.Librarian, _librarianId);
        var list = await librarianClient.GetFromJsonAsync<PagedResult<ReservationDto>>("/api/reservations?status=Pending", Web);
        Assert.NotNull(list);
        Assert.Equal(2, list.TotalCount);
    }

    // ================= DELETE /api/reservations/{id}/cancel (#23) =================

    [Fact]
    public async Task BE_301_FR_RES_04_BR_09_BR_32_Cancel_Ownership_States_AndStockRestore()
    {
        var readerClient = _factory.CreateClient().AsRole(UserRole.Reader, _readerId);
        var otherClient = _factory.CreateClient().AsRole(UserRole.Reader, _otherReaderId);
        var librarianClient = _factory.CreateClient().AsRole(UserRole.Librarian, _librarianId);

        var r = (await (await PostReservationAsync(readerClient, _bookId)).Content.ReadFromJsonAsync<ReservationDto>(Web))!;

        // 401 / 403 sai vai trò / 403 truy cập chéo / 404
        Assert.Equal(HttpStatusCode.Unauthorized, (await _factory.CreateClient().DeleteAsync($"/api/reservations/{r.ReservationId}/cancel")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await librarianClient.DeleteAsync($"/api/reservations/{r.ReservationId}/cancel")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await otherClient.DeleteAsync($"/api/reservations/{r.ReservationId}/cancel")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await readerClient.DeleteAsync("/api/reservations/999999/cancel")).StatusCode);

        // Hủy đơn Confirmed (vẫn được phép hủy theo BR-04) → Cancelled + hoàn tồn + giữ ConfirmedBy/ConfirmedAt
        Assert.Equal(HttpStatusCode.OK, (await librarianClient.PutAsync($"/api/reservations/{r.ReservationId}/confirm", null)).StatusCode);

        var cancelledResponse = await readerClient.DeleteAsync($"/api/reservations/{r.ReservationId}/cancel");
        Assert.Equal(HttpStatusCode.OK, cancelledResponse.StatusCode);
        var cancelled = (await cancelledResponse.Content.ReadFromJsonAsync<ReservationDto>(Web))!;
        Assert.Equal(ReservationStatus.Cancelled, cancelled.Status);
        Assert.NotNull(cancelled.ProcessedAt);

        // Hủy lại lần 2 → 409 RESERVATION_NOT_ACTIONABLE
        var secondCancel = await readerClient.DeleteAsync($"/api/reservations/{r.ReservationId}/cancel");
        Assert.Equal(HttpStatusCode.Conflict, secondCancel.StatusCode);
        Assert.Equal(ApiErrorCodes.ReservationNotActionable, (await ReadErrorAsync(secondCancel)).Code);

        await using var db = NewDb();
        var book = await db.Books.SingleAsync(b => b.BookId == _bookId);
        Assert.Equal(3, book.AvailableCopies);
        var row = await db.Reservations.SingleAsync(x => x.ReservationId == r.ReservationId);
        Assert.Equal(_librarianId, row.ConfirmedBy);
        Assert.NotNull(row.ConfirmedAt);
        Assert.NotNull(row.ClosedAt);
    }

    // ================= PUT confirm (#25) & reject (#26) =================

    [Fact]
    public async Task BE_301_FR_RES_05_BR_14_BR_36_ConfirmAndReject_UpdateDb_NotifyReader_AndRecordAudit()
    {
        var readerClient = _factory.CreateClient().AsRole(UserRole.Reader, _readerId);
        var otherClient = _factory.CreateClient().AsRole(UserRole.Reader, _otherReaderId);
        var librarianClient = _factory.CreateClient().AsRole(UserRole.Librarian, _librarianId);

        var r1 = (await (await PostReservationAsync(readerClient, _bookId)).Content.ReadFromJsonAsync<ReservationDto>(Web))!;
        var r2 = (await (await PostReservationAsync(otherClient, _bookId)).Content.ReadFromJsonAsync<ReservationDto>(Web))!;

        // 401 / 403 / 404
        Assert.Equal(HttpStatusCode.Unauthorized, (await _factory.CreateClient().PutAsync($"/api/reservations/{r1.ReservationId}/confirm", null)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await readerClient.PutAsync($"/api/reservations/{r1.ReservationId}/confirm", null)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await _factory.CreateClient().AsRole(UserRole.Admin, _adminId).PutAsync($"/api/reservations/{r1.ReservationId}/reject", null)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await librarianClient.PutAsync("/api/reservations/999999/confirm", null)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await librarianClient.PutAsync("/api/reservations/999999/reject", null)).StatusCode);

        // Confirm r1
        var confirmRes = await librarianClient.PutAsync($"/api/reservations/{r1.ReservationId}/confirm", null);
        Assert.Equal(HttpStatusCode.OK, confirmRes.StatusCode);
        var confirmed = (await confirmRes.Content.ReadFromJsonAsync<ReservationDto>(Web))!;
        Assert.Equal(ReservationStatus.Confirmed, confirmed.Status);
        Assert.NotNull(confirmed.ProcessedAt);

        // Confirm/Reject đơn đã Confirmed → 409 RESERVATION_NOT_ACTIONABLE
        Assert.Equal(ApiErrorCodes.ReservationNotActionable, (await ReadErrorAsync(await librarianClient.PutAsync($"/api/reservations/{r1.ReservationId}/confirm", null))).Code);
        Assert.Equal(ApiErrorCodes.ReservationNotActionable, (await ReadErrorAsync(await librarianClient.PutAsync($"/api/reservations/{r1.ReservationId}/reject", null))).Code);

        // Reject r2 → hoàn tồn +1
        var rejectRes = await librarianClient.PutAsync($"/api/reservations/{r2.ReservationId}/reject", null);
        Assert.Equal(HttpStatusCode.OK, rejectRes.StatusCode);
        var rejected = (await rejectRes.Content.ReadFromJsonAsync<ReservationDto>(Web))!;
        Assert.Equal(ReservationStatus.Rejected, rejected.Status);

        await using var db = NewDb();
        var book = await db.Books.SingleAsync(b => b.BookId == _bookId);
        Assert.Equal(2, book.AvailableCopies); // 3 - r1(Confirmed) - r2(Rejected trả về) = 2

        var row1 = await db.Reservations.SingleAsync(x => x.ReservationId == r1.ReservationId);
        Assert.Equal(_librarianId, row1.ConfirmedBy);
        Assert.Null(row1.ClosedAt);

        var row2 = await db.Reservations.SingleAsync(x => x.ReservationId == r2.ReservationId);
        Assert.NotNull(row2.ClosedAt);

        Assert.Contains(await db.Notifications.ToListAsync(), n => n.UserId == _readerId && n.TargetRefId == r1.ReservationCode);
        Assert.Contains(await db.Notifications.ToListAsync(), n => n.UserId == _otherReaderId && n.TargetRefId == r2.ReservationCode);

        var audits = await db.AuditLogs.ToListAsync();
        Assert.Contains(audits, a => a.EntityType == "Reservation" && a.EntityId == r1.ReservationCode && a.UserId == _librarianId);
        Assert.Contains(audits, a => a.EntityType == "Reservation" && a.EntityId == r2.ReservationCode && a.UserId == _librarianId);
    }

    [Fact]
    public async Task BE_301_AC_04_BR_38_ConcurrentCancelAndConfirm_NoDeadlock_ConsistentStock()
    {
        var readerClient = _factory.CreateClient().AsRole(UserRole.Reader, _readerId);
        var librarianClient = _factory.CreateClient().AsRole(UserRole.Librarian, _librarianId);

        var created = (await (await PostReservationAsync(readerClient, _singleCopyBookId)).Content.ReadFromJsonAsync<ReservationDto>(Web))!;

        var responses = await Concurrent.SendTogetherAsync(
            () => readerClient.DeleteAsync($"/api/reservations/{created.ReservationId}/cancel"),
            () => librarianClient.PutAsync($"/api/reservations/{created.ReservationId}/confirm", null));

        // Cancel có thể thắng trước (Confirm nhận 409), hoặc Confirm thắng trước rồi Cancel hủy tiếp đơn Confirmed (cả 2 nhận 200)
        Assert.All(responses, r => Assert.Contains(r.StatusCode, new[] { HttpStatusCode.OK, HttpStatusCode.Conflict }));
        Assert.Contains(responses, r => r.StatusCode == HttpStatusCode.OK);

        await using var db = NewDb();
        var row = await db.Reservations.SingleAsync(x => x.ReservationId == created.ReservationId);
        Assert.Equal(ReservationStatus.Cancelled, row.Status);
        var book = await db.Books.SingleAsync(b => b.BookId == _singleCopyBookId);
        Assert.Equal(1, book.AvailableCopies);
        var copy = await db.BookCopies.SingleAsync(c => c.BookId == _singleCopyBookId);
        Assert.Equal(CopyStatus.Available, copy.Status);
    }

    [Fact]
    public async Task BE_301_AC_04_BR_38_ConcurrentConfirmAndReject_ExactlyOneWins_Other409()
    {
        var readerClient = _factory.CreateClient().AsRole(UserRole.Reader, _readerId);
        var l1 = _factory.CreateClient().AsRole(UserRole.Librarian, _librarianId);
        var l2 = _factory.CreateClient().AsRole(UserRole.Librarian, _librarianId);

        var created = (await (await PostReservationAsync(readerClient, _singleCopyBookId)).Content.ReadFromJsonAsync<ReservationDto>(Web))!;

        var responses = await Concurrent.SendTogetherAsync(
            () => l1.PutAsync($"/api/reservations/{created.ReservationId}/confirm", null),
            () => l2.PutAsync($"/api/reservations/{created.ReservationId}/reject", null));

        Assert.Single(responses, r => r.StatusCode == HttpStatusCode.OK);
        var conflict = Assert.Single(responses, r => r.StatusCode == HttpStatusCode.Conflict);
        Assert.Equal(ApiErrorCodes.ReservationNotActionable, (await ReadErrorAsync(conflict)).Code);

        await using var db = NewDb();
        var row = await db.Reservations.SingleAsync(x => x.ReservationId == created.ReservationId);
        var book = await db.Books.SingleAsync(b => b.BookId == _singleCopyBookId);
        var expectedAvailable = row.Status == ReservationStatus.Rejected ? 1 : 0;
        Assert.Equal(expectedAvailable, book.AvailableCopies);
    }
}

