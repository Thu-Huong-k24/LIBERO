using LIBERO.Api.Domain;
using Xunit;

namespace LIBERO.Api.Tests.Domain;

public class BarcodeSequenceTests
{
    [Fact]
    public void BR_19_D_25_TryGenerate_PreservesPrefixAndZeroPadding()
    {
        var ok = BarcodeSequence.TryGenerate("LB-000123", 3, 50, out var barcodes, out var error);

        Assert.True(ok);
        Assert.Null(error);
        Assert.Equal(["LB-000123", "LB-000124", "LB-000125"], barcodes);
    }

    [Fact]
    public void BR_19_D_25_TryGenerate_CarriesOverWidthAndHandlesSuffix()
    {
        Assert.True(BarcodeSequence.TryGenerate("LB-0099", 3, 50, out var rolled, out _));
        Assert.Equal(["LB-0099", "LB-0100", "LB-0101"], rolled);

        Assert.True(BarcodeSequence.TryGenerate("B12-001-A", 2, 50, out var withSuffix, out _));
        Assert.Equal(["B12-001-A", "B12-002-A"], withSuffix);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("LB-ABC")]
    public void BR_19_D_25_TryGenerate_WithoutDigits_ReturnsError(string startBarcode)
    {
        var ok = BarcodeSequence.TryGenerate(startBarcode, 1, 50, out var barcodes, out var error);

        Assert.False(ok);
        Assert.Empty(barcodes);
        Assert.False(string.IsNullOrWhiteSpace(error));
    }

    [Theory]
    [InlineData(BarcodeSequence.MaxCount + 1)]
    [InlineData(int.MaxValue)]
    public void BR_19_D_36_TryGenerate_CountAboveMax_ReturnsError_WithoutAllocating(int count)
    {
        var ok = BarcodeSequence.TryGenerate("B0000000001", count, 50, out var barcodes, out var error);

        Assert.False(ok);
        Assert.Empty(barcodes);
        Assert.Contains(BarcodeSequence.MaxCount.ToString(), error);
    }

    [Fact]
    public void BR_19_D_36_TryGenerate_CountExactlyMax_GeneratesAll()
    {
        var ok = BarcodeSequence.TryGenerate("B0001", BarcodeSequence.MaxCount, 50, out var barcodes, out _);

        Assert.True(ok);
        Assert.Equal(BarcodeSequence.MaxCount, barcodes.Count);
        Assert.Equal("B1000", barcodes[^1]);
    }

    [Fact]
    public void BR_19_D_25_TryGenerate_ExceedingMaxLength_ReturnsError()
    {
        var ok = BarcodeSequence.TryGenerate("LB-99", 2, 5, out _, out var error);

        Assert.False(ok);
        Assert.False(string.IsNullOrWhiteSpace(error));
    }

    // ---- Lab 2: BarcodeGen ----

    [Fact]
    public void BR_19_TryGenerate_CountZero_ReturnsError()
    {
        Assert.False(BarcodeSequence.TryGenerate("LB-001", 0, 50, out var barcodes, out var error));
        Assert.Empty(barcodes);
        Assert.False(string.IsNullOrWhiteSpace(error));
    }

    [Fact]
    public void BR_19_TryGenerate_CountOne_ReturnsStartBarcodeOnly()
    {
        Assert.True(BarcodeSequence.TryGenerate("LB-001", 1, 50, out var barcodes, out _));
        Assert.Equal(["LB-001"], barcodes);
    }

    [Fact]
    public void BR_19_TryGenerate_NumberLargerThan64Bits_Increments()
    {
        Assert.True(BarcodeSequence.TryGenerate("99999999999999999999", 2, 50, out var barcodes, out _));
        Assert.Equal(["99999999999999999999", "100000000000000000000"], barcodes);
    }

    [Fact]
    public void BR_19_TryGenerate_NullStart_ReturnsError()
    {
        Assert.False(BarcodeSequence.TryGenerate(null, 1, 50, out var barcodes, out var error));
        Assert.Empty(barcodes);
        Assert.False(string.IsNullOrWhiteSpace(error));
    }

    [Fact]
    public void BR_19_TryGenerate_LastCodeExactlyAtMaxLength_Succeeds()
    {
        Assert.True(BarcodeSequence.TryGenerate("A9", 2, 3, out var barcodes, out _));
        Assert.Equal(["A9", "A10"], barcodes);
    }
}
