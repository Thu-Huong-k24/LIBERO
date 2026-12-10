using LIBERO.Contracts.Users;

namespace LIBERO.Api.Security;

/// <summary>
/// Policy phân quyền theo vai trò (BR-32), khớp cột "Quyền" trong CONTRACT_MAPPING. Dùng
/// <c>[Authorize(Policy = Policies.X)]</c>. Kiểm quyền sở hữu dữ liệu vẫn phải làm ở service.
/// </summary>
public static class Policies
{
    public const string ReaderOnly = nameof(ReaderOnly);
    public const string LibrarianOnly = nameof(LibrarianOnly);
    public const string AdminOnly = nameof(AdminOnly);
    public const string ReaderOrLibrarian = nameof(ReaderOrLibrarian);
    public const string LibrarianOrAdmin = nameof(LibrarianOrAdmin);

    /// <summary>Endpoint dành cho "All": mọi vai trò hợp lệ đã đăng nhập.</summary>
    public const string AnyRole = nameof(AnyRole);

    internal static string[] Roles(params UserRole[] roles) => roles.Select(r => r.ToString()).ToArray();
}
