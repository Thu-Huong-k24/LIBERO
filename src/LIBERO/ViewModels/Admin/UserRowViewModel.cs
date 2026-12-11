using LIBERO.Models;
using LIBERO.ViewModels.Reader;

namespace LIBERO.ViewModels.Admin;

/// <summary>Một dòng người dùng trong bảng quản trị.</summary>
public sealed class UserRowViewModel
{
    public UserRowViewModel(LibraryUser user, bool isCurrentUser)
    {
        User = user;
        IsCurrentUser = isCurrentUser;
    }

    public LibraryUser User { get; }

    public bool IsCurrentUser { get; }

    /// <summary>Khóa nội bộ để gọi dịch vụ (khóa/mở khóa, sửa); không hiển thị.</summary>
    public string Id => User.Id;

    /// <summary>Mã người dùng / mã thẻ thư viện hiển thị ở cột "Mã" (BR-26), không phải id nội bộ của API.</summary>
    public string Code => User.DisplayCode;

    /// <summary>Số CCCD / thẻ sinh viên; "—" khi tài khoản không khai (nhân viên, tài khoản do Admin tạo).</summary>
    public string IdentityNumberText => string.IsNullOrWhiteSpace(User.IdentityNumber) ? "—" : User.IdentityNumber;

    public string FullName => User.FullName;

    public string Email => User.Email;

    public string Initials => User.Initials;

    public string RoleName => User.RoleName;

    public AccountStatus Status => User.Status;

    public bool IsLocked => !User.IsActive;

    public string CreatedText => ReaderText.Date(User.CreatedAt);

    /// <summary>Không cho tự khóa chính mình (BR-30).</summary>
    public bool CanToggleLock => !IsCurrentUser;

    public string LockToolTip => IsCurrentUser
        ? "Không thể tự khóa tài khoản Admin đang đăng nhập"
        : IsLocked ? $"Mở khóa tài khoản. Lý do khóa: {User.LockReason}" : "Khóa tài khoản";

    public string LockActionText => IsLocked ? "Mở khóa" : "Khóa";
}
