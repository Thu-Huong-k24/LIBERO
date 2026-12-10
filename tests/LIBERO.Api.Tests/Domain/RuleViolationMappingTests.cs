using LIBERO.Api.Domain;
using LIBERO.Api.Middleware;
using LIBERO.Contracts.Common;
using Xunit;

namespace LIBERO.Api.Tests.Domain;

/// <summary>BE-310/BE-004: RuleViolation → ApiException → ApiError (BR-42, BR-43, BR-44).</summary>
public class RuleViolationMappingTests
{
    [Theory]
    [InlineData(ViolationKind.NotFound, 404)]
    [InlineData(ViolationKind.Forbidden, 403)]
    [InlineData(ViolationKind.Conflict, 409)]
    public void BR_42_BR_43_BR_44_Kind_MapsToHttpStatus_KeepingCodeAndMessage(ViolationKind kind, int status)
    {
        var violation = new RuleViolation(kind, ApiErrorCodes.LoanLimitExceeded, "Thông báo tiếng Việt.");

        var ex = violation.ToApiException();

        Assert.Equal(status, ex.StatusCode);
        Assert.Equal(ApiErrorCodes.LoanLimitExceeded, ex.Code);
        Assert.Equal("Thông báo tiếng Việt.", ex.Message);
    }

    [Fact]
    public void SameCode_AccountLocked_Is403ForReservation_And409ForEligibility()
    {
        Assert.Equal(403, Violations.AccountLocked(ViolationKind.Forbidden).ToApiException().StatusCode);
        Assert.Equal(409, Violations.AccountLocked(ViolationKind.Conflict, forCounterStaff: true).ToApiException().StatusCode);
    }

    [Fact]
    public void GetOrThrow_ReturnsValueOnSuccess_ThrowsApiExceptionOnViolation()
    {
        Assert.Equal(5, Result<int>.Ok(5).GetOrThrow());

        var ex = Assert.Throws<ApiException>(() => Result<int>.Fail(Violations.BookUnavailable()).GetOrThrow());
        Assert.Equal(409, ex.StatusCode);
        Assert.Equal(ApiErrorCodes.BookUnavailable, ex.Code);
    }

    [Fact]
    public void Result_ValueOnFailure_Throws()
    {
        Assert.Throws<InvalidOperationException>(() => _ = Result<int>.Fail(Violations.BookNotFound()).Value);
    }

    [Fact]
    public void EveryConflictViolation_UsesAnApiErrorCodesConstant_AndHasVietnameseMessage()
    {
        var known = typeof(ApiErrorCodes).GetFields().Select(f => (string?)f.GetRawConstantValue()).ToHashSet();
        var violations = new[]
        {
            Violations.ReaderNotFound(), Violations.BookNotFound(), Violations.ReservationNotFound(), Violations.LoanNotFound(),
            Violations.NotReservationOwner(), Violations.NotLoanOwner(),
            Violations.AccountLocked(ViolationKind.Forbidden), Violations.AccountLocked(ViolationKind.Conflict, true),
            Violations.UnpaidFines(1000m, true), Violations.UnpaidFines(1000m, false), Violations.OverdueLoans(1),
            Violations.LoanLimitExceeded(5, 1, 5), Violations.DuplicateReservation(), Violations.BookUnavailable(),
            Violations.ConcurrencyConflict(), Violations.CopyNotAvailable(), Violations.ReservationNotActionable(),
            Violations.ReservationExpired(), Violations.LoanAlreadyReturned(), Violations.RenewalLimitReached(),
            Violations.LoanOverdue(), Violations.RenewBlockedByFines(), Violations.BookReservedByOthers(),
            Violations.FineNotFound(), Violations.FineAlreadyPaid()
        };

        Assert.All(violations, v =>
        {
            Assert.False(string.IsNullOrWhiteSpace(v.Message));
            if (v.Kind == ViolationKind.Conflict) Assert.Contains(v.Code, known);
        });
    }
}
