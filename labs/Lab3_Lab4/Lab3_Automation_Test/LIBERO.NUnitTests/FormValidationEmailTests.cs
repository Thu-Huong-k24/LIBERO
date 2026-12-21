using LIBERO.Contracts.Common;
using LIBERO.Helpers;
using NUnit.Framework;

namespace LIBERO.NUnitTests;

[TestFixture]
public class FormValidationEmailTests
{
    [Test(Description = "UTCID01 - Standard valid email returns true")]
    [Category("Normal")]
    public void UTCID01_ValidEmail_ReturnsTrue()
    {
        Assert.That(FormValidation.IsValidEmail("user@gmail.com"), Is.True);
    }

    [Test(Description = "UTCID02 - Valid email with surrounding whitespace is trimmed and returns true")]
    [Category("Normal")]
    public void UTCID02_TrimmedValidEmail_ReturnsTrue()
    {
        Assert.That(FormValidation.IsValidEmail("  reader@lib.vn  "), Is.True);
    }

    [Test(Description = "UTCID03 - Null or whitespace email returns false")]
    [Category("Abnormal")]
    public void UTCID03_NullOrEmptyEmail_ReturnsFalse()
    {
        Assert.That(FormValidation.IsValidEmail(null), Is.False);
        Assert.That(FormValidation.IsValidEmail("   "), Is.False);
    }

    [Test(Description = "UTCID04 - Email missing '@' or domain returns false")]
    [Category("Abnormal")]
    public void UTCID04_MissingAtOrDomain_ReturnsFalse()
    {
        Assert.That(FormValidation.IsValidEmail("invalid-email.vn"), Is.False);
    }

    [Test(Description = "UTCID05 - Malformed domain with consecutive dots should be rejected per EmailAddressRules/RFC")]
    [Category("Abnormal")]
    public void UTCID05_ConsecutiveDotsDomain_ShouldReturnFalse()
    {
        // DFID001: FormValidation.EmailPattern (^[^\s@]+@[^\s@]+\.[^\s@]+$) sai khi chap nhan "reader@lib..vn".
        Assert.That(FormValidation.IsValidEmail("reader@lib..vn"), Is.False);
    }

    [Test(Description = "UTCID06 - Boundary email exceeding ValidationLimits.EmailMaxLength (100) should be rejected")]
    [Category("Boundary")]
    public void UTCID06_EmailExceeding100Chars_ShouldReturnFalse()
    {
        // DFID002: FormValidation.IsValidEmail khong kiem tra gioi han EmailMaxLength = 100 nhu AccountRules.ValidateEmail.
        var overLimitEmail = new string('a', ValidationLimits.EmailMaxLength - 6) + "@lib.vn"; // 101 chars
        Assert.That(overLimitEmail.Length, Is.GreaterThan(ValidationLimits.EmailMaxLength));
        Assert.That(FormValidation.IsValidEmail(overLimitEmail), Is.False);
    }
}
