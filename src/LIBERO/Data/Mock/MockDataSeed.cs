using LIBERO.Models;

namespace LIBERO.Data.Mock;

/// <summary>
/// Dữ liệu mẫu lấy từ prototype (10 sách, 6 người dùng, 6 phiếu mượn). Độc lập với backend:
/// chỉ các lớp Mock*Service đọc từ đây, nên thay bằng API không ảnh hưởng View/ViewModel.
/// Ngày tham chiếu "hôm nay" của prototype: 18/10/2026.
/// </summary>
public static class MockDataSeed
{
    public static readonly DateTime ReferenceDate = new(2026, 10, 18);

    /// <summary>"Bây giờ" của dữ liệu mẫu (đồng hồ giả để dữ liệu nhất quán với thông báo mẫu). Bản thật lấy giờ máy chủ.</summary>
    public static readonly DateTime Now = new(2026, 10, 18, 9, 0, 0);

    private const string DefaultDescription =
        "Giáo trình tham khảo cho sinh viên và giảng viên, trình bày rõ ràng kèm ví dụ minh họa và bài tập cuối chương.";

    public static List<Book> Books { get; } = new List<Book>
    {
        new() { Id = "B001", Title = "Introduction to Algorithms", Author = "Thomas H. Cormen", Isbn = "978-0-262-04630-5",
                Category = "Khoa học máy tính", Publisher = "MIT Press", Year = 2022, TotalCopies = 12, AvailableCopies = 7,
                Shelf = "Tầng 3 · A2", CallNumber = "004.15 COR", Rating = 4.7, Price = 520000, Description = DefaultDescription,
                CoverStyle = BookCoverStyle.Algorithms },
        new() { Id = "B002", Title = "Clean Architecture", Author = "Robert C. Martin", Isbn = "978-0-134-49416-6",
                Category = "Công nghệ phần mềm", Publisher = "Prentice Hall", Year = 2017, TotalCopies = 8, AvailableCopies = 1,
                Shelf = "Tầng 3 · B4", CallNumber = "005.1 MAR", Rating = 4.5, Price = 380000, Description = DefaultDescription,
                CoverStyle = BookCoverStyle.Architecture },
        new() { Id = "B003", Title = "AI: A Modern Approach", Author = "Stuart Russell", Isbn = "978-0-134-61099-3",
                Category = "Trí tuệ nhân tạo", Publisher = "Pearson", Year = 2020, TotalCopies = 10, AvailableCopies = 0,
                Shelf = "Tầng 3 · C1", CallNumber = "006.3 RUS", Rating = 4.8, Price = 610000, Description = DefaultDescription,
                CoverStyle = BookCoverStyle.ArtificialIntelligence },
        new() { Id = "B004", Title = "Database System Concepts", Author = "A. Silberschatz", Isbn = "978-0-078-02215-9",
                Category = "Cơ sở dữ liệu", Publisher = "McGraw-Hill", Year = 2019, TotalCopies = 9, AvailableCopies = 6,
                Shelf = "Tầng 2 · D3", CallNumber = "005.74 SIL", Rating = 4.3, Price = 450000, Description = DefaultDescription,
                CoverStyle = BookCoverStyle.Database },
        new() { Id = "B005", Title = "Giáo trình Kinh tế vi mô", Author = "Nguyễn Văn Ngọc", Isbn = "978-6-046-50000-1",
                Category = "Kinh tế", Publisher = "NXB ĐHQG", Year = 2021, TotalCopies = 15, AvailableCopies = 11,
                Shelf = "Tầng 2 · F1", CallNumber = "338.5 NGO", Rating = 4.1, Price = 120000, Description = DefaultDescription,
                CoverStyle = BookCoverStyle.Economics },
        new() { Id = "B006", Title = "Operating System Concepts", Author = "A. Silberschatz", Isbn = "978-1-119-80036-1",
                Category = "Khoa học máy tính", Publisher = "Wiley", Year = 2021, TotalCopies = 7, AvailableCopies = 2,
                Shelf = "Tầng 3 · A5", CallNumber = "005.43 SIL", Rating = 4.4, Price = 480000, Description = DefaultDescription,
                CoverStyle = BookCoverStyle.OperatingSystems },
        new() { Id = "B007", Title = "Computer Networking", Author = "James F. Kurose", Isbn = "978-0-136-68155-7",
                Category = "Mạng máy tính", Publisher = "Pearson", Year = 2021, TotalCopies = 6, AvailableCopies = 4,
                Shelf = "Tầng 3 · E2", CallNumber = "004.6 KUR", Rating = 4.6, Price = 430000, Description = DefaultDescription,
                CoverStyle = BookCoverStyle.Networking },
        new() { Id = "B008", Title = "Đại cương văn hóa Việt Nam", Author = "Trần Ngọc Thêm", Isbn = "978-6-045-00000-2",
                Category = "Nhân văn", Publisher = "NXB Giáo dục", Year = 2018, TotalCopies = 20, AvailableCopies = 18,
                Shelf = "Tầng 1 · H4", CallNumber = "306.09 THE", Rating = 4.2, Price = 90000, Description = DefaultDescription,
                CoverStyle = BookCoverStyle.Culture },
        new() { Id = "B009", Title = "Design Patterns", Author = "Erich Gamma", Isbn = "978-0-201-63361-0",
                Category = "Công nghệ phần mềm", Publisher = "Addison-Wesley", Year = 1994, TotalCopies = 3, AvailableCopies = 3,
                Shelf = "Tầng 3 · B5", CallNumber = "005.12 GAM", Rating = 4.6, Price = 420000, Description = DefaultDescription,
                CoverStyle = BookCoverStyle.Generic },
        new() { Id = "B010", Title = "Refactoring", Author = "Martin Fowler", Isbn = "978-0-134-75759-9",
                Category = "Công nghệ phần mềm", Publisher = "Addison-Wesley", Year = 2018, TotalCopies = 3, AvailableCopies = 3,
                Shelf = "Tầng 3 · B6", CallNumber = "005.1 FOW", Rating = 4.6, Price = 420000, Description = DefaultDescription,
                CoverStyle = BookCoverStyle.Generic }
    };

