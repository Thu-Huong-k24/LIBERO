namespace LIBERO.Models;

/// <summary>Các đích điều hướng (màn hình) của ứng dụng, khớp các màn hình trong prototype.</summary>
public enum AppRoute
{
    Dashboard,
    Browse,
    BookDetail,
    Reservations,
    MyLoans,
    Wishlist,
    Account,
    Desk,
    BookManagement,
    AddEditBook,
    Users,
    Reports,
    SystemConfig,

    /// <summary>Trang thử nghiệm bộ control dữ liệu (Giai đoạn 4), chỉ ở bản demo.</summary>
    ControlGallery
}
