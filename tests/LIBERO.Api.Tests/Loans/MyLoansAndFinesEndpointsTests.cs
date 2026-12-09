using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using LIBERO.Api.Data;
using LIBERO.Api.Data.Entities;
using LIBERO.Api.Persistence;
using LIBERO.Api.Tests.Domain;
using LIBERO.Api.Tests.Infrastructure;
using LIBERO.Contracts.Common;
using LIBERO.Contracts.Loans;
using LIBERO.Contracts.Reservations;
using LIBERO.Contracts.Users;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Xunit;

namespace LIBERO.Api.Tests.Loans;

/// <summary>
/// BE-304 (#36 &amp; #38): <c>GET /api/loans/mine</c> và <c>GET /api/fines/mine</c> trên PostgreSQL thật
/// (FR-LOAN-01/02/03, BR-03, BR-16, BR-17, BR-32, BR-41..45, D-05, D-19, NFR-06).
/// </summary>
[Collection(PostgresFixture.CollectionName)]
public class MyLoansAndFinesEndpointsTests(PostgresFixture postgres) : IAsyncLifetime
{
    private static readonly JsonSerializerOptions Web = new(JsonSerializerDefaults.Web);

    private string _connectionString = null!;
    private PostgresApiFactory _factory = null!;
    private int _readerAId;
    private int _readerBId;
    private int _lockedReaderId;
    private int _librarianId;
    private int _adminId;
    private string _readerACode = null!;

    public async Task InitializeAsync()
    {
        _connectionString = await postgres.CreateMigratedDatabaseAsync();
        _factory = new PostgresApiFactory(_connectionString);

        await using var db = NewDb();
        var readerA = Seed.NewUser(UserRole.Reader);
        var readerB = Seed.NewUser(UserRole.Reader);
        var lockedReader = Seed.NewUser(UserRole.Reader);
        lockedReader.Status = UserStatus.Locked;
        lockedReader.LockReason = "Khóa kiểm thử BE-304";
        lockedReader.LockedAt = DateTimeOffset.UtcNow;
        var librarian = Seed.NewUser(UserRole.Librarian);
        var admin = Seed.NewUser(UserRole.Admin);

        db.Users.AddRange(readerA, readerB, lockedReader, librarian, admin);
        await db.SaveChangesAsync();

        _readerAId = IdConversion.ToContract(readerA.UserId);
        _readerBId = IdConversion.ToContract(readerB.UserId);
        _lockedReaderId = IdConversion.ToContract(lockedReader.UserId);
        _librarianId = IdConversion.ToContract(librarian.UserId);
        _adminId = IdConversion.ToContract(admin.UserId);
        _readerACode = readerA.UserCode;
    }

    public async Task DisposeAsync() => await _factory.DisposeAsync();

    private LiberoDbContext NewDb() => PostgresFixture.NewContext(_connectionString);

    private HttpClient ReaderA() => _factory.CreateClient().AsRole(UserRole.Reader, _readerAId);
    private HttpClient ReaderB() => _factory.CreateClient().AsRole(UserRole.Reader, _readerBId);

    // ================= 401 / 403 / 400 =================

    [Theory]
    [InlineData("/api/loans/mine")]
    [InlineData("/api/fines/mine")]
    public async Task BE_304_BR_32_BR_41_D_27_AuthAndRoleChecks(string url)
    {
        Assert.Equal(HttpStatusCode.Unauthorized, (await _factory.CreateClient().Anonymous().GetAsync(url)).StatusCode);

        foreach (var (role, id) in new[] { (UserRole.Librarian, _librarianId), (UserRole.Admin, _adminId) })
        {
            Assert.Equal(HttpStatusCode.Forbidden, (await _factory.CreateClient().AsRole(role, id).GetAsync(url)).StatusCode);
        }

        var lockedResp = await _factory.CreateClient().AsRole(UserRole.Reader, _lockedReaderId).GetAsync(url);
        Assert.Equal(HttpStatusCode.Forbidden, lockedResp.StatusCode);
        var error = await lockedResp.Content.ReadFromJsonAsync<ApiError>(Web);
        Assert.Equal(ApiErrorCodes.AccountLocked, error?.Code);
    }

