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

    [Fact]
    public void BR_19_D_25_TryGenerate_ExceedingMaxLength_ReturnsError()
    {
        var ok = BarcodeSequence.TryGenerate("LB-99", 2, 5, out _, out var error);

        Assert.False(ok);
        Assert.False(string.IsNullOrWhiteSpace(error));
    }
}
