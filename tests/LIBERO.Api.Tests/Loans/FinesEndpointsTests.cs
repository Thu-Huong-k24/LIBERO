using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using LIBERO.Api.Auditing;
using LIBERO.Api.Data;
using LIBERO.Api.Data.Entities;
using LIBERO.Api.Persistence;
using LIBERO.Api.Tests.Infrastructure;
using LIBERO.Contracts.Common;
using LIBERO.Contracts.Loans;
using LIBERO.Contracts.Users;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace LIBERO.Api.Tests.Loans;

/// <summary>
/// BE-306 (#54 &amp; #55): <c>GET /api/fines</c> và <c>PUT /api/fines/{id}/collect</c> trên PostgreSQL thật
/// (FR-DESK-07, BR-05, BR-07, BR-16, BR-32, BR-36, BR-38, BR-41..45, D-01, D-19).
/// </summary>
[Collection(PostgresFixture.CollectionName)]
public class FinesEndpointsTests(PostgresFixture postgres) : IAsyncLifetime
{
    private static readonly JsonSerializerOptions Web = new(JsonSerializerDefaults.Web);

    private string _connectionString = null!;
    private PostgresApiFactory _factory = null!;
    private int _readerAId;
    private int _readerBId;
    private int _librarian1Id;
    private int _librarian2Id;
    private int _lockedLibrarianId;
    private int _adminId;
    private string _readerACode = null!;
    private string _readerBCode = null!;

    public async Task InitializeAsync()
    {
        _connectionString = await postgres.CreateMigratedDatabaseAsync();
        _factory = new PostgresApiFactory(_connectionString);

        await using var db = NewDb();
        var readerA = Seed.NewUser(UserRole.Reader);
        var readerB = Seed.NewUser(UserRole.Reader);
        var lib1 = Seed.NewUser(UserRole.Librarian);
        var lib2 = Seed.NewUser(UserRole.Librarian);
        var lockedLib = Seed.NewUser(UserRole.Librarian);
        lockedLib.Status = UserStatus.Locked;
        lockedLib.LockReason = "Khóa kiểm thử BE-306";
        lockedLib.LockedAt = DateTimeOffset.UtcNow;
        var admin = Seed.NewUser(UserRole.Admin);

        db.Users.AddRange(readerA, readerB, lib1, lib2, lockedLib, admin);
        await db.SaveChangesAsync();

        _readerAId = IdConversion.ToContract(readerA.UserId);
        _readerBId = IdConversion.ToContract(readerB.UserId);
        _librarian1Id = IdConversion.ToContract(lib1.UserId);
        _librarian2Id = IdConversion.ToContract(lib2.UserId);
        _lockedLibrarianId = IdConversion.ToContract(lockedLib.UserId);
        _adminId = IdConversion.ToContract(admin.UserId);
        _readerACode = readerA.UserCode;
        _readerBCode = readerB.UserCode;
    }

    public async Task DisposeAsync() => await _factory.DisposeAsync();

    private LiberoDbContext NewDb() => PostgresFixture.NewContext(_connectionString);

    private HttpClient Librarian1() => _factory.CreateClient().AsRole(UserRole.Librarian, _librarian1Id);
    private HttpClient Librarian2() => _factory.CreateClient().AsRole(UserRole.Librarian, _librarian2Id);

    [Fact]
    public async Task BE_306_BR_32_BR_41_D_27_AuthAndRoleChecks_BothEndpoints()
    {
        Assert.Equal(HttpStatusCode.Unauthorized, (await _factory.CreateClient().Anonymous().GetAsync("/api/fines")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await _factory.CreateClient().Anonymous().PutAsync("/api/fines/1/collect", null)).StatusCode);

        foreach (var (role, id) in new[] { (UserRole.Reader, _readerAId), (UserRole.Admin, _adminId) })
        {
            Assert.Equal(HttpStatusCode.Forbidden, (await _factory.CreateClient().AsRole(role, id).GetAsync("/api/fines")).StatusCode);
            Assert.Equal(HttpStatusCode.Forbidden, (await _factory.CreateClient().AsRole(role, id).PutAsync("/api/fines/1/collect", null)).StatusCode);
        }

        foreach (var resp in new[]
                 {
                     await _factory.CreateClient().AsRole(UserRole.Librarian, _lockedLibrarianId).GetAsync("/api/fines"),
                     await _factory.CreateClient().AsRole(UserRole.Librarian, _lockedLibrarianId).PutAsync("/api/fines/1/collect", null)
                 })
        {
            Assert.Equal(HttpStatusCode.Forbidden, resp.StatusCode);
            var err = await resp.Content.ReadFromJsonAsync<ApiError>(Web);
            Assert.Equal(ApiErrorCodes.AccountLocked, err?.Code);
        }
    }

