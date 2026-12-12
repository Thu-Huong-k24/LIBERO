using System.Globalization;
using System.Security.Cryptography;
using System.Text.RegularExpressions;
using LIBERO.Api.Data.Entities;
using LIBERO.Api.Middleware;
using LIBERO.Api.Notifications;
using LIBERO.Api.Persistence;
using LIBERO.Contracts.Auth;
using LIBERO.Contracts.Common;

namespace LIBERO.Api.Accounts;

/// <summary>Kết quả kiểm tra một lần nhập OTP theo BR-31.</summary>
public enum OtpAttemptOutcome
{
    Valid,
    WrongOtp,
    InvalidatedByAttempts,
    ExpiredOrConsumed
}

/// <summary>
/// Quy tắc và tiện ích OTP khôi phục mật khẩu (BE-104, UC-03, BR-31):
/// sinh 6 chữ số ngẫu nhiên mật mã học, băm trước khi lưu, hiệu lực 5 phút,
/// cho phép sai tối đa 4 lần (từ lần sai thứ 5 vô hiệu hóa OTP), và chỉ dùng một lần.
/// </summary>
public static partial class PasswordResetRules
{
    public const int OtpLength = ValidationLimits.OtpLength;

    /// <summary>BR-31: thời hạn hiệu lực của mỗi mã OTP (5 phút).</summary>
    public static readonly TimeSpan OtpTtl = TimeSpan.FromMinutes(5);

    /// <summary>BR-31 / D-09: sai tối đa 4 lần; từ lần sai thứ 5 OTP bị vô hiệu (<c>attempts &lt; 5</c>).</summary>
    public const int MaxFailedAttempts = 5;

    public const string EmailNotFoundMessage = "Email không tồn tại trong hệ thống.";
    public const string InvalidOtpMessage = "Mã OTP không đúng hoặc đã hết hạn.";
    public const string OtpEmailSubject = "Mã OTP khôi phục mật khẩu LIBERO";

    internal static ApiException InvalidOtp()
        => new(StatusCodes.Status400BadRequest, InvalidOtpMessage, ApiErrorCodes.InvalidOtp,
            new Dictionary<string, string[]> { [nameof(VerifyOtpRequest.Otp)] = [InvalidOtpMessage] });

    [GeneratedRegex(ValidationLimits.OtpPattern)]
    private static partial Regex OtpRegex();

    /// <summary>Sinh mã OTP 6 chữ số bằng CSPRNG.</summary>
    public static string GenerateOtp()
        => RandomNumberGenerator.GetInt32(0, 1_000_000).ToString("D6", CultureInfo.InvariantCulture);

    /// <summary>Băm mã OTP trước khi lưu vào bảng <c>password_reset_otps</c> (không lưu plaintext).</summary>
    public static string HashOtp(string otp) => PasswordHashing.Hash(otp);

    public static bool VerifyOtpHash(string otp, string hash) => PasswordHashing.TryVerify(otp, hash);

    /// <summary>Kiểm định dạng OTP 6 chữ số (<c>^\d{6}$</c>). Trả null và ghi vào <paramref name="errors"/> nếu sai.</summary>
    public static string? ValidateOtpFormat(string? raw, string field, Dictionary<string, string[]> errors)
    {
        var otp = raw?.Trim() ?? string.Empty;
        if (otp.Length == 0)
        {
            errors[field] = ["Nhập mã OTP."];
            return null;
        }

        if (!OtpRegex().IsMatch(otp))
        {
            errors[field] = [$"Mã OTP gồm {OtpLength} chữ số."];
            return null;
        }

        return otp;
    }

    /// <summary>
    /// Đánh giá một lần thử OTP trên bản ghi <paramref name="otp"/> ở thời điểm <paramref name="now"/>:
    /// cập nhật <see cref="PasswordResetOtp.Attempts"/> khi sai và đặt <see cref="PasswordResetOtp.ConsumedAt"/>
    /// khi chạm ngưỡng lần sai thứ 5 (BR-31). Không tự đánh dấu đã dùng khi hợp lệ để caller quyết định (bước #4 không tiêu thụ, bước #5 mới tiêu thụ).
    /// </summary>
    public static OtpAttemptOutcome EvaluateAttempt(PasswordResetOtp otp, string candidateOtp, DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(otp);

        if (otp.ConsumedAt is not null || now >= otp.ExpiresAt || otp.Attempts >= MaxFailedAttempts)
            return OtpAttemptOutcome.ExpiredOrConsumed;

        if (VerifyOtpHash(candidateOtp, otp.OtpHash))
            return OtpAttemptOutcome.Valid;

        otp.Attempts++;
        if (otp.Attempts >= MaxFailedAttempts)
        {
            otp.ConsumedAt = now;
            return OtpAttemptOutcome.InvalidatedByAttempts;
        }

        return OtpAttemptOutcome.WrongOtp;
    }

    internal static EmailMessage BuildOtpEmail(User user, string otp) => new(
        user.Email,
        OtpEmailSubject,
        $"Xin chào {user.FullName},\n\n" +
        $"Mã OTP khôi phục mật khẩu LIBERO của bạn là: {otp}\n\n" +
        $"Mã có hiệu lực trong {(int)OtpTtl.TotalMinutes} phút và chỉ sử dụng được một lần. " +
        "Không chia sẻ mã này cho bất kỳ ai.",
        UserId: IdConversion.ToContract(user.UserId));
}
