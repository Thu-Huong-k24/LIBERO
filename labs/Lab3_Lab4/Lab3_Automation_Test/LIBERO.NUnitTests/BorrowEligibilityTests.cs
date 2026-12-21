using LIBERO.Api.Domain;
using LIBERO.Contracts.Common;
using LIBERO.Contracts.Users;
using NUnit.Framework;

namespace LIBERO.NUnitTests;

[TestFixture]
public class BorrowEligibilityTests
{
    private static readonly BusinessParameters DefaultParams = BusinessParameters.Default;

    [Test(Description = "UTCID01 - Eligible active reader within limit returns null")]
    [Category("Normal")]
    public void UTCID01_EligibleActiveReader_ReturnsNull()
    {
        var ctx = new BorrowEligibilityContext(UserStatus.Active, ActiveLoanCount: 1, OverdueLoanCount: 0, UnpaidFineAmount: 0m);
        var violation = BorrowEligibility.Check(ctx, DefaultParams, requestedCount: 2);
        Assert.That(violation, Is.Null);
    }

    [Test(Description = "UTCID02 - Boundary exact MaxBooks allowed (4 + 1 == 5)")]
    [Category("Boundary")]
    public void UTCID02_ExactMaxBooksBoundary_ReturnsNull()
    {
        var ctx = new BorrowEligibilityContext(UserStatus.Active, ActiveLoanCount: 4, OverdueLoanCount: 0, UnpaidFineAmount: 0m);
        var violation = BorrowEligibility.Check(ctx, DefaultParams, requestedCount: 1);
        Assert.That(violation, Is.Null);
    }

    [Test(Description = "UTCID03 - Locked account has highest priority even with fines and overdue")]
    [Category("Abnormal")]
    public void UTCID03_LockedAccount_TakesPriorityOverFinesAndOverdue()
    {
        var ctx = new BorrowEligibilityContext(UserStatus.Locked, ActiveLoanCount: 5, OverdueLoanCount: 2, UnpaidFineAmount: 50000m);
        var violation = BorrowEligibility.Check(ctx, DefaultParams, requestedCount: 1);
        Assert.That(violation, Is.Not.Null);
        Assert.Multiple(() =>
        {
            Assert.That(violation!.Kind, Is.EqualTo(ViolationKind.Conflict));
            Assert.That(violation.Code, Is.EqualTo(ApiErrorCodes.AccountLocked));
        });
    }

    [Test(Description = "UTCID04 - Unpaid fines block borrowing before overdue check")]
    [Category("Abnormal")]
    public void UTCID04_UnpaidFines_TakesPriorityOverOverdue()
    {
        var ctx = new BorrowEligibilityContext(UserStatus.Active, ActiveLoanCount: 2, OverdueLoanCount: 1, UnpaidFineAmount: 15000m);
        var violation = BorrowEligibility.Check(ctx, DefaultParams, requestedCount: 1);
        Assert.That(violation, Is.Not.Null);
        Assert.That(violation!.Code, Is.EqualTo(ApiErrorCodes.ReaderHasUnpaidFines));
    }

    [Test(Description = "UTCID05 - Boundary minimal positive unpaid fine (1 VND) blocks borrowing")]
    [Category("Boundary")]
    public void UTCID05_MinimalUnpaidFine_BlocksBorrowing()
    {
        var ctx = new BorrowEligibilityContext(UserStatus.Active, ActiveLoanCount: 0, OverdueLoanCount: 0, UnpaidFineAmount: 1m);
        var violation = BorrowEligibility.Check(ctx, DefaultParams, requestedCount: 1);
        Assert.That(violation, Is.Not.Null);
        Assert.That(violation!.Code, Is.EqualTo(ApiErrorCodes.ReaderHasUnpaidFines));
    }

    [Test(Description = "UTCID06 - Overdue loan blocks borrowing before limit check")]
    [Category("Abnormal")]
    public void UTCID06_OverdueLoan_BlocksBorrowing()
    {
        var ctx = new BorrowEligibilityContext(UserStatus.Active, ActiveLoanCount: 5, OverdueLoanCount: 1, UnpaidFineAmount: 0m);
        var violation = BorrowEligibility.Check(ctx, DefaultParams, requestedCount: 1);
        Assert.That(violation, Is.Not.Null);
        Assert.That(violation!.Code, Is.EqualTo(ApiErrorCodes.ReaderHasOverdueLoans));
    }

    [Test(Description = "UTCID07 - Exceeding MaxBooks (4 + 2 > 5) returns LoanLimitExceeded")]
    [Category("Boundary")]
    public void UTCID07_ExceedingMaxBooks_ReturnsLoanLimitExceeded()
    {
        var ctx = new BorrowEligibilityContext(UserStatus.Active, ActiveLoanCount: 4, OverdueLoanCount: 0, UnpaidFineAmount: 0m);
        var violation = BorrowEligibility.Check(ctx, DefaultParams, requestedCount: 2);
        Assert.That(violation, Is.Not.Null);
        Assert.That(violation!.Code, Is.EqualTo(ApiErrorCodes.LoanLimitExceeded));
    }

    [Test(Description = "UTCID08 - RequestedCount = 0 throws ArgumentOutOfRangeException")]
    [Category("Abnormal")]
    public void UTCID08_RequestedCountZero_ThrowsArgumentOutOfRange()
    {
        var ctx = new BorrowEligibilityContext(UserStatus.Active, ActiveLoanCount: 0, OverdueLoanCount: 0, UnpaidFineAmount: 0m);
        Assert.Throws<ArgumentOutOfRangeException>(() => BorrowEligibility.Check(ctx, DefaultParams, requestedCount: 0));
    }

    [Test(Description = "UTCID09 - RequestedCount = -1 throws ArgumentOutOfRangeException")]
    [Category("Abnormal")]
    public void UTCID09_RequestedCountNegative_ThrowsArgumentOutOfRange()
    {
        var ctx = new BorrowEligibilityContext(UserStatus.Active, ActiveLoanCount: 0, OverdueLoanCount: 0, UnpaidFineAmount: 0m);
        Assert.Throws<ArgumentOutOfRangeException>(() => BorrowEligibility.Check(ctx, DefaultParams, requestedCount: -1));
    }
}
