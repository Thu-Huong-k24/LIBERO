using LIBERO.Api.Auditing;
using LIBERO.Api.Domain;
using LIBERO.Api.Loans;
using LIBERO.Api.Tests.Domain;
using LIBERO.Api.Tests.Infrastructure;
using LIBERO.Api.Tests.Reservations;
using LIBERO.Contracts.Common;
using LIBERO.Contracts.Loans;
using Xunit;

namespace LIBERO.Api.Tests.Loans;

/// <summary>
/// BE-306 (phần logic): thu khoản phạt tồn đọng qua <see cref="LoanService.CollectFineAsync"/> trên repository giả (không cần DB).
/// Bao phủ FR-DESK-07, BR-16, BR-36, BR-38, BR-43, BR-44, D-01.
/// </summary>
public class FineCollectionServiceTests
{
    private static readonly DateTimeOffset T0 = VnTime.At(2026, 12, 7, 9, 0);

    private readonly InMemoryReservationRepository _repo = new();
    private readonly FixedParametersProvider _parameters = new(BusinessParameters.Default);
    private readonly FakeTimeProvider _clock = new(T0);
    private readonly SpyAuditLogWriter _audit = new();
    private readonly LoanService _loans;

    public FineCollectionServiceTests()
    {
        _loans = new LoanService(_repo, _parameters, _clock, _audit);
        _repo.AddReader(1);
        _repo.AddBook(10, copyCount: 1, firstCopyId: 1, price: 100_000m);
    }

    private sealed class SpyAuditLogWriter : IAuditLogWriter
    {
        public List<AuditEntry> Entries { get; } = [];
        public void Add(AuditEntry entry) => Entries.Add(entry);
    }

    private async Task<FineRecord> CreateUnpaidFineAsync()
    {
        var loan = (await _loans.CreateAsync(InMemoryReservationRepository.UserCodeOf(1), [1])).Value.Single();
        _clock.Now = loan.DueDate.AddDays(2);
        var returned = await _loans.ReturnAsync(loan.LoanId, ReturnCondition.Good, cashCollected: false, collectedByLibrarianId: 99);
        return Assert.Single(returned.Value.Fines);
    }

    [Fact]
    public async Task BE_306_BR_16_BR_36_CollectUnpaidFine_UpdatesStatusPaidAtCollectedBy_AndWritesAudit()
    {
        var unpaid = await CreateUnpaidFineAsync();
        _clock.Now = _clock.Now.AddHours(3);
        _repo.LockLog.Clear();
        _audit.Entries.Clear();

        var result = await _loans.CollectFineAsync(unpaid.FineId, collectedByLibrarianId: 77);

        Assert.True(result.IsSuccess);
        Assert.Equal(FineStatus.Paid, result.Value.Status);
        Assert.Equal(_clock.Now, result.Value.PaidAt);
        Assert.Equal(77, result.Value.CollectedBy);
        Assert.Equal("Cash", result.Value.PaymentMethod);
        Assert.Equal([$"fine:{unpaid.FineId}"], _repo.LockLog);

        var audit = Assert.Single(_audit.Entries);
        Assert.Equal(AuditActions.FineCollected, audit.Action);
        Assert.Equal("Fine", audit.EntityType);
        Assert.Equal(unpaid.FineId.ToString(), audit.EntityId);
        Assert.Equal(77, audit.ActorUserId);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    [InlineData(999_999)]
    public async Task BE_306_BR_43_CollectMissingFine_ReturnsNotFound(int fineId)
    {
        var result = await _loans.CollectFineAsync(fineId, collectedByLibrarianId: 77);

        Assert.False(result.IsSuccess);
        Assert.Equal(ViolationKind.NotFound, result.Violation!.Kind);
        Assert.Empty(_audit.Entries);
    }

    [Fact]
    public async Task BE_306_BR_44_CollectAlreadyPaidFine_ReturnsConflictFineAlreadyPaid()
    {
        var unpaid = await CreateUnpaidFineAsync();
        Assert.True((await _loans.CollectFineAsync(unpaid.FineId, collectedByLibrarianId: 77)).IsSuccess);
        _audit.Entries.Clear();

        var second = await _loans.CollectFineAsync(unpaid.FineId, collectedByLibrarianId: 78);

        Assert.False(second.IsSuccess);
        Assert.Equal(ViolationKind.Conflict, second.Violation!.Kind);
        Assert.Equal(ApiErrorCodes.FineAlreadyPaid, second.Violation.Code);
        Assert.Empty(_audit.Entries);
    }

    [Fact]
    public async Task BE_306_BR_38_RaceBeforeLockFine_SecondCallerSeesPaidAndFailsWithFineAlreadyPaid()
    {
        var unpaid = await CreateUnpaidFineAsync();
        _repo.BeforeLockFine = (repo, id) =>
        {
            repo.Fines[id].Status = FineStatus.Paid;
            repo.Fines[id].PaidAt = _clock.Now.AddMinutes(-1);
            repo.Fines[id].CollectedBy = 55;
            repo.Fines[id].PaymentMethod = "Cash";
        };

        var result = await _loans.CollectFineAsync(unpaid.FineId, collectedByLibrarianId: 77);

        Assert.False(result.IsSuccess);
        Assert.Equal(ViolationKind.Conflict, result.Violation!.Kind);
        Assert.Equal(ApiErrorCodes.FineAlreadyPaid, result.Violation.Code);
    }
}
