namespace LIBERO.Models;

/// <summary>Người dùng hệ thống (độc giả, thủ thư hoặc quản trị viên).</summary>
public sealed class LibraryUser
{
    public required string Id { get; init; }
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
