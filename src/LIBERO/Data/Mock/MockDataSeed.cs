using LIBERO.Models;

namespace LIBERO.Data.Mock;

/// <summary>
/// Kho dữ liệu mẫu DÙNG CHUNG cho cả ba vai trò (độc giả, thủ thư, quản trị viên). Mọi dịch vụ mock đọc/ghi cùng các danh sách
/// này nên thao tác của vai trò này hiện ngay ở vai trò kia. Tồn kho KHÔNG nhập tay: số bản sao của mỗi đầu sách được tính
/// từ danh sách BookCopy; trạng thái bản sao suy ra từ phiếu mượn và đơn đặt giữ khi dựng dữ liệu (xem MockDataSeed.Builder.cs).
/// Ngày tham chiếu "hôm nay": 18/10/2026. <see cref="Reset"/> dựng lại trạng thái ban đầu (dùng trong kiểm thử).
/// </summary>
public static partial class MockDataSeed
{
    public static readonly DateTime ReferenceDate = new(2026, 10, 18);

    /// <summary>"Bây giờ" của dữ liệu mẫu (đồng hồ giả để dữ liệu nhất quán với thông báo mẫu). Bản thật lấy giờ máy chủ.</summary>
    public static readonly DateTime Now = new(2026, 10, 18, 9, 0, 0);

    private const string DefaultDescription =
        "Giáo trình tham khảo cho sinh viên và giảng viên, trình bày rõ ràng kèm ví dụ minh họa và bài tập cuối chương.";

    public static List<Book> Books { get; } = new();

    public static List<LibraryUser> Users { get; } = new();

    /// <summary>Phiếu mượn (kho trạng thái trong bộ nhớ, mất khi tắt ứng dụng).</summary>
    public static List<Loan> Loans { get; } = new();

    /// <summary>Đơn đặt giữ (giữ 72 giờ).</summary>
    public static List<Reservation> Reservations { get; } = new();

    /// <summary>Sách yêu thích (UserId, BookId).</summary>
    public static HashSet<(string UserId, string BookId)> Favorites { get; } = new();

    /// <summary>Nhật ký kiểm toán (BR-36): chỉ thêm, không sửa/xóa. Là dữ liệu mẫu trong bộ nhớ, KHÔNG phải bản ghi lưu ở máy chủ.</summary>
    public static List<AuditLogEntry> AuditLog { get; } = new();

    /// <summary>Cấu hình hệ thống hiện tại (BR-35).</summary>
    public static SystemSettings Settings { get; private set; } = new();

    /// <summary>
    /// Mật khẩu dữ liệu mẫu theo mã người dùng. Chưa có mục nghĩa là mật khẩu mặc định <see cref="DefaultPassword"/>.
    /// Chỉ phục vụ màn Đổi mật khẩu; đăng nhập demo vẫn không kiểm tra mật khẩu (xem MockAuthService).
    /// </summary>
    public static Dictionary<string, string> Passwords { get; } = new(StringComparer.OrdinalIgnoreCase);

    public const string DefaultPassword = "12345678";

    /// <summary>Người đang thao tác (do DemoSessionContext đặt) để ghi nhật ký.</summary>
    public static string CurrentUserId { get; set; } = "22520001";

    public static string CurrentUserName { get; set; } = "Lê Minh Anh";

    static MockDataSeed()
    {
        Reset();
    }

    /// <summary>Dựng lại toàn bộ dữ liệu mẫu về trạng thái ban đầu.</summary>
    public static void Reset()
    {
        Books.Clear();
        Users.Clear();
        Loans.Clear();
        Reservations.Clear();
        Favorites.Clear();
        Passwords.Clear();
        AuditLog.Clear();
        Settings = new SystemSettings();
        LoanPolicy.ResetDefaults();
        Build();
    }

    private static string NormalizeBarcode(string? code) => (code ?? string.Empty).Trim().ToUpperInvariant();

    /// <summary>Tra bản sao theo mã vạch (không phân biệt hoa thường). ISBN/mã đầu sách không khớp.</summary>
    public static ScannedCopy? FindCopy(string? barcode)
    {
        var wanted = NormalizeBarcode(barcode);
        if (wanted.Length == 0)
        {
            return null;
        }

        foreach (var book in Books)
        {
            var copy = book.Copies.FirstOrDefault(c => c.Barcode == wanted);
            if (copy != null)
            {
                return new ScannedCopy(copy, book);
            }
        }

        return null;
    }

    /// <summary>Ghi một dòng vào nhật ký kiểm toán (chỉ thêm).</summary>
    public static void Audit(AuditCategory category, string action, string target, string detail, bool success = true)
    {
        AuditLog.Add(new AuditLogEntry(
            $"AU-{AuditLog.Count + 1:00000}", Now.AddMinutes(AuditLog.Count), CurrentUserId, CurrentUserName, category, action, target, detail, success));
    }

