using LIBERO.Config;
using LIBERO.Models;

namespace LIBERO.Services.Navigation;

/// <summary>Một mục trên sidebar.</summary>
public sealed record NavDefinition(AppRoute Route, string Title, string Icon, string? Group);

/// <summary>Thông tin mô tả màn hình (dùng cho trang placeholder ở Giai đoạn 2).</summary>
public sealed record PageInfo(string Title, string Subtitle, int Phase, IReadOnlyList<string> Features);

/// <summary>
/// Danh mục route: menu theo vai trò, tiêu đề trang, mục menu được tô sáng và route liên quan.
/// Nội dung lấy từ prototype HTML.
/// </summary>
public static class RouteCatalog
{
    public static IReadOnlyList<NavDefinition> GetNavigation(UserRole role) => role switch
    {
        UserRole.Reader => new[]
        {
            new NavDefinition(AppRoute.Dashboard, "Trang chủ", "home", null),
            new NavDefinition(AppRoute.Browse, "Tra cứu sách", "book", null),
            new NavDefinition(AppRoute.Reservations, "Sách đã đặt giữ", "clock", null),
            new NavDefinition(AppRoute.MyLoans, "Đang mượn & lịch sử", "history", null),
            new NavDefinition(AppRoute.Wishlist, "Yêu thích", "heart", "Cá nhân"),
            new NavDefinition(AppRoute.Account, "Tài khoản", "user", "Cá nhân")
        },
        UserRole.Librarian => new[]
        {
            new NavDefinition(AppRoute.Dashboard, "Tổng quan", "home", null),
            new NavDefinition(AppRoute.Desk, "Mượn / Trả", "swap", null),
            new NavDefinition(AppRoute.BookManagement, "Quản lý kho sách", "shelf", "Quản lý"),
            new NavDefinition(AppRoute.Reports, "Báo cáo", "chart", "Quản lý")
        },
        _ => new[]
        {
            new NavDefinition(AppRoute.Dashboard, "Tổng quan", "home", null),
            new NavDefinition(AppRoute.Users, "Quản lý người dùng", "users", "Quản trị"),
            new NavDefinition(AppRoute.Reports, "Báo cáo", "chart", "Quản trị"),
            new NavDefinition(AppRoute.SystemConfig, "Cấu hình & Audit log", "sliders", "Quản trị")
        }
    };

    /// <summary>
    /// Phân quyền theo vai trò (BR-32, mục 5 của đặc tả luật). Chỉ là lớp bảo vệ phía giao diện; khi có API, máy chủ vẫn
    /// phải kiểm tra quyền cho mọi yêu cầu.
    /// </summary>
    public static bool IsRouteAllowed(AppRoute route, UserRole role) => route switch
    {
        AppRoute.Dashboard or AppRoute.ControlGallery => true,
        AppRoute.Browse or AppRoute.Reservations or AppRoute.MyLoans or AppRoute.Wishlist or AppRoute.Account => role == UserRole.Reader,
        // Chi tiết sách chỉ có màn thật cho Độc giả; Thủ thư xem/sửa sách qua Quản lý kho + hộp thoại bản sao (xem BUSINESS_DECISIONS D-31).
        AppRoute.BookDetail => role == UserRole.Reader,
        AppRoute.Desk or AppRoute.BookManagement or AppRoute.AddEditBook => role == UserRole.Librarian,
        AppRoute.Reports => role is UserRole.Librarian or UserRole.Admin,
        AppRoute.Users or AppRoute.SystemConfig => role == UserRole.Admin,
        _ => false
    };

    /// <summary>Mục menu cần tô sáng khi đang ở route này (chi tiết sách thuộc Tra cứu / Kho sách).</summary>
    public static AppRoute GetHighlightedNavRoute(AppRoute current, UserRole role) => current switch
    {
        AppRoute.BookDetail => role == UserRole.Reader ? AppRoute.Browse : AppRoute.BookManagement,
        AppRoute.AddEditBook => AppRoute.BookManagement,
        _ => current
    };

