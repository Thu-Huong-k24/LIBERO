using LIBERO.Config;
using LIBERO.Data.Mock;
using LIBERO.Models;

namespace LIBERO.Services.Auth;

/// <summary>
/// Bản mock: KHÔNG phải xác thực bảo mật, dữ liệu nằm trong bộ nhớ. Có độ trễ ngắn để thấy trạng thái "đang xử lý".
/// Đăng nhập tra tài khoản trong dữ liệu mẫu (3 tài khoản demo, xem <see cref="DemoAccounts"/>), kiểm tra mật khẩu và
/// trạng thái khóa; VAI TRÒ do tài khoản quyết định. Email anh.lm@student.uit.edu.vn và 3 email demo coi là đã tồn tại
/// khi đăng ký; mã OTP đúng là 482916. Khi IsDemoMode = false, đăng nhập bị từ chối vì chưa có dịch vụ xác thực thật.
/// </summary>
public sealed class MockAuthService : IAuthService
{
    public const string DemoOtp = "482916";
    public const string ExistingEmail = "anh.lm@student.uit.edu.vn";

    private static readonly TimeSpan Latency = TimeSpan.FromMilliseconds(450);

    public const string InvalidCredentialsMessage = "Tên đăng nhập hoặc mật khẩu không đúng.";

    public async Task<AuthResult> SignInAsync(string userName, string password, CancellationToken cancellationToken = default)
    {
        await Task.Delay(Latency, cancellationToken);
        if (!AppConfig.IsDemoMode)
        {
            return AuthResult.Fail("Dịch vụ xác thực chưa được kết nối (backend chưa sẵn sàng).");
        }

        // Cùng một thông báo cho "không có tài khoản" và "sai mật khẩu" để không lộ tài khoản nào tồn tại.
        var user = DemoAccounts.FindUser(userName);
        if (user == null)
        {
            return AuthResult.Fail(InvalidCredentialsMessage);
        }

        var expected = MockDataSeed.Passwords.TryGetValue(user.Id, out var current) ? current : MockDataSeed.DefaultPassword;
        if (!string.Equals(password, expected, StringComparison.Ordinal))
        {
            return AuthResult.Fail(InvalidCredentialsMessage);
        }

        if (!user.IsActive)
        {
            return AuthResult.Fail("Tài khoản đã bị khóa. Vui lòng liên hệ quản trị viên.");
        }

        return AuthResult.Ok(new AuthenticatedUser(user.Id, user.FullName, user.Email, user.Role));
    }

    public async Task<AuthResult> RegisterAsync(RegistrationRequest request, CancellationToken cancellationToken = default)
    {
        await Task.Delay(Latency, cancellationToken);
        var exists = string.Equals(request.Email.Trim(), ExistingEmail, StringComparison.OrdinalIgnoreCase)
                     || DemoAccounts.IsDemoLogin(request.Email);
        return exists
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

    public async Task<AuthResult> ResetPasswordAsync(string email, string otp, string newPassword, CancellationToken cancellationToken = default)
    {
        await Task.Delay(Latency, cancellationToken);
        return otp.Trim() == DemoOtp
            ? AuthResult.Ok()
            : AuthResult.Fail("Mã OTP không đúng hoặc đã hết hạn.");
    }
}
