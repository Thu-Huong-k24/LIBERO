using LIBERO.Api.Domain;
using NUnit.Framework;

namespace LIBERO.NUnitTests;

[TestFixture]
public class LoanRulesTests
{
    private static readonly TimeSpan VnOffset = TimeSpan.FromHours(7);

    [Test(Description = "UTCID01 - Returned on same VN calendar day at later hour gives 0 overdue days")]
    [Category("Normal")]
    public void UTCID01_SameDayLaterHour_ReturnsZero()
    {
        var due = new DateTimeOffset(2026, 12, 10, 9, 0, 0, VnOffset);
        var returned = new DateTimeOffset(2026, 12, 10, 23, 59, 59, VnOffset);
        Assert.That(LoanRules.OverdueDays(due, returned), Is.EqualTo(0));
    }

    [Test(Description = "UTCID02 - Returned earlier than due date gives 0 overdue days")]
    [Category("Normal")]
    public void UTCID02_ReturnedEarly_ReturnsZero()
    {
        var due = new DateTimeOffset(2026, 12, 10, 17, 0, 0, VnOffset);
        var returned = new DateTimeOffset(2026, 12, 8, 10, 0, 0, VnOffset);
        Assert.That(LoanRules.OverdueDays(due, returned), Is.EqualTo(0));
    }

    [Test(Description = "UTCID03 - UTC instant crosses midnight but still same VN day (18:00 UTC = 01:00+1 VN vs 22:00 VN)")]
    [Category("Boundary")]
    public void UTCID03_CrossUtcMidnightSameVnDay_ReturnsZero()
    {
        // Both instants fall on 2026-12-10 in UTC+7: 01:00 VN (Dec 9 18:00 UTC) and 22:00 VN (Dec 10 15:00 UTC)
        var due = new DateTimeOffset(2026, 12, 9, 18, 0, 0, TimeSpan.Zero);
        var returned = new DateTimeOffset(2026, 12, 10, 15, 0, 0, TimeSpan.Zero);
        Assert.That(LoanRules.OverdueDays(due, returned), Is.EqualTo(0));
    }

    [Test(Description = "UTCID04 - Boundary 23:59:59 VN vs 00:00:01 next day VN gives 1 overdue day")]
    [Category("Boundary")]
    public void UTCID04_TwoSecondsAcrossVnMidnight_ReturnsOne()
    {
        var due = new DateTimeOffset(2026, 12, 10, 23, 59, 59, VnOffset);
        var returned = new DateTimeOffset(2026, 12, 11, 0, 0, 1, VnOffset);
        Assert.That(LoanRules.OverdueDays(due, returned), Is.EqualTo(1));
    }

    [Test(Description = "UTCID05 - Returned 3 calendar days late returns 3")]
    [Category("Normal")]
    public void UTCID05_ThreeDaysLate_ReturnsThree()
    {
        var due = new DateTimeOffset(2026, 12, 10, 10, 0, 0, VnOffset);
        var returned = new DateTimeOffset(2026, 12, 13, 8, 0, 0, VnOffset);
        Assert.That(LoanRules.OverdueDays(due, returned), Is.EqualTo(3));
    }

    [Test(Description = "UTCID06 - LateFine computes overdueDays * fineRate")]
    [Category("Normal")]
    public void UTCID06_LateFine_ComputesProduct()
    {
        var due = new DateTimeOffset(2026, 12, 10, 10, 0, 0, VnOffset);
        var returned = new DateTimeOffset(2026, 12, 13, 10, 0, 0, VnOffset);
        var days = LoanRules.OverdueDays(due, returned);
        Assert.That(LoanRules.LateFine(days, 5000m), Is.EqualTo(15000m));
    }

    [Test(Description = "UTCID07 - Negative overdueDays throws ArgumentOutOfRangeException in LateFine")]
    [Category("Abnormal")]
    public void UTCID07_NegativeDaysInLateFine_ThrowsArgumentOutOfRange()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => LoanRules.LateFine(-1, 5000m));
    }
}
