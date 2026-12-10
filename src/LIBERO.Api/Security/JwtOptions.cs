using System.Text;
using Microsoft.Extensions.Options;

namespace LIBERO.Api.Security;

/// <summary>
/// Cấu hình JWT (D-A3). <see cref="Key"/> là secret: lấy từ user-secrets hoặc biến môi trường
/// <c>Jwt__Key</c>, tuyệt đối không commit.
/// </summary>
public sealed class JwtOptions
{
    public const string SectionName = "Jwt";

    /// <summary>HS256 cần khóa tối thiểu 256 bit.</summary>
    public const int MinKeyBytes = 32;

    public string Key { get; set; } = "";

    public string Issuer { get; set; } = "LIBERO.Api";

    public string Audience { get; set; } = "LIBERO.Client";

    /// <summary>Thời hạn access token, mặc định 480 phút (D-A3). Không có refresh token.</summary>
    public int AccessTokenMinutes { get; set; } = 480;

    /// <summary>Độ lệch đồng hồ cho phép khi kiểm hạn token ("ClockSkew nhỏ", D-A3).</summary>
    public int ClockSkewSeconds { get; set; } = 5;

    public byte[] KeyBytes => Encoding.UTF8.GetBytes(Key);
}

public sealed class JwtOptionsValidator : IValidateOptions<JwtOptions>
{
    public ValidateOptionsResult Validate(string? name, JwtOptions options)
    {
        var failures = new List<string>();

        if (string.IsNullOrWhiteSpace(options.Key))
            failures.Add("Thiếu Jwt:Key. Đặt bằng user-secrets (dotnet user-secrets set \"Jwt:Key\" \"<chuỗi ngẫu nhiên>\") " +
                         "hoặc biến môi trường Jwt__Key; không commit vào repo.");
        else if (options.KeyBytes.Length < JwtOptions.MinKeyBytes)
            failures.Add($"Jwt:Key phải dài ít nhất {JwtOptions.MinKeyBytes} byte (256 bit) cho HS256.");

        if (options.AccessTokenMinutes <= 0)
            failures.Add("Jwt:AccessTokenMinutes phải lớn hơn 0.");
        if (options.ClockSkewSeconds < 0)
            failures.Add("Jwt:ClockSkewSeconds không được âm.");
        if (string.IsNullOrWhiteSpace(options.Issuer) || string.IsNullOrWhiteSpace(options.Audience))
            failures.Add("Jwt:Issuer và Jwt:Audience không được để trống.");

        return failures.Count == 0 ? ValidateOptionsResult.Success : ValidateOptionsResult.Fail(failures);
    }
}
