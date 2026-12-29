using LIBERO.Api.Domain;
using LIBERO.Contracts.Books;
using Xunit;

namespace LIBERO.Api.Tests.Domain;

public class BookAvailabilityRulesTests
{
    [Theory]
    [InlineData(0, BookAvailabilityStatus.Unavailable)]
    [InlineData(-1, BookAvailabilityStatus.Unavailable)]
    [InlineData(1, BookAvailabilityStatus.Limited)]
    [InlineData(2, BookAvailabilityStatus.Limited)]
    [InlineData(3, BookAvailabilityStatus.Limited)]
    [InlineData(4, BookAvailabilityStatus.Available)]
    [InlineData(10, BookAvailabilityStatus.Available)]
    public void FR_CAT_05_BR_08_GetStatus_ReturnsExpectedStatusAtBoundaries(int availableCopies, BookAvailabilityStatus expected)
    {
        Assert.Equal(expected, BookAvailabilityRules.GetStatus(availableCopies));
    }

    [Fact]
    public void BR_08_GetStatus_MaxValue_IsAvailable()
    {
        Assert.Equal(BookAvailabilityStatus.Available, BookAvailabilityRules.GetStatus(int.MaxValue));
    }
}
