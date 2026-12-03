using LIBERO.Models;

namespace LIBERO.Data.Mock;

/// <summary>Một tài khoản demo: tên đăng nhập (email) trỏ tới người dùng trong dữ liệu mẫu. Vai trò và họ tên lấy từ người dùng đó.</summary>
public sealed record DemoAccount(string LoginName, string UserId, UserRole Role);

/// <summary>
/// 3 tài khoản demo cho bản trình diễn (mỗi vai trò một tài khoản). CHỈ LÀ DỮ LIỆU MẪU, không phải tài khoản thật;
/// mật khẩu mặc định <see cref="MockDataSeed.DefaultPassword"/> (đổi được ở màn Hồ sơ, lưu trong bộ nhớ).
/// Email "libarian@gmail.com" viết đúng như yêu cầu (không sửa thành "librarian").
/// </summary>
public static class DemoAccounts
{
    public static readonly IReadOnlyList<DemoAccount> All = new[]
    {
        new DemoAccount("user@gmail.com", "22520001", UserRole.Reader),
        new DemoAccount("libarian@gmail.com", "NV0007", UserRole.Librarian),
        new DemoAccount("admin@gmail.com", "AD0001", UserRole.Admin)
    };

    /// <summary>Tìm người dùng theo tên đăng nhập: ưu tiên email của tài khoản demo, sau đó email hoặc mã người dùng trong dữ liệu mẫu.</summary>
    public static LibraryUser? FindUser(string loginName)
    {
        var key = (loginName ?? string.Empty).Trim();
        if (key.Length == 0)
        {
            return null;
        }

        var demo = All.FirstOrDefault(a => string.Equals(a.LoginName, key, StringComparison.OrdinalIgnoreCase));
        if (demo != null)
        {
            return MockDataSeed.Users.FirstOrDefault(u => string.Equals(u.Id, demo.UserId, StringComparison.OrdinalIgnoreCase));
        }

        return MockDataSeed.Users.FirstOrDefault(u =>
            string.Equals(u.Email, key, StringComparison.OrdinalIgnoreCase)
            || string.Equals(u.Id, key, StringComparison.OrdinalIgnoreCase));
    }

    public static bool IsDemoLogin(string email) =>
        All.Any(a => string.Equals(a.LoginName, email?.Trim(), StringComparison.OrdinalIgnoreCase));
}
