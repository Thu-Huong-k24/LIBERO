using LIBERO.Api.Domain;
using LIBERO.Contracts.Common;
using LIBERO.Contracts.Loans;
using NUnit.Framework;

namespace LIBERO.NUnitTests;

[TestFixture]
public class RenewalRulesTests
{
    private static readonly TimeSpan VnOffset = TimeSpan.FromHours(7);
    private static readonly DateTimeOffset Due = new(2026, 12, 20, 10, 0, 0, VnOffset);

    [Test(Description = "UTCID01 - Valid Borrowed loan with 0 renewals extends DueDate by 7 days")]
    [Category("Normal")]
    public void UTCID01_ValidRenewal_Extends7DaysAndIncrementsCount()
    {
        var ctx = new RenewalContext(LoanStatus.Borrowed, RenewCount: 0, Due, Due.AddDays(-2), false, false);
        var result = RenewalRules.Evaluate(ctx);
        Assert.That(result.IsSuccess, Is.True);
        Assert.Multiple(() =>
        {
            Assert.That(result.Value.NewDueDate, Is.EqualTo(Due.AddDays(7)));
            Assert.That(result.Value.NewRenewCount, Is.EqualTo(1));
        });
    }

    [Test(Description = "UTCID02 - Boundary renewal on same VN calendar day as DueDate is allowed")]
    [Category("Boundary")]
    public void UTCID02_SameCalendarDayAsDueDate_Allowed()
    {
        var nowSameDayEvening = new DateTimeOffset(2026, 12, 20, 23, 0, 0, VnOffset);
        var ctx = new RenewalContext(LoanStatus.Borrowed, RenewCount: 0, Due, nowSameDayEvening, false, false);
        var result = RenewalRules.Evaluate(ctx);
        Assert.That(result.IsSuccess, Is.True);
        Assert.That(result.Value.NewDueDate, Is.EqualTo(Due.AddDays(7)));
    }

    [Test(Description = "UTCID03 - Returned loan fails with LoanAlreadyReturned")]
    [Category("Abnormal")]
    public void UTCID03_ReturnedLoan_FailsLoanAlreadyReturned()
    {
        var ctx = new RenewalContext(LoanStatus.Returned, RenewCount: 0, Due, Due.AddDays(-1), false, false);
        var result = RenewalRules.Evaluate(ctx);
        Assert.That(result.IsSuccess, Is.False);
        Assert.That(result.Violation!.Code, Is.EqualTo(ApiErrorCodes.LoanAlreadyReturned));
    }

    [Test(Description = "UTCID04 - RenewCount >= 1 fails with RenewalLimitReached")]
    [Category("Boundary")]
    public void UTCID04_MaxRenewalsReached_FailsRenewalLimitReached()
    {
        var ctx = new RenewalContext(LoanStatus.Borrowed, RenewCount: 1, Due, Due.AddDays(-1), false, false);
        var result = RenewalRules.Evaluate(ctx);
        Assert.That(result.IsSuccess, Is.False);
        Assert.That(result.Violation!.Code, Is.EqualTo(ApiErrorCodes.RenewalLimitReached));
    }

    [Test(Description = "UTCID05 - Overdue status fails with LoanOverdue")]
    [Category("Abnormal")]
    public void UTCID05_OverdueStatus_FailsLoanOverdue()
    {
        var ctx = new RenewalContext(LoanStatus.Overdue, RenewCount: 0, Due, Due.AddDays(1), false, false);
        var result = RenewalRules.Evaluate(ctx);
        Assert.That(result.IsSuccess, Is.False);
        Assert.That(result.Violation!.Code, Is.EqualTo(ApiErrorCodes.LoanOverdue));
    }

    [Test(Description = "UTCID06 - Borrowed status past DueDate VN day fails with LoanOverdue")]
    [Category("Boundary")]
    public void UTCID06_PastDueDateCalendarDay_FailsLoanOverdue()
    {
        var nextDayMorning = new DateTimeOffset(2026, 12, 21, 0, 1, 0, VnOffset);
        var ctx = new RenewalContext(LoanStatus.Borrowed, RenewCount: 0, Due, nextDayMorning, false, false);
        var result = RenewalRules.Evaluate(ctx);
        Assert.That(result.IsSuccess, Is.False);
        Assert.That(result.Violation!.Code, Is.EqualTo(ApiErrorCodes.LoanOverdue));
    }

    [Test(Description = "UTCID07 - Reader with unpaid fines fails with ReaderHasUnpaidFines")]
    [Category("Abnormal")]
    public void UTCID07_ReaderHasUnpaidFines_FailsRenewBlockedByFines()
    {
        var ctx = new RenewalContext(LoanStatus.Borrowed, RenewCount: 0, Due, Due.AddDays(-1), ReaderHasUnpaidFines: true, false);
        var result = RenewalRules.Evaluate(ctx);
        Assert.That(result.IsSuccess, Is.False);
        Assert.That(result.Violation!.Code, Is.EqualTo(ApiErrorCodes.ReaderHasUnpaidFines));
    }

    [Test(Description = "UTCID08 - Book reserved by others fails with BookReservedByOthers")]
    [Category("Abnormal")]
    public void UTCID08_BookReservedByOthers_FailsBookReservedByOthers()
    {
        var ctx = new RenewalContext(LoanStatus.Borrowed, RenewCount: 0, Due, Due.AddDays(-1), false, BookReservedByOthers: true);
        var result = RenewalRules.Evaluate(ctx);
        Assert.That(result.IsSuccess, Is.False);
        Assert.That(result.Violation!.Code, Is.EqualTo(ApiErrorCodes.BookReservedByOthers));
    }
}
