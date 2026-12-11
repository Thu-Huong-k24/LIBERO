namespace LIBERO.Models;

/// <summary>Người dùng hệ thống (độc giả, thủ thư hoặc quản trị viên).</summary>
public sealed class LibraryUser
{
    /// <summary>
    /// Khóa nội bộ dùng khi gọi dịch vụ. Với API là id số (<c>UserDto.UserId</c>); với mock là chính mã người dùng.
    /// Không hiển thị cho người dùng, hãy dùng <see cref="DisplayCode"/>.
    /// </summary>
    public required string Id { get; init; }

    /// <summary>
    /// Mã người dùng / mã thẻ thư viện do máy chủ cấp (BR-26, BR-33: Độc giả "22" + 6 số, Thủ thư "NV", Admin "AD"),
    /// từ <c>UserDto.UserCode</c>. Mock để trống vì đã dùng mã này làm <see cref="Id"/>.
    /// </summary>
    public string UserCode { get; init; } = string.Empty;

    /// <summary>Số CCCD / thẻ sinh viên khai lúc đăng ký (<c>UserDto.IdentityNumber</c>); rỗng với tài khoản nhân viên.</summary>
    public string IdentityNumber { get; init; } = string.Empty;

    /// <summary>Mã hiển thị trên giao diện (hồ sơ, bảng quản trị, quầy mượn): <see cref="UserCode"/> nếu có, ngược lại <see cref="Id"/>.</summary>
    public string DisplayCode => string.IsNullOrWhiteSpace(UserCode) ? Id : UserCode;

    public required string FullName { get; set; }
    public required string Email { get; set; }
    public UserRole Role { get; set; }
    public bool IsActive { get; set; } = true;

    public string Phone { get; set; } = string.Empty;

    public DateTime CreatedAt { get; init; } = new DateTime(2025, 9, 1);

    /// <summary>Lý do và thời điểm khóa gần nhất (BR-29); rỗng nếu chưa từng khóa hoặc đã mở khóa.</summary>
    public string LockReason { get; set; } = string.Empty;

    public DateTime? LockedAt { get; set; }

    public AccountStatus Status => IsActive ? AccountStatus.Active : AccountStatus.Locked;

    /// <summary>Hai chữ cái đầu cho avatar (chữ cái của hai từ cuối họ tên).</summary>
    public string Initials
    {
        get
        {
            var parts = FullName.Split(' ', StringSplitOptions.RemoveEmptyEntries);
            return string.Concat(parts.TakeLast(2).Select(p => p[0]));
        }
    }

    public string RoleName => Role switch
    {
        UserRole.Reader => "Độc giả",
        UserRole.Librarian => "Thủ thư",
        _ => "Quản trị viên"
    };
}