    [Theory]
    [InlineData("/api/loans/mine?page=0", "Page")]
    [InlineData("/api/loans/mine?pageSize=0", "PageSize")]
    [InlineData("/api/loans/mine?pageSize=101", "PageSize")]
    [InlineData("/api/fines/mine?page=0", "Page")]
    [InlineData("/api/fines/mine?pageSize=0", "PageSize")]
    [InlineData("/api/fines/mine?pageSize=101", "PageSize")]
    public async Task BE_304_BR_45_InvalidPaging_Returns400WithFieldErrors(string url, string expectedField)
    {
        var response = await ReaderA().GetAsync(url);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var error = await response.Content.ReadFromJsonAsync<ApiError>(Web);
        Assert.Equal(ApiErrorCodes.ValidationFailed, error?.Code);
        Assert.NotNull(error?.FieldErrors);
        Assert.True(error.FieldErrors.ContainsKey(expectedField), $"Thiếu FieldErrors.{expectedField}");
    }

    // ================= #36 GET /api/loans/mine =================

    [Fact]
    public async Task BE_304_NFR_06_LoansMine_ReturnsOnlyCallersLoans_NewestFirst_SupportsOnlyActiveAndPaging()
    {
        var now = DateTimeOffset.UtcNow;
        await using (var db = NewDb())
        {
            var (book1, copies1) = await Seed.AddBookWithCopiesAsync(db, copies: 2);
            var (book2, copies2) = await Seed.AddBookWithCopiesAsync(db, copies: 2);
            var (_, otherCopies) = await Seed.AddBookWithCopiesAsync(db, copies: 1);

            // Phiếu của A: 2 đang mở + 1 đã trả (kèm phạt đã ghi nhận)
            var returnedLoan = new Loan
            {
                UserId = _readerAId,
                BookCopyId = copies1[0].BookCopyId,
                LibrarianId = _librarianId,
                BorrowDate = now.AddDays(-20),
                DueDate = now.AddDays(-6),
                ReturnDate = now.AddDays(-4),
                ReturnCondition = ReturnCondition.Good,
                Status = LoanStatus.Returned
            };
            var activeOld = new Loan
            {
                UserId = _readerAId,
                BookCopyId = copies1[1].BookCopyId,
                LibrarianId = _librarianId,
                BorrowDate = now.AddDays(-5),
                DueDate = now.AddDays(9),
                Status = LoanStatus.Borrowed
            };
            var activeNewest = new Loan
            {
                UserId = _readerAId,
                BookCopyId = copies2[0].BookCopyId,
                LibrarianId = _librarianId,
                BorrowDate = now.AddDays(-1),
                DueDate = now.AddDays(13),
                Status = LoanStatus.Borrowed
            };

            // Phiếu của B: không được lộ cho A
            var loanOfB = new Loan
            {
                UserId = _readerBId,
                BookCopyId = otherCopies[0].BookCopyId,
                LibrarianId = _librarianId,
                BorrowDate = now,
                DueDate = now.AddDays(14),
                Status = LoanStatus.Borrowed
            };

            db.Loans.AddRange(returnedLoan, activeOld, activeNewest, loanOfB);
            await db.SaveChangesAsync();

            db.Fines.Add(new Fine
            {
                LoanId = returnedLoan.LoanId,
                FineType = FineType.Overdue,
                OverdueDays = 2,
                Amount = 10_000m,
                Reason = "Quá hạn 2 ngày",
                Status = FineStatus.Paid,
                AssessedAt = now.AddDays(-4),
                PaidAt = now.AddDays(-4),
                CollectedBy = _librarianId,
                PaymentMethod = "Cash"
            });
            await db.SaveChangesAsync();
            _ = (book1, book2);
        }

        // Truyền ?userId=_readerBId cũng bị bỏ qua (NFR-06)
        var allResp = await ReaderA().GetAsync($"/api/loans/mine?userId={_readerBId}&page=1&pageSize=2");
        Assert.Equal(HttpStatusCode.OK, allResp.StatusCode);
        var page1 = (await allResp.Content.ReadFromJsonAsync<PagedResult<LoanDto>>(Web))!;
        Assert.Equal(3, page1.TotalCount);
        Assert.Equal(2, page1.Items.Count);
        Assert.All(page1.Items, l => Assert.Equal(_readerACode, l.ReaderUserCode));
        Assert.True(page1.Items[0].BorrowDate >= page1.Items[1].BorrowDate);

        var page2 = (await (await ReaderA().GetAsync("/api/loans/mine?page=2&pageSize=2"))
            .Content.ReadFromJsonAsync<PagedResult<LoanDto>>(Web))!;
        var returnedDto = Assert.Single(page2.Items);
        Assert.Equal(LoanStatus.Returned, returnedDto.Status);
        Assert.Equal(2, returnedDto.OverdueDays);
        Assert.Equal(10_000m, returnedDto.FineAmount);
        Assert.False(returnedDto.CanRenew);

        var beyond = (await (await ReaderA().GetAsync("/api/loans/mine?page=9&pageSize=2"))
            .Content.ReadFromJsonAsync<PagedResult<LoanDto>>(Web))!;
        Assert.Empty(beyond.Items);
        Assert.Equal(3, beyond.TotalCount);

        var activeResp = (await (await ReaderA().GetAsync("/api/loans/mine?onlyActive=true"))
            .Content.ReadFromJsonAsync<PagedResult<LoanDto>>(Web))!;
        Assert.Equal(2, activeResp.TotalCount);
        Assert.All(activeResp.Items, l => Assert.NotEqual(LoanStatus.Returned, l.Status));
        Assert.All(activeResp.Items, l => Assert.True(l.CanRenew));
    }