    [Theory]
    [InlineData("/api/fines?page=0", "Page")]
    [InlineData("/api/fines?pageSize=0", "PageSize")]
    [InlineData("/api/fines?pageSize=101", "PageSize")]
    [InlineData("/api/fines?userCode=123456789012345678901", "UserCode")]
    [InlineData("/api/fines?status=InvalidStatus", "Status")]
    public async Task BE_306_BR_45_SearchFines_InvalidQuery_Returns400WithFieldErrors(string url, string expectedField)
    {
        var response = await Librarian1().GetAsync(url);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var error = await response.Content.ReadFromJsonAsync<ApiError>(Web);
        Assert.Equal(ApiErrorCodes.ValidationFailed, error?.Code);
        Assert.NotNull(error?.FieldErrors);
        Assert.True(error.FieldErrors.ContainsKey(expectedField),
            $"Thiếu FieldErrors['{expectedField}']: {string.Join(',', error.FieldErrors.Keys)}");
    }

    [Fact]
    public async Task BE_306_D_01_SearchFines_FiltersByUserCodeAndStatus_PagesNewestFirst_AndReturnsReaderFields()
    {
        var t1 = new DateTimeOffset(2026, 12, 1, 9, 0, 0, TimeSpan.Zero);
        var t2 = t1.AddHours(2);
        var t3 = t2.AddHours(2);

        await using (var db = NewDb())
        {
            var (_, copies) = await Seed.AddBookWithCopiesAsync(db, 3);
            var loanA1 = NewReturnedLoan(_readerAId, copies[0].BookCopyId, t1.AddDays(-5), t1.AddDays(-1), t1);
            var loanA2 = NewReturnedLoan(_readerAId, copies[1].BookCopyId, t2.AddDays(-5), t2.AddDays(-1), t2);
            var loanB = NewReturnedLoan(_readerBId, copies[2].BookCopyId, t3.AddDays(-5), t3.AddDays(-1), t3);
            db.Loans.AddRange(loanA1, loanA2, loanB);
            await db.SaveChangesAsync();

            db.Fines.AddRange(
                new Fine
                {
                    LoanId = loanA1.LoanId,
                    FineType = FineType.Overdue,
                    OverdueDays = 2,
                    Amount = 10_000m,
                    Reason = "Quá hạn 2 ngày",
                    Status = FineStatus.Paid,
                    AssessedAt = t1,
                    PaidAt = t1.AddMinutes(5),
                    CollectedBy = IdConversion.ToDb(_librarian1Id),
                    PaymentMethod = "Cash"
                },
                new Fine
                {
                    LoanId = loanA2.LoanId,
                    FineType = FineType.Lost,
                    OverdueDays = 0,
                    Amount = 120_000m,
                    Reason = "Làm mất sách",
                    Status = FineStatus.Unpaid,
                    AssessedAt = t2
                },
                new Fine
                {
                    LoanId = loanB.LoanId,
                    FineType = FineType.Damaged,
                    OverdueDays = 0,
                    Amount = 70_000m,
                    Reason = "Làm hỏng sách",
                    Status = FineStatus.Unpaid,
                    AssessedAt = t3
                });
            await db.SaveChangesAsync();
        }

        var allPage1 = await (await Librarian1().GetAsync("/api/fines?page=1&pageSize=2")).Content.ReadFromJsonAsync<PagedResult<FineDto>>(Web);
        Assert.NotNull(allPage1);
        Assert.Equal(3, allPage1.TotalCount);
        Assert.Equal(2, allPage1.Items.Count);
        Assert.Equal(_readerBCode, allPage1.Items[0].ReaderUserCode);
        Assert.Equal(FineStatus.Unpaid, allPage1.Items[0].Status);
        Assert.Null(allPage1.Items[0].OverdueDays);
        Assert.Equal(_readerACode, allPage1.Items[1].ReaderUserCode);

        var readerAUnpaid = await (await Librarian1().GetAsync($"/api/fines?userCode={_readerACode.ToLowerInvariant()}&status=Unpaid"))
            .Content.ReadFromJsonAsync<PagedResult<FineDto>>(Web);
        Assert.NotNull(readerAUnpaid);
        Assert.Equal(1, readerAUnpaid.TotalCount);
        var single = Assert.Single(readerAUnpaid.Items);
        Assert.Equal(120_000m, single.Amount);
        Assert.Equal(FineType.Lost, single.FineType);
        Assert.False(string.IsNullOrWhiteSpace(single.ReaderName));
        Assert.Equal(TimeSpan.Zero, single.CreatedAt.Offset);

        var readerAPaid = await (await Librarian1().GetAsync($"/api/fines?userCode={_readerACode}&status=Paid"))
            .Content.ReadFromJsonAsync<PagedResult<FineDto>>(Web);
        Assert.NotNull(readerAPaid);
        var paid = Assert.Single(readerAPaid.Items);
        Assert.Equal(2, paid.OverdueDays);
        Assert.NotNull(paid.PaidAt);
        Assert.Equal(TimeSpan.Zero, paid.PaidAt!.Value.Offset);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-5)]
    [InlineData(999_999)]
    public async Task BE_306_BR_43_CollectNonExistentFine_Returns404(int fineId)
    {
        var response = await Librarian1().PutAsync($"/api/fines/{fineId}/collect", null);
        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task BE_306_FR_DESK_07_BR_16_BR_36_D_01_CollectFine_MarksPaid_WritesAudit_UnblocksReader_AndRejectsDuplicateWith409()
    {
        var now = DateTimeOffset.UtcNow;
        int fineId;
        await using (var db = NewDb())
        {
            var (_, copies) = await Seed.AddBookWithCopiesAsync(db, 1);
            var loan = NewReturnedLoan(_readerAId, copies[0].BookCopyId, now.AddDays(-5), now.AddDays(-2), now);
            db.Loans.Add(loan);
            await db.SaveChangesAsync();

            var fine = new Fine
            {
                LoanId = loan.LoanId,
                FineType = FineType.Overdue,
                OverdueDays = 2,
                Amount = 10_000m,
                Reason = $"Trả sách quá hạn 2 ngày (phiếu {loan.LoanCode})",
                Status = FineStatus.Unpaid,
                AssessedAt = now
            };
            db.Fines.Add(fine);
            await db.SaveChangesAsync();
            fineId = IdConversion.ToContract(fine.FineId);
        }

        // Trước khi thu phạt: độc giả bị chặn mượn theo BR-05/BR-07
        var beforeEligibility = await Librarian1().GetAsync($"/api/readers/{_readerACode}/eligibility");
        Assert.Equal(HttpStatusCode.Conflict, beforeEligibility.StatusCode);
        Assert.Equal(ApiErrorCodes.ReaderHasUnpaidFines, (await beforeEligibility.Content.ReadFromJsonAsync<ApiError>(Web))?.Code);

        // Thu phạt
        var collectResponse = await Librarian1().PutAsync($"/api/fines/{fineId}/collect", null);
        Assert.Equal(HttpStatusCode.OK, collectResponse.StatusCode);
        var dto = await collectResponse.Content.ReadFromJsonAsync<FineDto>(Web);
        Assert.NotNull(dto);
        Assert.Equal(fineId, dto.FineId);
        Assert.Equal(FineStatus.Paid, dto.Status);
        Assert.NotNull(dto.PaidAt);
        Assert.Equal(TimeSpan.Zero, dto.PaidAt!.Value.Offset);
        Assert.Equal(_readerACode, dto.ReaderUserCode);

        // Kiểm DB & Audit Log (BR-36)
        await using (var db = NewDb())
        {
            var row = await db.Fines.SingleAsync(f => f.FineId == IdConversion.ToDb(fineId));
            Assert.Equal(FineStatus.Paid, row.Status);
            Assert.Equal("Cash", row.PaymentMethod);
            Assert.Equal(IdConversion.ToDb(_librarian1Id), row.CollectedBy);
            Assert.NotNull(row.PaidAt);

            var audit = await db.AuditLogs.SingleAsync(a =>
                a.Action == AuditActions.FineCollected && a.EntityId == fineId.ToString());
            Assert.Equal("Fine", audit.EntityType);
            Assert.Equal(IdConversion.ToDb(_librarian1Id), audit.UserId);
        }

        // Sau khi thu phạt: độc giả đủ điều kiện mượn lại (BR-16 / D-01)
        var afterEligibility = await Librarian1().GetAsync($"/api/readers/{_readerACode}/eligibility");
        Assert.Equal(HttpStatusCode.OK, afterEligibility.StatusCode);

        // Thu lần 2 → 409 FINE_ALREADY_PAID
        var duplicateResponse = await Librarian2().PutAsync($"/api/fines/{fineId}/collect", null);
        Assert.Equal(HttpStatusCode.Conflict, duplicateResponse.StatusCode);
        var dupError = await duplicateResponse.Content.ReadFromJsonAsync<ApiError>(Web);
        Assert.Equal(ApiErrorCodes.FineAlreadyPaid, dupError?.Code);
    }

    [Fact]
    public async Task BE_306_BR_38_ConcurrentCollectSameFine_ExactlyOne200_AndOne409FineAlreadyPaid()
    {
        var now = DateTimeOffset.UtcNow;
        int fineId;
        await using (var db = NewDb())
        {
            var (_, copies) = await Seed.AddBookWithCopiesAsync(db, 1);
            var loan = NewReturnedLoan(_readerAId, copies[0].BookCopyId, now.AddDays(-4), now.AddDays(-1), now);
            db.Loans.Add(loan);
            await db.SaveChangesAsync();

            var fine = new Fine
            {
                LoanId = loan.LoanId,
                FineType = FineType.Overdue,
                OverdueDays = 1,
                Amount = 5_000m,
                Reason = $"Trả sách quá hạn 1 ngày (phiếu {loan.LoanCode})",
                Status = FineStatus.Unpaid,
                AssessedAt = now
            };
            db.Fines.Add(fine);
            await db.SaveChangesAsync();
            fineId = IdConversion.ToContract(fine.FineId);
        }

        var responses = await Concurrent.SendTogetherAsync(
            () => Librarian1().PutAsync($"/api/fines/{fineId}/collect", null),
            () => Librarian2().PutAsync($"/api/fines/{fineId}/collect", null));

        Assert.Single(responses, r => r.StatusCode == HttpStatusCode.OK);
        var conflict = Assert.Single(responses, r => r.StatusCode == HttpStatusCode.Conflict);
        var err = await conflict.Content.ReadFromJsonAsync<ApiError>(Web);
        Assert.Equal(ApiErrorCodes.FineAlreadyPaid, err?.Code);

        await using var verifyDb = NewDb();
        var row = await verifyDb.Fines.SingleAsync(f => f.FineId == IdConversion.ToDb(fineId));
        Assert.Equal(FineStatus.Paid, row.Status);
        Assert.Equal(1, await verifyDb.AuditLogs.CountAsync(a =>
            a.Action == AuditActions.FineCollected && a.EntityId == fineId.ToString()));
    }

    private static Loan NewReturnedLoan(
        int readerId, long copyId, DateTimeOffset borrowDate, DateTimeOffset dueDate, DateTimeOffset returnDate) => new()
    {
        UserId = IdConversion.ToDb(readerId),
        BookCopyId = copyId,
        BorrowDate = borrowDate,
        DueDate = dueDate,
        ReturnDate = returnDate,
        ReturnCondition = ReturnCondition.Good,
        Status = LoanStatus.Returned
    };
}
