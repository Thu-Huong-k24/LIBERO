using LIBERO.Api.Accounts;
using LIBERO.Api.Data.Entities;
using Xunit;

namespace LIBERO.Api.Tests.Auth;

/// <summary>
/// BE-104 (11/12): unit test quy tắc OTP khôi phục mật khẩu (BR-31):
/// sinh 6 chữ số, băm trước khi lưu, hạn 5 phút, tối đa 4 lần sai (lần thứ 5 vô hiệu), và kiểm định dạng đầu vào.
/// </summary>
public class PasswordResetRulesTests
{
    [Fact]
    public void BR_31_GenerateOtp_ProducesSixAsciiDigits()
    {
        for (var i = 0; i < 20; i++)
        {
            var otp = PasswordResetRules.GenerateOtp();
            Assert.Matches(@"^\d{6}$", otp);
        }
    }

    [Fact]
    public void BR_31_HashOtp_UsesBcryptAndVerifiesMatchingCodeOnly()
    {
        var otp = "042918";
        var hash = PasswordResetRules.HashOtp(otp);

        Assert.NotEqual(otp, hash);
        Assert.StartsWith("$2", hash);
        Assert.True(PasswordResetRules.VerifyOtpHash(otp, hash));
        Assert.False(PasswordResetRules.VerifyOtpHash("042919", hash));
    }

    [Fact]
    public void BR_31_EvaluateAttempt_WithinTtlAndValidOtp_ReturnsValidWithoutConsuming()
    {
        var created = new DateTimeOffset(2026, 12, 11, 12, 0, 0, TimeSpan.Zero);
        var entity = NewOtpEntity("123456", created);

        var outcome = PasswordResetRules.EvaluateAttempt(entity, "123456", created.AddMinutes(4).AddSeconds(59));

        Assert.Equal(OtpAttemptOutcome.Valid, outcome);
        Assert.Null(entity.ConsumedAt);
        Assert.Equal(0, entity.Attempts);
    }

    [Theory]
    [InlineData(300)] // đúng mốc 5 phút (hết hạn)
    [InlineData(301)]
    public void BR_31_EvaluateAttempt_AtOrAfterExpiry_ReturnsExpiredOrConsumed(int secondsAfterCreated)
    {
        var created = new DateTimeOffset(2026, 12, 11, 12, 0, 0, TimeSpan.Zero);
        var entity = NewOtpEntity("123456", created);

        var outcome = PasswordResetRules.EvaluateAttempt(entity, "123456", created.AddSeconds(secondsAfterCreated));

        Assert.Equal(OtpAttemptOutcome.ExpiredOrConsumed, outcome);
    }

    [Fact]
    public void BR_31_EvaluateAttempt_AlreadyConsumed_ReturnsExpiredOrConsumed()
    {
        var created = new DateTimeOffset(2026, 12, 11, 12, 0, 0, TimeSpan.Zero);
        var entity = NewOtpEntity("123456", created);
        entity.ConsumedAt = created.AddMinutes(1);

        var outcome = PasswordResetRules.EvaluateAttempt(entity, "123456", created.AddMinutes(2));

        Assert.Equal(OtpAttemptOutcome.ExpiredOrConsumed, outcome);
    }

    [Fact]
    public void BR_31_EvaluateAttempt_AllowsFourWrongAttempts_FifthCorrectStillSucceeds()
    {
        var created = new DateTimeOffset(2026, 12, 11, 12, 0, 0, TimeSpan.Zero);
        var entity = NewOtpEntity("123456", created);

        for (var i = 1; i <= 4; i++)
        {
            var wrong = PasswordResetRules.EvaluateAttempt(entity, "999999", created.AddSeconds(i));
            Assert.Equal(OtpAttemptOutcome.WrongOtp, wrong);
            Assert.Equal(i, entity.Attempts);
            Assert.Null(entity.ConsumedAt);
        }

        var valid = PasswordResetRules.EvaluateAttempt(entity, "123456", created.AddSeconds(10));
        Assert.Equal(OtpAttemptOutcome.Valid, valid);
    }

    [Fact]
    public void BR_31_EvaluateAttempt_FifthWrongAttempt_InvalidatesOtp()
    {
        var created = new DateTimeOffset(2026, 12, 11, 12, 0, 0, TimeSpan.Zero);
        var entity = NewOtpEntity("123456", created);

        for (var i = 1; i <= 4; i++)
            Assert.Equal(OtpAttemptOutcome.WrongOtp, PasswordResetRules.EvaluateAttempt(entity, "000000", created.AddSeconds(i)));

        var fifthAt = created.AddSeconds(30);
        var fifth = PasswordResetRules.EvaluateAttempt(entity, "000000", fifthAt);

        Assert.Equal(OtpAttemptOutcome.InvalidatedByAttempts, fifth);
        Assert.Equal(PasswordResetRules.MaxFailedAttempts, entity.Attempts);
        Assert.Equal(fifthAt, entity.ConsumedAt);

        // Sau khi bị vô hiệu hóa, nhập đúng OTP cũng không còn hiệu lực.
        Assert.Equal(OtpAttemptOutcome.ExpiredOrConsumed,
            PasswordResetRules.EvaluateAttempt(entity, "123456", created.AddSeconds(40)));
    }

    [Theory]
    [InlineData(" 012345 ", "012345")]
    [InlineData("999999", "999999")]
    public void BR_31_ValidateOtpFormat_ValidSixDigits_ReturnsTrimmed(string raw, string expected)
    {
        var errors = new Dictionary<string, string[]>();
        var result = PasswordResetRules.ValidateOtpFormat(raw, "Otp", errors);

        Assert.Equal(expected, result);
        Assert.Empty(errors);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("12345")]
    [InlineData("1234567")]
    [InlineData("12ab56")]
    public void BR_31_ValidateOtpFormat_Invalid_AddsFieldError(string? raw)
    {
        var errors = new Dictionary<string, string[]>();
        var result = PasswordResetRules.ValidateOtpFormat(raw, "Otp", errors);

        Assert.Null(result);
        Assert.True(errors.ContainsKey("Otp"));
    }

    private static PasswordResetOtp NewOtpEntity(string plainOtp, DateTimeOffset created) => new()
    {
        UserId = 1,
        OtpHash = PasswordResetRules.HashOtp(plainOtp),
        CreatedAt = created,
        ExpiresAt = created.Add(PasswordResetRules.OtpTtl),
        Attempts = 0
    };
}
