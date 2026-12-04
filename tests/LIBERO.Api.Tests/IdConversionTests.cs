using LIBERO.Api.Persistence;
using Xunit;

namespace LIBERO.Api.Tests;

/// <summary>D-28: ranh giới long (DB) ↔ int (Contracts) không bao giờ cắt cụt âm thầm.</summary>
public class IdConversionTests
{
    [Theory]
    [InlineData(1L, 1)]
    [InlineData(0L, 0)]
    [InlineData(2_147_483_647L, int.MaxValue)] // biên trên
    public void D_28_ToContract_FitsInInt_IsExact(long db, int expected)
        => Assert.Equal(expected, IdConversion.ToContract(db));

    [Theory]
    [InlineData(2_147_483_648L)]   // int.MaxValue + 1: trước đây (int) cast sẽ ra −2147483648
    [InlineData(4_294_967_297L)]   // cắt cụt sẽ ra 1: trùng id của dòng khác
    [InlineData(long.MaxValue)]
    [InlineData(-2_147_483_649L)]
    public void D_28_ToContract_OutOfRange_Throws_NeverTruncates(long db)
        => Assert.Throws<OverflowException>(() => IdConversion.ToContract(db));

    [Fact]
    public void D_28_ToContract_Nullable_KeepsNull()
    {
        Assert.Null(IdConversion.ToContract((long?)null));
        Assert.Equal(7, IdConversion.ToContract((long?)7));
        Assert.Throws<OverflowException>(() => IdConversion.ToContract((long?)long.MaxValue));
    }

    [Theory]
    [InlineData(int.MaxValue)]
    [InlineData(int.MinValue)]
    [InlineData(5)]
    public void D_28_ToDb_WidensWithoutLoss(int contractId)
        => Assert.Equal((long)contractId, IdConversion.ToDb(contractId));
}
