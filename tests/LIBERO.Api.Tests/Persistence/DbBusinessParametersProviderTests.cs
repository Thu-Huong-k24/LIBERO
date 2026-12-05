using LIBERO.Api.Persistence;
using Xunit;

namespace LIBERO.Api.Tests.Persistence;

/// <summary>Kiểm tra phân tích số từ JSONB <c>system_configs</c> (BR-35).</summary>
public class DbBusinessParametersProviderTests
{
    [Theory]
    [InlineData("72", 72)]
    [InlineData("72.0", 72)]
    [InlineData("72.00", 72)]
    [InlineData("1", 1)]
    public void BR_35_ParsePositiveInt_AcceptsIntegerRepresentedAsDecimal(string json, int expected)
        => Assert.Equal(expected, DbBusinessParametersProvider.ParsePositiveInt("ReserveHours", json));

    [Theory]
    [InlineData("72.5")]
    [InlineData("0")]
    [InlineData("-5")]
    [InlineData("\"72\"")]
    [InlineData("true")]
    [InlineData("99999999999")]
    public void BR_35_ParsePositiveInt_RejectsNonPositiveNonIntegerOrOutOfRange(string json)
        => Assert.Throws<InvalidOperationException>(() => DbBusinessParametersProvider.ParsePositiveInt("ReserveHours", json));

    [Theory]
    [InlineData("5000", 5000)]
    [InlineData("5000.5", 5000.5)]
    public void BR_35_ParsePositiveDecimal_AcceptsPositiveNumbers(string json, decimal expected)
        => Assert.Equal(expected, DbBusinessParametersProvider.ParsePositiveDecimal("FineRate", json));

    [Theory]
    [InlineData("0")]
    [InlineData("-1")]
    [InlineData("false")]
    public void BR_35_ParsePositiveDecimal_RejectsNonPositiveOrNonNumeric(string json)
        => Assert.Throws<InvalidOperationException>(() => DbBusinessParametersProvider.ParsePositiveDecimal("FineRate", json));
}