    private static Book Find(string id) => Books.First(b => b.Id == id);

    private static List<Book> BuildBooks() => new List<Book>
    {
        new() { Id = "B001", Title = "Introduction to Algorithms", Author = "Thomas H. Cormen", Isbn = "978-0-262-04630-5",
                Category = "Khoa học máy tính", Publisher = "MIT Press", Year = 2022, Shelf = "Tầng 3 · A2", CallNumber = "004.15 COR", Rating = 4.7, Price = 520000, Description = DefaultDescription,
                CoverStyle = BookCoverStyle.Algorithms },
        new() { Id = "B002", Title = "Clean Architecture", Author = "Robert C. Martin", Isbn = "978-0-134-49416-6",
                Category = "Công nghệ phần mềm", Publisher = "Prentice Hall", Year = 2017, Shelf = "Tầng 3 · B4", CallNumber = "005.1 MAR", Rating = 4.5, Price = 380000, Description = DefaultDescription,
                CoverStyle = BookCoverStyle.Architecture },
        new() { Id = "B003", Title = "AI: A Modern Approach", Author = "Stuart Russell", Isbn = "978-0-134-61099-3",
                Category = "Trí tuệ nhân tạo", Publisher = "Pearson", Year = 2020, Shelf = "Tầng 3 · C1", CallNumber = "006.3 RUS", Rating = 4.8, Price = 610000, Description = DefaultDescription,
                CoverStyle = BookCoverStyle.ArtificialIntelligence },
        new() { Id = "B004", Title = "Database System Concepts", Author = "A. Silberschatz", Isbn = "978-0-078-02215-9",
                Category = "Cơ sở dữ liệu", Publisher = "McGraw-Hill", Year = 2019, Shelf = "Tầng 2 · D3", CallNumber = "005.74 SIL", Rating = 4.3, Price = 450000, Description = DefaultDescription,
                CoverStyle = BookCoverStyle.Database },
        new() { Id = "B005", Title = "Giáo trình Kinh tế vi mô", Author = "Nguyễn Văn Ngọc", Isbn = "978-6-046-50000-1",
                Category = "Kinh tế", Publisher = "NXB ĐHQG", Year = 2021, Shelf = "Tầng 2 · F1", CallNumber = "338.5 NGO", Rating = 4.1, Price = 120000, Description = DefaultDescription,
                CoverStyle = BookCoverStyle.Economics },
        new() { Id = "B006", Title = "Operating System Concepts", Author = "A. Silberschatz", Isbn = "978-1-119-80036-1",
                Category = "Khoa học máy tính", Publisher = "Wiley", Year = 2021, Shelf = "Tầng 3 · A5", CallNumber = "005.43 SIL", Rating = 4.4, Price = 480000, Description = DefaultDescription,
                CoverStyle = BookCoverStyle.OperatingSystems },
        new() { Id = "B007", Title = "Computer Networking", Author = "James F. Kurose", Isbn = "978-0-136-68155-7",
                Category = "Mạng máy tính", Publisher = "Pearson", Year = 2021, Shelf = "Tầng 3 · E2", CallNumber = "004.6 KUR", Rating = 4.6, Price = 430000, Description = DefaultDescription,
                CoverStyle = BookCoverStyle.Networking },
        new() { Id = "B008", Title = "Đại cương văn hóa Việt Nam", Author = "Trần Ngọc Thêm", Isbn = "978-6-045-00000-2",
                Category = "Nhân văn", Publisher = "NXB Giáo dục", Year = 2018, Shelf = "Tầng 1 · H4", CallNumber = "306.09 THE", Rating = 4.2, Price = 90000, Description = DefaultDescription,
                CoverStyle = BookCoverStyle.Culture },
        new() { Id = "B009", Title = "Design Patterns", Author = "Erich Gamma", Isbn = "978-0-201-63361-0",
                Category = "Công nghệ phần mềm", Publisher = "Addison-Wesley", Year = 1994, Shelf = "Tầng 3 · B5", CallNumber = "005.12 GAM", Rating = 4.6, Price = 420000, Description = DefaultDescription,
                CoverStyle = BookCoverStyle.Generic },
        new() { Id = "B010", Title = "Refactoring", Author = "Martin Fowler", Isbn = "978-0-134-75759-9",
                Category = "Công nghệ phần mềm", Publisher = "Addison-Wesley", Year = 2018, Shelf = "Tầng 3 · B6", CallNumber = "005.1 FOW", Rating = 4.6, Price = 420000, Description = DefaultDescription,
                CoverStyle = BookCoverStyle.Generic }
    };
}
