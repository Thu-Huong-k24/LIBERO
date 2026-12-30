using System.Text;
using System.Text.RegularExpressions;
using LIBERO.Contracts.Users;

namespace LIBERO.Api.Tests.Security;

/// <summary>Một endpoint của <c>LIBERO.Api</c> và các vai trò được gọi nó (cột "Quyền" trong CONTRACT_MAPPING).</summary>
/// <param name="No">Số thứ tự trong bảng §1 của <c>CONTRACT_MAPPING.md</c>.</param>
/// <param name="Method">HTTP method.</param>
/// <param name="Template">Route template đúng như khai báo trong controller (có ràng buộc, ví dụ <c>{id:int}</c>).</param>
/// <param name="Url">URL mẫu khớp template. Id không tồn tại để vai trò đúng không chạm dữ liệu thật.</param>
/// <param name="Roles">Vai trò được phép; rỗng = công khai (<c>[AllowAnonymous]</c>).</param>
/// <param name="ProbeAllowed">
/// <c>false</c> khi không nên gọi thật bằng vai trò đúng trong test phân quyền (ví dụ gửi email ra ngoài);
/// endpoint đó đã có test riêng cho happy path.
/// </param>
public sealed record EndpointCase(int No, string Method, string Template, string Url, UserRole[] Roles, bool ProbeAllowed = true)
{
    public bool IsPublic => Roles.Length == 0;

    public bool HasBody => Method is "POST" or "PUT";

    public HttpRequestMessage Request(string? token)
    {
        var request = new HttpRequestMessage(new HttpMethod(Method), Url);
        if (HasBody)
            request.Content = new StringContent("{}", Encoding.UTF8, "application/json");
        if (token is not null)
            request.Headers.Authorization = new("Bearer", token);
        return request;
    }

    /// <summary>Khóa so sánh: <c>GET /api/books/{id}</c> (bỏ ràng buộc route và query, chữ thường).</summary>
    public string Key => EndpointAuthorizationMatrix.Key(Method, Template);

    public override string ToString() => $"#{No} {Method} /{Template}";
}

/// <summary>
/// Ma trận phân quyền của mọi endpoint đã triển khai (Ngày 10, Role B: rà 401/403 từng endpoint; BR-32, BR-41, BR-42, D-27).
/// Thêm endpoint mới vào controller mà quên thêm vào đây thì <c>Matrix_CoversEveryControllerEndpoint</c> fail.
/// </summary>
public static class EndpointAuthorizationMatrix
{
    private static readonly UserRole[] Public = [];
    private static readonly UserRole[] All = [UserRole.Reader, UserRole.Librarian, UserRole.Admin];
    private static readonly UserRole[] Reader = [UserRole.Reader];
    private static readonly UserRole[] Librarian = [UserRole.Librarian];
    private static readonly UserRole[] Admin = [UserRole.Admin];
    private static readonly UserRole[] ReaderOrLibrarian = [UserRole.Reader, UserRole.Librarian];
    private static readonly UserRole[] LibrarianOrAdmin = [UserRole.Librarian, UserRole.Admin];

    private const string Missing = "999999";

