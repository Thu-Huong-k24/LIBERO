using LIBERO.Api.Domain;
using NUnit.Framework;

namespace LIBERO.NUnitTests;

[TestFixture]
public class BarcodeSequenceTests
{
    [Test(Description = "UTCID01 - Generate 3 sequential barcodes preserving zero padding")]
    [Category("Normal")]
    public void UTCID01_ThreeBarcodes_PreservesZeroPadding()
    {
        var ok = BarcodeSequence.TryGenerate("LB-000123", 3, 50, out var barcodes, out var error);
        Assert.Multiple(() =>
        {
            Assert.That(ok, Is.True);
            Assert.That(error, Is.Null);
            Assert.That(barcodes, Is.EqualTo(new[] { "LB-000123", "LB-000124", "LB-000125" }));
        });
    }

    [Test(Description = "UTCID02 - Boundary count = 1 generates single trimmed barcode")]
    [Category("Boundary")]
    public void UTCID02_CountOne_ReturnsSingleTrimmedBarcode()
    {
        var ok = BarcodeSequence.TryGenerate("  LB-B002-1  ", 1, 50, out var barcodes, out var error);
        Assert.Multiple(() =>
        {
            Assert.That(ok, Is.True);
            Assert.That(error, Is.Null);
            Assert.That(barcodes, Is.EqualTo(new[] { "LB-B002-1" }));
        });
    }

    [Test(Description = "UTCID03 - Boundary count = MaxCount (1000) succeeds")]
    [Category("Boundary")]
    public void UTCID03_CountMax1000_Succeeds()
    {
        var ok = BarcodeSequence.TryGenerate("LB-0001", BarcodeSequence.MaxCount, 50, out var barcodes, out var error);
        Assert.Multiple(() =>
        {
            Assert.That(ok, Is.True);
            Assert.That(error, Is.Null);
            Assert.That(barcodes, Has.Count.EqualTo(1000));
            Assert.That(barcodes[999], Is.EqualTo("LB-1000"));
        });
    }

    [Test(Description = "UTCID04 - Abnormal count = 0 fails with range error")]
    [Category("Abnormal")]
    public void UTCID04_CountZero_ReturnsFalse()
    {
        var ok = BarcodeSequence.TryGenerate("LB-001", 0, 50, out var barcodes, out var error);
        Assert.Multiple(() =>
        {
            Assert.That(ok, Is.False);
            Assert.That(barcodes, Is.Empty);
            Assert.That(error, Is.EqualTo(BarcodeSequence.CountOutOfRangeMessage));
        });
    }

    [Test(Description = "UTCID05 - Boundary count = 1001 exceeds MaxCount and fails")]
    [Category("Boundary")]
    public void UTCID05_Count1001_ReturnsFalse()
    {
        var ok = BarcodeSequence.TryGenerate("LB-001", 1001, 50, out var barcodes, out var error);
        Assert.Multiple(() =>
        {
            Assert.That(ok, Is.False);
            Assert.That(barcodes, Is.Empty);
            Assert.That(error, Is.EqualTo(BarcodeSequence.CountOutOfRangeMessage));
        });
    }

    [Test(Description = "UTCID06 - Empty startBarcode fails")]
    [Category("Abnormal")]
    public void UTCID06_EmptyStartBarcode_ReturnsFalse()
    {
        var ok = BarcodeSequence.TryGenerate("   ", 2, 50, out var barcodes, out var error);
        Assert.Multiple(() =>
        {
            Assert.That(ok, Is.False);
            Assert.That(barcodes, Is.Empty);
            Assert.That(error, Is.Not.Null.And.Not.Empty);
        });
    }

    [Test(Description = "UTCID07 - StartBarcode without digits fails")]
    [Category("Abnormal")]
    public void UTCID07_NoDigitsInBarcode_ReturnsFalse()
    {
        var ok = BarcodeSequence.TryGenerate("LB-ABC", 2, 50, out var barcodes, out var error);
        Assert.Multiple(() =>
        {
            Assert.That(ok, Is.False);
            Assert.That(barcodes, Is.Empty);
            Assert.That(error, Does.Contain("chữ số"));
        });
    }

    [Test(Description = "UTCID08 - Generated last barcode exceeding maxLength fails")]
    [Category("Boundary")]
    public void UTCID08_ExceedingMaxLength_ReturnsFalse()
    {
        var ok = BarcodeSequence.TryGenerate("LB-99", 2, 5, out var barcodes, out var error);
        Assert.Multiple(() =>
        {
            Assert.That(ok, Is.False);
            Assert.That(barcodes, Is.Empty);
            Assert.That(error, Does.Contain("vượt quá 5"));
        });
    }
}