    public static IReadOnlyList<LibraryUser> Users { get; } = new List<LibraryUser>
    {
        new() { Id = "22520001", FullName = "Lê Minh Anh", Email = "anh.lm@student.uit.edu.vn", Role = UserRole.Reader },
        new() { Id = "22520117", FullName = "Phạm Quốc Bảo", Email = "bao.pq@student.uit.edu.vn", Role = UserRole.Reader },
        new() { Id = "GV0042", FullName = "Đỗ Hoàng Nam", Email = "nam.dh@uit.edu.vn", Role = UserRole.Reader },
        new() { Id = "NV0007", FullName = "Nguyễn Thị Lan", Email = "lan.nt@library.edu.vn", Role = UserRole.Librarian },
        new() { Id = "AD0001", FullName = "Trần Văn Kiên", Email = "kien.tv@library.edu.vn", Role = UserRole.Admin },
        new() { Id = "21520345", FullName = "Trần Thu Hà", Email = "ha.tt@student.uit.edu.vn", Role = UserRole.Reader, IsActive = false }
    };

    private static Book Find(string id) => Books.First(b => b.Id == id);

    /// <summary>
    /// Phiếu mượn mẫu khớp thông báo mẫu (phạt 5.000 ₫ mỗi ngày quá hạn). Danh sách này cũng là kho trạng thái trong bộ nhớ:
    /// các dịch vụ mock sửa trực tiếp (gia hạn, ...) và mất khi tắt ứng dụng.
    /// </summary>
    public static List<Loan> Loans { get; } = new List<Loan>
    {
        new() { Id = "TX-2406", BookId = "B007", BookTitle = "Computer Networking", BorrowerId = "22520001", BorrowerName = "Lê Minh Anh", Book = Find("B007"),
                BorrowDate = new DateTime(2026, 9, 28), DueDate = new DateTime(2026, 10, 12), Fine = 30000, Status = LoanStatus.Overdue },
        new() { Id = "TX-2401", BookId = "B002", BookTitle = "Clean Architecture", BorrowerId = "22520001", BorrowerName = "Lê Minh Anh", Book = Find("B002"),
                BorrowDate = new DateTime(2026, 10, 1), DueDate = new DateTime(2026, 10, 15), Fine = 15000, Status = LoanStatus.Overdue },
        new() { Id = "TX-2402", BookId = "B001", BookTitle = "Introduction to Algorithms", BorrowerId = "22520001", BorrowerName = "Lê Minh Anh", Book = Find("B001"),
                BorrowDate = new DateTime(2026, 10, 5), DueDate = new DateTime(2026, 10, 19), Fine = 0, Status = LoanStatus.Borrowing },
        new() { Id = "TX-2403", BookId = "B004", BookTitle = "Database System Concepts", BorrowerId = "21520345", BorrowerName = "Trần Thu Hà", Book = Find("B004"),
                BorrowDate = new DateTime(2026, 9, 20), DueDate = new DateTime(2026, 10, 4), ReturnDate = new DateTime(2026, 10, 2), Fine = 0, Status = LoanStatus.Returned },
        new() { Id = "TX-2404", BookId = "B005", BookTitle = "Giáo trình Kinh tế vi mô", BorrowerId = "22520117", BorrowerName = "Phạm Quốc Bảo", Book = Find("B005"),
                BorrowDate = new DateTime(2026, 9, 15), DueDate = new DateTime(2026, 9, 29), ReturnDate = new DateTime(2026, 10, 5), Fine = 30000, IsFinePaid = true, Status = LoanStatus.Returned },
        new() { Id = "TX-2405", BookId = "B006", BookTitle = "Operating System Concepts", BorrowerId = "GV0042", BorrowerName = "Đỗ Hoàng Nam", Book = Find("B006"),
                BorrowDate = new DateTime(2026, 9, 30), DueDate = new DateTime(2026, 10, 14), Fine = 20000, Status = LoanStatus.Overdue },
        new() { Id = "TX-2399", BookId = "B005", BookTitle = "Giáo trình Kinh tế vi mô", BorrowerId = "22520001", BorrowerName = "Lê Minh Anh", Book = Find("B005"),
                BorrowDate = new DateTime(2026, 9, 8), DueDate = new DateTime(2026, 9, 22), ReturnDate = new DateTime(2026, 9, 28), Fine = 30000, IsFinePaid = true, Status = LoanStatus.Returned },
        new() { Id = "TX-2398", BookId = "B004", BookTitle = "Database System Concepts", BorrowerId = "22520001", BorrowerName = "Lê Minh Anh", Book = Find("B004"),
                BorrowDate = new DateTime(2026, 8, 20), DueDate = new DateTime(2026, 9, 3), ReturnDate = new DateTime(2026, 9, 2), Fine = 0, Status = LoanStatus.Returned }
    };

