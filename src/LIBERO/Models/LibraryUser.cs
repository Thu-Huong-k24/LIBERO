namespace LIBERO.Models;

/// <summary>Người dùng hệ thống (độc giả, thủ thư hoặc quản trị viên).</summary>
public sealed class LibraryUser
{
    public required string Id { get; init; }
    public required string FullName { get; init; }
    public required string Email { get; init; }
    public UserRole Role { get; init; }
    public bool IsActive { get; init; } = true;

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
