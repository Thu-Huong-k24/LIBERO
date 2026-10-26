using LIBERO.Config;
using LIBERO.Models;

namespace LIBERO.Services.Auth;

/// <summary>
/// Bản mock: KHÔNG phải xác thực bảo mật và không lưu dữ liệu. Có độ trễ ngắn để thấy trạng thái "đang xử lý".
/// Quy tắc mẫu: email anh.lm@student.uit.edu.vn đã tồn tại; mã OTP đúng là 482916.
/// Khi IsDemoMode = false, đăng nhập bị từ chối vì chưa có dịch vụ xác thực thật.
/// </summary>
public sealed class MockAuthService : IAuthService
{
    public const string DemoOtp = "482916";
    public const string ExistingEmail = "anh.lm@student.uit.edu.vn";

    private static readonly TimeSpan Latency = TimeSpan.FromMilliseconds(450);

    public async Task<AuthResult> SignInAsync(string userName, string password, UserRole demoRole, CancellationToken cancellationToken = default)
    {
        await Task.Delay(Latency, cancellationToken);
        return AppConfig.IsDemoMode
            ? AuthResult.Ok()
            : AuthResult.Fail("Dịch vụ xác thực chưa được kết nối (backend chưa sẵn sàng).");
    }

    public async Task<AuthResult> RegisterAsync(RegistrationRequest request, CancellationToken cancellationToken = default)
    {
        await Task.Delay(Latency, cancellationToken);
        return string.Equals(request.Email.Trim(), ExistingEmail, StringComparison.OrdinalIgnoreCase)
            ? AuthResult.Fail("Email này đã được đăng ký.")
            : AuthResult.Ok();
    }

    public async Task<AuthResult> RequestPasswordResetAsync(string email, CancellationToken cancellationToken = default)
    {
        await Task.Delay(Latency, cancellationToken);
        return AuthResult.Ok();
    }

    public async Task<AuthResult> VerifyOtpAsync(string email, string otp, CancellationToken cancellationToken = default)
    {
        await Task.Delay(Latency, cancellationToken);
        return otp.Trim() == DemoOtp
            ? AuthResult.Ok()
            : AuthResult.Fail("Mã OTP không đúng hoặc đã hết hạn.");
    }

    public async Task<AuthResult> ResetPasswordAsync(string email, string newPassword, CancellationToken cancellationToken = default)
    {
        await Task.Delay(Latency, cancellationToken);
        return AuthResult.Ok();
    }
}