    /// <summary>Các route có thể mở từ route này (dùng để kiểm tra ngăn xếp điều hướng + nút quay lại).</summary>
    public static IReadOnlyList<AppRoute> GetRelatedRoutes(AppRoute current, UserRole role)
    {
        var related = new List<AppRoute>();
        switch (current)
        {
            case AppRoute.Dashboard:
                related.AddRange(GetNavigation(role).Select(n => n.Route).Where(r => r != AppRoute.Dashboard));
                if (role == UserRole.Reader)
                {
                    related.Add(AppRoute.BookDetail);
                }
                else if (role == UserRole.Librarian)
                {
                    related.Add(AppRoute.AddEditBook);
                }

                if (AppConfig.IsDemoMode)
                {
                    related.Add(AppRoute.ControlGallery);
                }

                break;
            case AppRoute.Browse:
            case AppRoute.Reservations:
            case AppRoute.MyLoans:
            case AppRoute.Wishlist:
                related.Add(AppRoute.BookDetail);
                break;
            case AppRoute.BookManagement:
                related.Add(AppRoute.AddEditBook);
                related.Add(AppRoute.BookDetail);
                break;
            case AppRoute.BookDetail:
                if (role != UserRole.Reader)
                {
                    related.Add(AppRoute.AddEditBook);
                }

                break;
            case AppRoute.AddEditBook:
                related.Add(AppRoute.BookDetail);
                break;
        }

        return related;
    }

    public static string GetTitle(AppRoute route, UserRole role) => GetPageInfo(route, role).Title;

    /// <summary>
    /// Tên màn hình hiện tại cho thanh tiêu đề cửa sổ (ShellViewModel.WindowTitle). Chưa đăng nhập: theo biểu mẫu xác thực
    /// đang mở (Đăng nhập / Đăng ký / Quên mật khẩu); đã đăng nhập: tiêu đề của route hiện tại theo vai trò.
    /// </summary>
    public static string GetWindowTitle(bool isAuthenticated, bool isForgotMode, int authTabIndex, AppRoute route, UserRole role)
    {
        if (isAuthenticated)
        {
            return GetTitle(route, role);
        }

        if (isForgotMode)
        {
            return "Quên mật khẩu";
        }

        return authTabIndex == 1 ? "Đăng ký" : "Đăng nhập";
    }

