using LIBERO.Api.Domain;
using LIBERO.Contracts.Books;
using NUnit.Framework;

namespace LIBERO.NUnitTests;

[TestFixture]
public class BookAvailabilityRulesTests
{
    [TestCase(5, ExpectedResult = BookAvailabilityStatus.Available,
        Category = "Normal", TestName = "UTCID01 - GetStatus_5Copies_ReturnsAvailable")]
    [TestCase(4, ExpectedResult = BookAvailabilityStatus.Available,
        Category = "Boundary", TestName = "UTCID02 - GetStatus_4Copies_BoundaryReturnsAvailable")]
    [TestCase(3, ExpectedResult = BookAvailabilityStatus.Limited,
        Category = "Boundary", TestName = "UTCID03 - GetStatus_3Copies_BoundaryReturnsLimited")]
    [TestCase(2, ExpectedResult = BookAvailabilityStatus.Limited,
        Category = "Normal", TestName = "UTCID04 - GetStatus_2Copies_ReturnsLimited")]
    [TestCase(1, ExpectedResult = BookAvailabilityStatus.Limited,
        Category = "Boundary", TestName = "UTCID05 - GetStatus_1Copy_BoundaryReturnsLimited")]
    [TestCase(0, ExpectedResult = BookAvailabilityStatus.Unavailable,
        Category = "Boundary", TestName = "UTCID06 - GetStatus_0Copies_BoundaryReturnsUnavailable")]
    [TestCase(-1, ExpectedResult = BookAvailabilityStatus.Unavailable,
        Category = "Abnormal", TestName = "UTCID07 - GetStatus_NegativeCopies_ReturnsUnavailable")]
    public BookAvailabilityStatus GetStatus_ReturnsExpectedAvailability(int availableCopies)
    {
        return BookAvailabilityRules.GetStatus(availableCopies);
    }
}