    public static readonly IReadOnlyList<EndpointCase> Endpoints =
    [
        // Xác thực
        new(1, "POST", "api/auth/login", "/api/auth/login", Public),
        new(2, "POST", "api/auth/register", "/api/auth/register", Public),
        new(3, "POST", "api/auth/forgot-password", "/api/auth/forgot-password", Public),
        new(4, "POST", "api/auth/verify-otp", "/api/auth/verify-otp", Public),
        new(5, "POST", "api/auth/reset-password", "/api/auth/reset-password", Public),

        // Hồ sơ cá nhân
        new(6, "GET", "api/me", "/api/me", All),
        new(7, "PUT", "api/me", "/api/me", All),
        new(8, "PUT", "api/me/password", "/api/me/password", All),

        // Quản trị người dùng
        new(9, "GET", "api/admin/users", "/api/admin/users", Admin),
        new(10, "POST", "api/admin/users", "/api/admin/users", Admin),
        new(11, "PUT", "api/admin/users/{id:int}", $"/api/admin/users/{Missing}", Admin),
        new(12, "PUT", "api/admin/users/{id:int}/lock", $"/api/admin/users/{Missing}/lock", Admin),

        // Danh mục sách
        new(13, "GET", "api/books/search", "/api/books/search", ReaderOrLibrarian),
        new(14, "GET", "api/books/{id:int}", $"/api/books/{Missing}", ReaderOrLibrarian),
        new(15, "GET", "api/books/lookup", "/api/books/lookup?isbn=9780000000002", Librarian),
        new(16, "POST", "api/books", "/api/books", Librarian),
        new(17, "PUT", "api/books/{id:int}", $"/api/books/{Missing}", Librarian),
        new(56, "GET", "api/books/{id:int}/copies", $"/api/books/{Missing}/copies", Librarian),
        new(57, "PUT", "api/books/copies/{barcode}", "/api/books/copies/KHONGTONTAI", Librarian),
        new(20, "GET", "api/categories", "/api/categories", ReaderOrLibrarian),
        new(50, "GET", "api/books/inventory/stats", "/api/books/inventory/stats", Librarian),
        new(52, "POST", "api/books/{id:int}/cover", $"/api/books/{Missing}/cover", Librarian),
        new(30, "GET", "api/books/{id:int}/reviews", $"/api/books/{Missing}/reviews", ReaderOrLibrarian),
        new(31, "POST", "api/books/{id:int}/reviews", $"/api/books/{Missing}/reviews", Reader),

        // Đặt giữ
        new(21, "POST", "api/reservations", "/api/reservations", Reader),
        new(22, "GET", "api/reservations/mine", "/api/reservations/mine", Reader),
        new(23, "DELETE", "api/reservations/{id:int}/cancel", $"/api/reservations/{Missing}/cancel", Reader),
        new(24, "GET", "api/reservations", "/api/reservations", Librarian),
        new(25, "PUT", "api/reservations/{id:int}/confirm", $"/api/reservations/{Missing}/confirm", Librarian),
        new(26, "PUT", "api/reservations/{id:int}/reject", $"/api/reservations/{Missing}/reject", Librarian),

        // Yêu thích
        new(27, "POST", "api/wishlist/{bookId:int}", $"/api/wishlist/{Missing}", Reader),
        new(28, "DELETE", "api/wishlist/{bookId:int}", $"/api/wishlist/{Missing}", Reader),
        new(29, "GET", "api/wishlist", "/api/wishlist", Reader),

        // Mượn, trả, gia hạn
        new(32, "GET", "api/readers/{code}/eligibility", "/api/readers/KHONGTONTAI/eligibility", Librarian),
        new(33, "POST", "api/loans", "/api/loans", Librarian),
        new(34, "GET", "api/loans/by-barcode/{barcode}", "/api/loans/by-barcode/KHONGTONTAI", Librarian),
        new(35, "POST", "api/loans/{id:int}/return", $"/api/loans/{Missing}/return", Librarian),
        new(36, "GET", "api/loans/mine", "/api/loans/mine", Reader),
        new(37, "POST", "api/loans/{id:int}/renew", $"/api/loans/{Missing}/renew", Reader),

        // Phạt
        new(38, "GET", "api/fines/mine", "/api/fines/mine", Reader),
        new(54, "GET", "api/fines", "/api/fines", Librarian),
        new(55, "PUT", "api/fines/{id:int}/collect", $"/api/fines/{Missing}/collect", Librarian),

        // Cấu hình hệ thống và Audit Log
        new(42, "GET", "api/admin/config", "/api/admin/config", Admin),
        new(43, "PUT", "api/admin/config", "/api/admin/config", Admin),
        // Gửi email thật qua SMTP đã lưu: happy path và 502 đã có ở AdminConfigWriteEndpointTests.
        new(44, "POST", "api/admin/config/smtp-test", "/api/admin/config/smtp-test", Admin, ProbeAllowed: false),
        new(45, "GET", "api/admin/audit-logs", "/api/admin/audit-logs", Admin),

        // Dashboard và báo cáo
        new(39, "GET", "api/dashboard", "/api/dashboard", All),
        new(40, "GET", "api/reports/summary", "/api/reports/summary", LibrarianOrAdmin),

        // Thông báo trong ứng dụng
        new(46, "GET", "api/notifications", "/api/notifications", All),
        new(47, "PUT", "api/notifications/{id:int}/read", $"/api/notifications/{Missing}/read", All),
        new(48, "PUT", "api/notifications/read-all", "/api/notifications/read-all", All),

        // Thông tin công khai
        new(49, "GET", "api/public/opening-hours", "/api/public/opening-hours", Public)
    ];

    public static IEnumerable<EndpointCase> Protected => Endpoints.Where(e => !e.IsPublic);

    /// <summary>Mọi cặp (endpoint, vai trò không được phép) phải trả 403.</summary>
    public static IEnumerable<object[]> ForbiddenPairs()
        => from e in Protected
           from role in Enum.GetValues<UserRole>()
           where !e.Roles.Contains(role)
           select new object[] { e, role };

    /// <summary>Mọi cặp (endpoint, vai trò được phép).</summary>
    public static IEnumerable<object[]> AllowedPairs()
        => from e in Protected
           from role in e.Roles
           select new object[] { e, role };

    public static IEnumerable<object[]> ProtectedCases() => Protected.Select(e => new object[] { e });

    public static IEnumerable<object[]> PublicCases() => Endpoints.Where(e => e.IsPublic).Select(e => new object[] { e });

    private static readonly Regex RouteConstraint = new(@"\{(\w+)(:[^}]*)?\}", RegexOptions.Compiled);

    /// <summary>Chuẩn hóa để so route trong controller với cột Route của CONTRACT_MAPPING.</summary>
    public static string Key(string method, string route)
    {
        var path = route.Split('?')[0].Trim().Trim('`').TrimStart('/');
        path = RouteConstraint.Replace(path, m => "{" + m.Groups[1].Value + "}");
        return $"{method.Trim().ToUpperInvariant()} /{path.ToLowerInvariant()}";
    }
}
