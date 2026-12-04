using LIBERO.Api.Persistence;
using Xunit;

namespace LIBERO.Api.Tests.Persistence;

public class TextNormalizerTests
{
    [Theory]
    [InlineData("Giải thuật và Lập trình", "giai thuat va lap trinh")]
    [InlineData("Đỗ   Đình   Vũ", "do dinh vu")]
    [InlineData("  CẤU TRÚC DỮ LIỆU  ", "cau truc du lieu")]
    [InlineData("Clean Code", "clean code")]
    [InlineData(null, "")]
    [InlineData("   ", "")]
    public void FR_CAT_01_Normalize_RemovesDiacriticsAndLowercases(string? input, string expected)
    {
        Assert.Equal(expected, TextNormalizer.Normalize(input));
    }

    [Theory]
    [InlineData("978-0-262-04630-5", "9780262046305")]
    [InlineData("978 604 0 001", "9786040001")]
    [InlineData("0-13-449416-X", "013449416x")]
    public void FR_CAT_01_NormalizeIsbn_StripsHyphensAndWhitespace(string input, string expected)
    {
        Assert.Equal(expected, TextNormalizer.NormalizeIsbn(input));
    }

    [Fact]
    public void FR_CAT_01_BuildBookSearchText_IncludesAllSearchableFieldsWithinLimit()
    {
        var text = TextNormalizer.BuildBookSearchText(
            title: "Đắc Nhân Tâm",
            isbn: "978-604-0-001",
            authorName: "Dale Carnegie",
            callNumber: "158.1 CAR");

        Assert.Contains("dac nhan tam", text);
        Assert.Contains("dale carnegie", text);
        Assert.Contains("978-604-0-001", text);
        Assert.Contains("9786040001", text);
        Assert.Contains("158.1 car", text);
        Assert.True(text.Length <= TextNormalizer.BookSearchTextMaxLength);
    }

    [Fact]
    public void FR_CAT_01_BuildBookSearchText_SupportsMultipleAuthors()
    {
        var text = TextNormalizer.BuildBookSearchText(
            title: "Design Patterns",
            isbn: "978-0-201-63361-0",
            authorNames: ["Erich Gamma", "Richard Helm", "Ralph Johnson"],
            callNumber: "005.1 DES");

        Assert.Contains("erich gamma", text);
        Assert.Contains("richard helm", text);
        Assert.Contains("ralph johnson", text);
    }
}
