using LIBERO.Api.Persistence;
using LIBERO.Api.Tests.Infrastructure;
using Microsoft.Extensions.Configuration;
using Xunit;

namespace LIBERO.Api.Tests.Persistence;

/// <summary>BE-009, NFR-05: App Password SMTP mã hóa AES-256-GCM trước khi lưu vào <c>system_configs</c>.</summary>
public class SecretProtectorTests
{
    private const string Purpose = SystemConfigKeys.SmtpPasswordEncrypted;
    private const string Plain = "abcd efgh ijkl mnop";

    private static AesGcmSecretProtector With(string? key)
        => new(new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?> { [AesGcmSecretProtector.ConfigKey] = key }).Build());

    private static readonly AesGcmSecretProtector Protector = With(ApiFactory.TestEncryptionKey);

    [Fact]
    public void NFR_05_Protect_ThenUnprotect_RoundTrips()
        => Assert.Equal(Plain, Protector.Unprotect(Protector.Protect(Plain, Purpose), Purpose));

    [Fact]
    public void NFR_05_Protect_DoesNotContainPlaintext_AndIsRandomizedEachTime()
    {
        var a = Protector.Protect(Plain, Purpose);
        var b = Protector.Protect(Plain, Purpose);

        Assert.StartsWith("v1:", a);
        Assert.DoesNotContain(Plain, a);
        Assert.DoesNotContain("abcd", a);
        Assert.NotEqual(a, b);
    }

    [Fact]
    public void NFR_05_Unprotect_WithOtherPurpose_Fails()
        => Assert.Throws<SecretUnprotectException>(() => Protector.Unprotect(Protector.Protect(Plain, Purpose), "OtherPurpose"));

    [Fact]
    public void NFR_05_Unprotect_WithOtherKey_Fails()
    {
        var other = With(Convert.ToBase64String(new byte[32]));

        Assert.Throws<SecretUnprotectException>(() => other.Unprotect(Protector.Protect(Plain, Purpose), Purpose));
    }

    [Fact]
    public void NFR_05_Unprotect_Tampered_Fails()
    {
        var data = Convert.FromBase64String(Protector.Protect(Plain, Purpose)[3..]);
        data[^1] ^= 0x01;

        Assert.Throws<SecretUnprotectException>(() => Protector.Unprotect("v1:" + Convert.ToBase64String(data), Purpose));
    }

    [Theory]
    [InlineData("")]
    [InlineData("khong-phai-ban-ma")]
    [InlineData("v1:%%%")]
    [InlineData("v1:AAAA")]
    public void NFR_05_Unprotect_Malformed_Fails(string value)
        => Assert.Throws<SecretUnprotectException>(() => Protector.Unprotect(value, Purpose));

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("khong-phai-base64!")]
    [InlineData("AAAAAAAAAAAAAAAAAAAAAA==")] // 16 byte, không phải 32
    public void NFR_05_MissingOrInvalidKey_ThrowsClearConfigurationError(string? key)
    {
        var protector = With(key);

        var ex = Assert.Throws<InvalidOperationException>(() => protector.Protect(Plain, Purpose));
        Assert.Equal(AesGcmSecretProtector.MissingKeyMessage, ex.Message);
    }
}
