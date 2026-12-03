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

    public string Id => User.Id;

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
