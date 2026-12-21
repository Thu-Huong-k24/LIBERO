using LIBERO.Api.Accounts;
using LIBERO.Api.Data.Entities;
using NUnit.Framework;

namespace LIBERO.NUnitTests;

[TestFixture]
public class PasswordResetRulesTests
{
    private static readonly DateTimeOffset BaseNow = new(2026, 12, 16, 10, 0, 0, TimeSpan.Zero);

    private static PasswordResetOtp CreateOtp(string code = "123456", int attempts = 0, DateTimeOffset? consumedAt = null, int expiresMinutes = 5)
        => new()
        {
            OtpId = 1,
            UserId = 10,
            OtpHash = PasswordResetRules.HashOtp(code),
            Attempts = attempts,
            CreatedAt = BaseNow,
            ExpiresAt = BaseNow.AddMinutes(expiresMinutes),
            ConsumedAt = consumedAt
        };

    [Test(Description = "UTCID01 - Valid OTP within TTL returns Valid without setting ConsumedAt")]
    [Category("Normal")]
    public void UTCID01_ValidOtp_ReturnsValidWithoutConsuming()
    {
        var otp = CreateOtp("482910");
        var outcome = PasswordResetRules.EvaluateAttempt(otp, "482910", BaseNow.AddMinutes(2));
        Assert.Multiple(() =>
        {
            Assert.That(outcome, Is.EqualTo(OtpAttemptOutcome.Valid));
            Assert.That(otp.ConsumedAt, Is.Null);
            Assert.That(otp.Attempts, Is.EqualTo(0));
        });
    }

    [Test(Description = "UTCID02 - First wrong attempt increments Attempts to 1 and returns WrongOtp")]
    [Category("Abnormal")]
    public void UTCID02_FirstWrongOtp_IncrementsAttempts()
    {
        var otp = CreateOtp("482910", attempts: 0);
        var outcome = PasswordResetRules.EvaluateAttempt(otp, "000000", BaseNow.AddMinutes(1));
        Assert.Multiple(() =>
        {
            Assert.That(outcome, Is.EqualTo(OtpAttemptOutcome.WrongOtp));
            Assert.That(otp.Attempts, Is.EqualTo(1));
            Assert.That(otp.ConsumedAt, Is.Null);
        });
    }

    [Test(Description = "UTCID03 - Boundary 4th wrong attempt still keeps OTP active (Attempts = 4)")]
    [Category("Boundary")]
    public void UTCID03_FourthWrongAttempt_KeepsOtpActive()
    {
        var otp = CreateOtp("482910", attempts: 3);
        var outcome = PasswordResetRules.EvaluateAttempt(otp, "000000", BaseNow.AddMinutes(1));
        Assert.Multiple(() =>
        {
            Assert.That(outcome, Is.EqualTo(OtpAttemptOutcome.WrongOtp));
            Assert.That(otp.Attempts, Is.EqualTo(4));
            Assert.That(otp.ConsumedAt, Is.Null);
        });
    }

    [Test(Description = "UTCID04 - Boundary 5th wrong attempt invalidates OTP and sets ConsumedAt")]
    [Category("Boundary")]
    public void UTCID04_FifthWrongAttempt_InvalidatesOtp()
    {
        var otp = CreateOtp("482910", attempts: 4);
        var attemptAt = BaseNow.AddMinutes(1);
        var outcome = PasswordResetRules.EvaluateAttempt(otp, "000000", attemptAt);
        Assert.Multiple(() =>
        {
            Assert.That(outcome, Is.EqualTo(OtpAttemptOutcome.InvalidatedByAttempts));
            Assert.That(otp.Attempts, Is.EqualTo(5));
            Assert.That(otp.ConsumedAt, Is.EqualTo(attemptAt));
        });
    }

    [Test(Description = "UTCID05 - Boundary exact ExpiresAt timestamp returns ExpiredOrConsumed")]
    [Category("Boundary")]
    public void UTCID05_AtExactExpiresAt_ReturnsExpiredOrConsumed()
    {
        var otp = CreateOtp("482910");
        var outcome = PasswordResetRules.EvaluateAttempt(otp, "482910", otp.ExpiresAt);
        Assert.That(outcome, Is.EqualTo(OtpAttemptOutcome.ExpiredOrConsumed));
    }

    [Test(Description = "UTCID06 - Already consumed OTP returns ExpiredOrConsumed even with correct code")]
    [Category("Abnormal")]
    public void UTCID06_AlreadyConsumed_ReturnsExpiredOrConsumed()
    {
        var otp = CreateOtp("482910", consumedAt: BaseNow.AddMinutes(1));
        var outcome = PasswordResetRules.EvaluateAttempt(otp, "482910", BaseNow.AddMinutes(2));
        Assert.That(outcome, Is.EqualTo(OtpAttemptOutcome.ExpiredOrConsumed));
    }

    [Test(Description = "UTCID07 - Null PasswordResetOtp throws ArgumentNullException")]
    [Category("Abnormal")]
    public void UTCID07_NullOtpEntity_ThrowsArgumentNullException()
    {
        Assert.Throws<ArgumentNullException>(() =>
            PasswordResetRules.EvaluateAttempt(null!, "482910", BaseNow));
    }
}