    /// <summary>Đơn đặt giữ mẫu (giữ 72 giờ). Cũng là kho trạng thái trong bộ nhớ.</summary>
    public static List<Reservation> Reservations { get; } = new()
    {
        new() { Id = "RS-1042", UserId = "22520001", UserName = "Lê Minh Anh", Book = Find("B004"), Status = ReservationStatus.Confirmed,
                RequestedAt = new DateTime(2026, 10, 17, 16, 20, 0), ExpiresAt = new DateTime(2026, 10, 20, 16, 20, 0) },
        new() { Id = "RS-1031", UserId = "22520001", UserName = "Lê Minh Anh", Book = Find("B002"), Status = ReservationStatus.Pending,
                RequestedAt = new DateTime(2026, 10, 15, 21, 0, 0), ExpiresAt = new DateTime(2026, 10, 18, 21, 0, 0) },
        new() { Id = "RS-1020", UserId = "22520001", UserName = "Lê Minh Anh", Book = Find("B006"), Status = ReservationStatus.Cancelled,
                RequestedAt = new DateTime(2026, 10, 2, 10, 0, 0), ExpiresAt = new DateTime(2026, 10, 5, 10, 0, 0) },
        new() { Id = "RS-1018", UserId = "22520001", UserName = "Lê Minh Anh", Book = Find("B007"), Status = ReservationStatus.Expired,
                RequestedAt = new DateTime(2026, 10, 5, 14, 30, 0), ExpiresAt = new DateTime(2026, 10, 8, 14, 30, 0) }
    };

    /// <summary>Sách yêu thích (UserId, BookId). Cũng là kho trạng thái trong bộ nhớ.</summary>
    public static HashSet<(string UserId, string BookId)> Favorites { get; } = new()
    {
        ("22520001", "B001"),
        ("22520001", "B004")
    };
}
