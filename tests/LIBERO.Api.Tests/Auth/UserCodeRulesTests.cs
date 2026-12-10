using LIBERO.Api.Accounts;
using LIBERO.Contracts.Common;
using LIBERO.Contracts.Users;
using Xunit;

namespace LIBERO.Api.Tests.Auth;

/// <summary>Unit test không cần DB cho khuôn mã người dùng (BR-26, BR-33, D-15).</summary>
public class UserCodeRulesTests
{
    [Theory]
    [InlineData(UserRole.Reader, 1, "22000001")]
    [InlineData(UserRole.Reader, 520004, "22520004")]
    [InlineData(UserRole.Reader, 999999, "22999999")]
    [InlineData(UserRole.Librarian, 7, "NV0007")]
    [InlineData(UserRole.Librarian, 9999, "NV9999")]
    [InlineData(UserRole.Admin, 1, "AD0001")]
    public void BR_33_Format_PadsNumberToTheRolePattern(UserRole role, long number, string expected)
        => Assert.Equal(expected, UserCodeRules.Format(role, number));

    [Theory]
    [InlineData(UserRole.Reader, "22", 6)]
    [InlineData(UserRole.Librarian, "NV", 4)]
    [InlineData(UserRole.Admin, "AD", 4)]
    public void BR_33_For_ReturnsPrefixAndDigitsPerRole(UserRole role, string prefix, int digits)
        => Assert.Equal((prefix, digits), UserCodeRules.For(role));

    [Fact]
    public void BR_33_For_UndefinedRole_Throws()
        => Assert.Throws<ArgumentOutOfRangeException>(() => UserCodeRules.For((UserRole)99));

    [Theory]
    [InlineData(UserRole.Reader)]
    [InlineData(UserRole.Librarian)]
    [InlineData(UserRole.Admin)]
    public void BR_26_Format_MaxNumber_FitsTheUserCodeColumn(UserRole role)
    {
        var (_, digits) = UserCodeRules.For(role);

        var code = UserCodeRules.Format(role, UserCodeRules.MaxNumber(digits));

        Assert.True(code.Length <= ValidationLimits.UserCodeMaxLength);
    }
}