    [Fact]
    public async Task BE_304_BR_03_BR_17_D_05_CanRenewAndProvisionalOverdueFollowAllBusinessRules()
    {
        var clock = new FakeTimeProvider(VnTime.At(2026, 12, 12, 9, 0)); // 09:00 12/12 giờ VN
        await using var timedFactory = _factory.WithWebHostBuilder(builder =>
            builder.ConfigureTestServices(services =>
            {
                services.RemoveAll<TimeProvider>();
                services.AddSingleton<TimeProvider>(clock);
            }));

        int loanEligibleId, loanRenewedId, loanCalendarOverdueId, loanReservedByOtherId, loanOwnReservationId;
        await using (var db = NewDb())
        {
            var (_, cEligible) = await Seed.AddBookWithCopiesAsync(db, 1);
            var (_, cRenewed) = await Seed.AddBookWithCopiesAsync(db, 1);
            var (_, cOverdue) = await Seed.AddBookWithCopiesAsync(db, 1);
            var (bookReservedByOther, cReservedOther) = await Seed.AddBookWithCopiesAsync(db, 2);
            var (bookOwnRes, cOwnRes) = await Seed.AddBookWithCopiesAsync(db, 2);

            // 1. Đủ điều kiện gia hạn
            var l1 = new Loan
            {
                UserId = _readerAId,
                BookCopyId = cEligible[0].BookCopyId,
                LibrarianId = _librarianId,
                BorrowDate = VnTime.At(2026, 12, 1, 9, 0),
                DueDate = VnTime.At(2026, 12, 15, 9, 0),
                RenewCount = 0,
                Status = LoanStatus.Borrowed
            };
            // 2. Đã gia hạn 1 lần (BR-03 #1)
            var l2 = new Loan
            {
                UserId = _readerAId,
                BookCopyId = cRenewed[0].BookCopyId,
                LibrarianId = _librarianId,
                BorrowDate = VnTime.At(2026, 12, 1, 9, 0),
                DueDate = VnTime.At(2026, 12, 22, 9, 0),
                RenewCount = 1,
                Status = LoanStatus.Borrowed
            };
            // 3. Quá hạn 2 ngày lịch VN dù DB vẫn là Borrowed (BR-03 #2, BR-17)
            var l3 = new Loan
            {
                UserId = _readerAId,
                BookCopyId = cOverdue[0].BookCopyId,
                LibrarianId = _librarianId,
                BorrowDate = VnTime.At(2026, 11, 26, 9, 0),
                DueDate = VnTime.At(2026, 12, 10, 18, 0),
                RenewCount = 0,
                Status = LoanStatus.Borrowed
            };
            // 4. Có người khác đang đặt giữ đầu sách (BR-03 #4)
            var l4 = new Loan
            {
                UserId = _readerAId,
                BookCopyId = cReservedOther[0].BookCopyId,
                LibrarianId = _librarianId,
                BorrowDate = VnTime.At(2026, 12, 2, 9, 0),
                DueDate = VnTime.At(2026, 12, 16, 9, 0),
                RenewCount = 0,
                Status = LoanStatus.Borrowed
            };
            // 5. Chỉ có đơn đã hủy của người khác và đơn cũ của chính mình -> KHÔNG chặn gia hạn
            var l5 = new Loan
            {
                UserId = _readerAId,
                BookCopyId = cOwnRes[0].BookCopyId,
                LibrarianId = _librarianId,
                BorrowDate = VnTime.At(2026, 12, 3, 9, 0),
                DueDate = VnTime.At(2026, 12, 17, 9, 0),
                RenewCount = 0,
                Status = LoanStatus.Borrowed
            };

            db.Loans.AddRange(l1, l2, l3, l4, l5);
            await db.SaveChangesAsync();

            var resOther = Seed.NewReservation(_readerBId, bookReservedByOther.BookId, cReservedOther[1].BookCopyId, clock.GetUtcNow());
            resOther.Status = ReservationStatus.Pending;

            var resCancelled = Seed.NewReservation(_readerBId, bookOwnRes.BookId, cOwnRes[1].BookCopyId, clock.GetUtcNow());
            resCancelled.Status = ReservationStatus.Cancelled;
            resCancelled.ClosedAt = clock.GetUtcNow();

            var resOwn = Seed.NewReservation(_readerAId, bookOwnRes.BookId, cOwnRes[1].BookCopyId, clock.GetUtcNow());
            resOwn.Status = ReservationStatus.Pending;

            db.Reservations.AddRange(resOther, resCancelled, resOwn);
            await db.SaveChangesAsync();

            loanEligibleId = IdConversion.ToContract(l1.LoanId);
            loanRenewedId = IdConversion.ToContract(l2.LoanId);
            loanCalendarOverdueId = IdConversion.ToContract(l3.LoanId);
            loanReservedByOtherId = IdConversion.ToContract(l4.LoanId);
            loanOwnReservationId = IdConversion.ToContract(l5.LoanId);
        }

        var client = timedFactory.CreateClient().AsRole(UserRole.Reader, _readerAId);
        var beforeFine = (await (await client.GetAsync("/api/loans/mine?pageSize=10"))
            .Content.ReadFromJsonAsync<PagedResult<LoanDto>>(Web))!.Items.ToDictionary(l => l.LoanId);

        Assert.True(beforeFine[loanEligibleId].CanRenew);
        Assert.False(beforeFine[loanRenewedId].CanRenew);
        Assert.False(beforeFine[loanCalendarOverdueId].CanRenew);
        Assert.Equal(LoanStatus.Overdue, beforeFine[loanCalendarOverdueId].Status);
        Assert.Equal(2, beforeFine[loanCalendarOverdueId].OverdueDays);
        Assert.Equal(10_000m, beforeFine[loanCalendarOverdueId].FineAmount);
        Assert.False(beforeFine[loanReservedByOtherId].CanRenew);
        Assert.True(beforeFine[loanOwnReservationId].CanRenew);

        // Thêm khoản phạt Unpaid cho readerA -> chặn CanRenew ở mọi phiếu (BR-03 #3)
        await using (var db = NewDb())
        {
            db.Fines.Add(new Fine
            {
                LoanId = loanEligibleId,
                FineType = FineType.Overdue,
                OverdueDays = 1,
                Amount = 5_000m,
                Reason = "Nợ phạt kiểm thử",
                Status = FineStatus.Unpaid,
                AssessedAt = clock.GetUtcNow()
            });
            await db.SaveChangesAsync();
        }

        var afterFine = (await (await client.GetAsync("/api/loans/mine?pageSize=10"))
            .Content.ReadFromJsonAsync<PagedResult<LoanDto>>(Web))!.Items.ToDictionary(l => l.LoanId);
        Assert.False(afterFine[loanEligibleId].CanRenew);
        Assert.False(afterFine[loanOwnReservationId].CanRenew);
    }

