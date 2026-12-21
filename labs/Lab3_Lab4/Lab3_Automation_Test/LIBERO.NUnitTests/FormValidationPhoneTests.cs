using LIBERO.Contracts.Common;
using LIBERO.Helpers;
using NUnit.Framework;

namespace LIBERO.NUnitTests;

[TestFixture]
public class FormValidationPhoneTests
{
    [Test(Description = "UTCID01 - Standard 10-digit Vietnamese phone returns true")]
    [Category("Normal")]
    public void UTCID01_TenDigitPhone_ReturnsTrue()
    {
        Assert.That(FormValidation.IsValidPhone("0912345678"), Is.True);
    }

    [Test(Description = "UTCID02 - Boundary 9-digit phone returns true")]
    [Category("Boundary")]
    public void UTCID02_NineDigitPhone_ReturnsTrue()
    {
        Assert.That(FormValidation.IsValidPhone("091234567"), Is.True);
    }

    [Test(Description = "UTCID03 - Phone containing spaces is normalized and returns true")]
    [Category("Normal")]
    public void UTCID03_PhoneWithSpaces_ReturnsTrue()
    {
        Assert.That(FormValidation.IsValidPhone("0912 345 678"), Is.True);
    }

    [Test(Description = "UTCID04 - 8-digit phone below minimum length returns false")]
    [Category("Boundary")]
    public void UTCID04_EightDigitPhone_ReturnsFalse()
    {
        Assert.That(FormValidation.IsValidPhone("09123456"), Is.False);
    }

    [Test(Description = "UTCID05 - Boundary 13-digit phone (<= PhoneMaxLength=15) should match backend ProfileRules.PhonePattern")]
    [Category("Boundary")]
    public void UTCID05_ThirteenDigitPhone_ShouldReturnTrue()
    {
        // DFID003: ProfileRules.PhonePattern cho phep 9..15 chu so (ValidationLimits.PhoneMaxLength = 15),
        // nhung FormValidation.PhonePattern chi cho 9..12 chu so nen chan nham so 13 chu so hop le.
        var phone13 = "0912345678901";
        Assert.That(phone13.Length, Is.LessThanOrEqualTo(ValidationLimits.PhoneMaxLength));
        Assert.That(FormValidation.IsValidPhone(phone13), Is.True);
    }

    [Test(Description = "UTCID06 - Phone with '+' prefix should match backend ProfileRules.PhonePattern (^\\d{9,15}$)")]
    [Category("Abnormal")]
    public void UTCID06_PlusPrefixedPhone_ShouldReturnFalseToMatchBackend()
    {
        // DFID004: FormValidation.PhonePattern (^\+?\d{9,12}$) cho phep dau '+', nhung API ProfileRules.PhonePattern (^\d{9,15}$) tu choi.
        Assert.That(FormValidation.IsValidPhone("+84912345678"), Is.False);
    }
}
