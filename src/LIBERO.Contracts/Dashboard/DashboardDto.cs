using LIBERO.Contracts.Users;

namespace LIBERO.Contracts.Dashboard;

/// <summary>
/// Phản hồi của GET /api/dashboard ("số liệu dashboard theo vai trò", SDD §4). Ba vai trò cần dữ liệu khác nhau
/// nên mỗi vai trò có DTO riêng; đúng một phần được điền, khớp với <see cref="Role"/> trong token.
/// </summary>
public sealed class DashboardDto
{
    public required UserRole Role { get; init; }

    public ReaderDashboardDto? Reader { get; init; }

    public LibrarianDashboardDto? Librarian { get; init; }

    public AdminDashboardDto? Admin { get; init; }
}