    // ================= #38 GET /api/fines/mine =================

    [Fact]
    public async Task BE_304_NFR_06_FinesMine_ReturnsOnlyCallersFines_NewestFirst_WithPaging()
    {
        var now = DateTimeOffset.UtcNow;
        var emptyResp = await ReaderA().GetAsync("/api/fines/mine");
        Assert.Equal(HttpStatusCode.OK, emptyResp.StatusCode);
        var emptyPage = (await emptyResp.Content.ReadFromJsonAsync<PagedResult<FineDto>>(Web))!;
        Assert.Empty(emptyPage.Items);
        Assert.Equal(0, emptyPage.TotalCount);

        await using (var db = NewDb())
        {
            var (_, copiesA) = await Seed.AddBookWithCopiesAsync(db, 2);
            var (_, copiesB) = await Seed.AddBookWithCopiesAsync(db, 1);

            var loanA = Seed.NewLoan(_readerAId, copiesA[0].BookCopyId, now.AddDays(-20));
            loanA.Status = LoanStatus.Returned;
            loanA.ReturnDate = now.AddDays(-5);
            loanA.ReturnCondition = ReturnCondition.Damaged;

            var loanB = Seed.NewLoan(_readerBId, copiesB[0].BookCopyId, now.AddDays(-20));
            loanB.Status = LoanStatus.Returned;
            loanB.ReturnDate = now.AddDays(-5);
            loanB.ReturnCondition = ReturnCondition.Good;

            db.Loans.AddRange(loanA, loanB);
            await db.SaveChangesAsync();

            var fOld = new Fine
            {
                LoanId = loanA.LoanId,
                FineType = FineType.Overdue,
                OverdueDays = 3,
                Amount = 15_000m,
                Reason = "Quá hạn 3 ngày",
                Status = FineStatus.Paid,
                AssessedAt = now.AddDays(-5),
                PaidAt = now.AddDays(-5),
                CollectedBy = _librarianId,
                PaymentMethod = "Cash"
            };
            var fNew = new Fine
            {
                LoanId = loanA.LoanId,
                FineType = FineType.Damaged,
                OverdueDays = 0,
                Amount = 120_000m,
                Reason = "Đền bù làm hỏng sách",
                Status = FineStatus.Unpaid,
                AssessedAt = now.AddDays(-1)
            };
            var fMid = new Fine
            {
                LoanId = loanA.LoanId,
                FineType = FineType.Lost,
                OverdueDays = 0,
                Amount = 150_000m,
                Reason = "Đền bù làm mất sách",
                Status = FineStatus.Unpaid,
                AssessedAt = now.AddDays(-3)
            };
            var fineOfB = new Fine
            {
                LoanId = loanB.LoanId,
                FineType = FineType.Overdue,
                OverdueDays = 1,
                Amount = 5_000m,
                Reason = "Phạt của B",
                Status = FineStatus.Unpaid,
                AssessedAt = now
            };

            db.Fines.AddRange(fOld, fNew, fMid, fineOfB);
            await db.SaveChangesAsync();
        }

        var page1 = (await (await ReaderA().GetAsync("/api/fines/mine?page=1&pageSize=2"))
            .Content.ReadFromJsonAsync<PagedResult<FineDto>>(Web))!;
        Assert.Equal(3, page1.TotalCount);
        Assert.Equal(2, page1.Items.Count);
        Assert.Equal(FineType.Damaged, page1.Items[0].FineType);
        Assert.Null(page1.Items[0].OverdueDays);
        Assert.Equal(FineStatus.Unpaid, page1.Items[0].Status);
        Assert.Null(page1.Items[0].PaidAt);
        Assert.Equal(TimeSpan.Zero, page1.Items[0].CreatedAt.Offset);
        Assert.Equal(FineType.Lost, page1.Items[1].FineType);
        Assert.Null(page1.Items[1].OverdueDays);

        var page2 = (await (await ReaderA().GetAsync("/api/fines/mine?page=2&pageSize=2"))
            .Content.ReadFromJsonAsync<PagedResult<FineDto>>(Web))!;
        var paidDto = Assert.Single(page2.Items);
        Assert.Equal(FineType.Overdue, paidDto.FineType);
        Assert.Equal(3, paidDto.OverdueDays);
        Assert.Equal(FineStatus.Paid, paidDto.Status);
        Assert.NotNull(paidDto.PaidAt);
        Assert.Equal(TimeSpan.Zero, paidDto.PaidAt!.Value.Offset);

        // Reader B chỉ thấy 1 khoản phạt của B
        var bFines = (await (await ReaderB().GetAsync("/api/fines/mine"))
            .Content.ReadFromJsonAsync<PagedResult<FineDto>>(Web))!;
        var onlyB = Assert.Single(bFines.Items);
        Assert.Equal("Phạt của B", onlyB.Reason);
    }
}