    public static PageInfo GetPageInfo(AppRoute route, UserRole role) => route switch
    {
        AppRoute.Dashboard when role == UserRole.Reader => new PageInfo(
            "Trang chủ", "Tìm sách, xem sách sắp đến hạn và sách mới nhập.", 5,
            new[]
            {
                "Khối hero có ô tìm kiếm lớn và các từ khóa phổ biến",
                "3 thẻ số liệu: sách đang mượn, đơn đặt giữ, nợ phạt",
                "Thao tác nhanh, bảng sách sắp đến hạn trả",
                "Carousel sách mới nhập và banner slogan"
            }),
        AppRoute.Dashboard when role == UserRole.Librarian => new PageInfo(
            "Tổng quan", "Hoạt động tại quầy thư viện hôm nay.", 7,
            new[]
            {
                "4 thẻ số liệu: lượt mượn, lượt trả, đơn giữ chờ xác nhận, sách quá hạn",
                "Thao tác nhanh: mượn sách, trả sách, thêm sách, xem báo cáo",
                "Bảng đơn đặt giữ chờ xác nhận và sách sắp hết kho"
            }),
        AppRoute.Dashboard => new PageInfo(
            "Tổng quan", "Số liệu toàn thư viện.", 8,
            new[]
            {
                "4 thẻ số liệu: người dùng, tài khoản bị khóa, phạt đã thu, lượt mượn",
                "Biểu đồ lượt mượn theo tháng",
                "Bảng hoạt động gần đây"
            }),
        AppRoute.Browse => new PageInfo(
            "Tra cứu sách", "Tìm theo tên, tác giả, ISBN hoặc thể loại.", 5,
            new[]
            {
                "Thanh lọc: từ khóa, thể loại, trạng thái tồn kho",
                "Chuyển giữa dạng lưới và dạng bảng",
                "Phân trang 4 / 8 / 24 mỗi trang",
                "Trạng thái rỗng khi không có kết quả"
            }),
        AppRoute.BookDetail => new PageInfo(
            "Chi tiết sách", "Thông tin thư mục, tồn kho và đánh giá.", 5,
            new[]
            {
                "Bìa sách, trạng thái tồn kho, đặt giữ và yêu thích",
                "Thông tin thư mục và vị trí trên kệ",
                "Đánh giá (chỉ khi đã mượn và trả sách)",
                "Lịch sử mượn gần đây (chỉ nhân viên thấy)"
            }),
        AppRoute.Reservations => new PageInfo(
            "Sách đã đặt giữ", "Mỗi đơn được giữ tối đa 72 giờ tại quầy.", 5,
            new[]
            {
                "Bảng đơn đặt giữ: mã, sách, thời gian còn lại, trạng thái",
                "Hủy đặt giữ có hộp thoại xác nhận"
            }),
        AppRoute.MyLoans => new PageInfo(
            "Sách của tôi", "Mượn tối đa 5 cuốn, 14 ngày, gia hạn 1 lần (+7 ngày).", 5,
            new[]
            {
                "3 tab: Đang mượn, Lịch sử, Tiền phạt",
                "Gia hạn sách đang mượn",
                "Đánh giá sách đã trả"
            }),
        AppRoute.Wishlist => new PageInfo(
            "Danh sách yêu thích", "Các đầu sách bạn quan tâm.", 6,
            new[]
            {
                "Lưới thẻ sách đã lưu",
                "Trạng thái rỗng khi chưa có sách yêu thích"
            }),
        AppRoute.Account => new PageInfo(
            "Tài khoản", "Thông tin cá nhân và mật khẩu.", 6,
            new[]
            {
                "Biểu mẫu hồ sơ cá nhân",
                "Biểu mẫu đổi mật khẩu (có nút mắt hiện/ẩn)"
            }),
        AppRoute.Desk => new PageInfo(
            "Mượn / Trả tại quầy", "Quét thẻ độc giả, sau đó quét từng cuốn sách.", 7,
            new[]
            {
                "Tab Mượn: ô quét thẻ và mã vạch, giỏ sách, thẻ độc giả, xác nhận giao dịch",
                "Tab Trả: tình trạng sách và tính phí phạt, đền bù",
                "Tab Đơn đặt giữ: xác nhận hoặc từ chối"
            }),
        AppRoute.BookManagement => new PageInfo(
            "Quản lý kho sách", "Tồn kho và bản sao vật lý.", 7,
            new[]
            {
                "4 thẻ KPI tồn kho và bộ lọc (từ khóa, thể loại, tồn kho)",
                "Bảng sách kèm bìa, tổng bản, khả dụng, trạng thái",
                "Thêm sách mới, Import Excel, Export"
            }),
        AppRoute.AddEditBook => new PageInfo(
            "Thêm / Sửa sách", "Quét ISBN để tự điền thông tin có sẵn.", 7,
            new[]
            {
                "Tra cứu ISBN và tự điền thông tin thư mục",
                "Ảnh bìa, thông tin sách, thể loại mới ngay trong biểu mẫu",
                "Khối bản sao vật lý và kiểm tra trường bắt buộc"
            }),
        AppRoute.Users => new PageInfo(
            "Quản lý người dùng", "Phân quyền và khóa / mở khóa tài khoản.", 8,
            new[]
            {
                "Bộ lọc theo từ khóa, vai trò, trạng thái",
                "Bảng người dùng: đổi vai trò, công tắc khóa/mở khóa, chỉnh sửa",
                "Biểu mẫu thêm và sửa người dùng"
            }),
        AppRoute.Reports => new PageInfo(
            "Báo cáo & thống kê", "Mượn trả, sách quá hạn và doanh thu phạt.", 8,
            new[]
            {
                "Chọn kỳ báo cáo, 3 thẻ KPI",
                "Biểu đồ cột + đường và top sách mượn nhiều",
                "Bảng sách quá hạn, biểu đồ doanh thu phạt, xuất PDF/Excel"
            }),
        AppRoute.SystemConfig => new PageInfo(
            "Cấu hình hệ thống", "Có hiệu lực ngay cho giao dịch tiếp theo.", 8,
            new[]
            {
                "Tab Tham số nghiệp vụ (hạn mượn, phạt, giữ chỗ)",
                "Tab Email SMTP",
                "Tab Nhật ký hoạt động (Audit log)"
            }),
        AppRoute.ControlGallery => new PageInfo(
            "Thử nghiệm control dữ liệu", "Chỉ bản demo: bộ control dữ liệu Giai đoạn 4 với dữ liệu mock.", 4, Array.Empty<string>()),
        _ => new PageInfo(route.ToString(), string.Empty, 0, Array.Empty<string>())
    };
}
