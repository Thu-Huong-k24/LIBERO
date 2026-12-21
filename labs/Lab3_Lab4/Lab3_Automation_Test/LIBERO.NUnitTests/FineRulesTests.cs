using LIBERO.Api.Domain;
using LIBERO.Contracts.Books;
using LIBERO.Contracts.Loans;
using NUnit.Framework;

namespace LIBERO.NUnitTests;

[TestFixture]
public class FineRulesTests
{
    private static readonly TimeSpan VnOffset = TimeSpan.FromHours(7);
    private static readonly DateTimeOffset Due = new(2026, 12, 10, 14, 0, 0, VnOffset);

    [Test(Description = "UTCID01 - On-time Good return produces 0 fines and restores copy to Available (+1)")]
    [Category("Normal")]
    public void UTCID01_OnTimeGood_NoFineAndAvailablePlusOne()
    {
        var settlement = FineRules.SettleReturn(Due, Due, ReturnCondition.Good, 380000m, 5000m);
        Assert.Multiple(() =>
        {
            Assert.That(settlement.OverdueDays, Is.EqualTo(0));
            Assert.That(settlement.Fines, Is.Empty);
            Assert.That(settlement.Total, Is.EqualTo(0m));
            Assert.That(settlement.Copy.To, Is.EqualTo(CopyStatus.Available));
            Assert.That(settlement.Copy.AvailableDelta, Is.EqualTo(1));
        });
    }

    [Test(Description = "UTCID02 - 3 days late Good return produces 15,000 VND Overdue fine and Available (+1)")]
    [Category("Normal")]
    public void UTCID02_ThreeDaysLateGood_OverdueFineAndAvailablePlusOne()
    {
        var settlement = FineRules.SettleReturn(Due, Due.AddDays(3), ReturnCondition.Good, 380000m, 5000m);
        Assert.Multiple(() =>
        {
            Assert.That(settlement.OverdueDays, Is.EqualTo(3));
            Assert.That(settlement.Fines, Has.Count.EqualTo(1));
            Assert.That(settlement.Fines[0], Is.EqualTo(new FineLine(FineType.Overdue, 15000m)));
            Assert.That(settlement.Total, Is.EqualTo(15000m));
            Assert.That(settlement.Copy.To, Is.EqualTo(CopyStatus.Available));
            Assert.That(settlement.Copy.AvailableDelta, Is.EqualTo(1));
        });
    }

    [Test(Description = "UTCID03 - On-time Damaged return produces BookPrice + 20,000 and Withdrawn (0)")]
    [Category("Normal")]
    public void UTCID03_OnTimeDamaged_CompensationAndWithdrawn()
    {
        var settlement = FineRules.SettleReturn(Due, Due, ReturnCondition.Damaged, 380000m, 5000m);
        Assert.Multiple(() =>
        {
            Assert.That(settlement.Fines, Has.Count.EqualTo(1));
            Assert.That(settlement.Fines[0], Is.EqualTo(new FineLine(FineType.Damaged, 400000m)));
            Assert.That(settlement.Total, Is.EqualTo(400000m));
            Assert.That(settlement.Copy.To, Is.EqualTo(CopyStatus.Withdrawn));
            Assert.That(settlement.Copy.AvailableDelta, Is.EqualTo(0));
        });
    }

    [Test(Description = "UTCID04 - 3 days late Damaged return (Clean Architecture 380k) produces 415,000 VND total")]
    [Category("Normal")]
    public void UTCID04_ThreeDaysLateDamaged_Combined415kAndWithdrawn()
    {
        var settlement = FineRules.SettleReturn(Due, Due.AddDays(3), ReturnCondition.Damaged, 380000m, 5000m);
        Assert.Multiple(() =>
        {
            Assert.That(settlement.OverdueDays, Is.EqualTo(3));
            Assert.That(settlement.Fines, Has.Count.EqualTo(2));
            Assert.That(settlement.Fines[0], Is.EqualTo(new FineLine(FineType.Overdue, 15000m)));
            Assert.That(settlement.Fines[1], Is.EqualTo(new FineLine(FineType.Damaged, 400000m)));
            Assert.That(settlement.Total, Is.EqualTo(415000m));
            Assert.That(settlement.Copy.To, Is.EqualTo(CopyStatus.Withdrawn));
            Assert.That(settlement.Copy.AvailableDelta, Is.EqualTo(0));
        });
    }

    [Test(Description = "UTCID05 - On-time Lost return produces Lost compensation and Withdrawn (0)")]
    [Category("Normal")]
    public void UTCID05_OnTimeLost_LostCompensationAndWithdrawn()
    {
        var settlement = FineRules.SettleReturn(Due, Due, ReturnCondition.Lost, 120000m, 5000m);
        Assert.Multiple(() =>
        {
            Assert.That(settlement.Fines, Has.Count.EqualTo(1));
            Assert.That(settlement.Fines[0], Is.EqualTo(new FineLine(FineType.Lost, 140000m)));
            Assert.That(settlement.Copy.To, Is.EqualTo(CopyStatus.Withdrawn));
            Assert.That(settlement.Copy.AvailableDelta, Is.EqualTo(0));
        });
    }

    [Test(Description = "UTCID06 - 2 days late Lost return produces Overdue + Lost fines")]
    [Category("Normal")]
    public void UTCID06_TwoDaysLateLost_CombinedFines()
    {
        var settlement = FineRules.SettleReturn(Due, Due.AddDays(2), ReturnCondition.Lost, 100000m, 5000m);
        Assert.Multiple(() =>
        {
            Assert.That(settlement.Fines, Has.Count.EqualTo(2));
            Assert.That(settlement.Total, Is.EqualTo(130000m));
        });
    }

    [Test(Description = "UTCID07 - Boundary BookPrice = 0 Damaged still charges 20,000 VND processing fee")]
    [Category("Boundary")]
    public void UTCID07_ZeroBookPriceDamaged_ProcessingFee20k()
    {
        var settlement = FineRules.SettleReturn(Due, Due, ReturnCondition.Damaged, 0m, 5000m);
        Assert.That(settlement.Total, Is.EqualTo(20000m));
    }

    [Test(Description = "UTCID08 - Negative bookPrice throws ArgumentOutOfRangeException")]
    [Category("Abnormal")]
    public void UTCID08_NegativeBookPrice_ThrowsArgumentOutOfRange()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            FineRules.SettleReturn(Due, Due, ReturnCondition.Damaged, -1000m, 5000m));
    }
}
