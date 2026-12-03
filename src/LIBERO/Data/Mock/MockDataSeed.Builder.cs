using LIBERO.Models;

namespace LIBERO.Data.Mock;

/// <summary>
/// Dựng dữ liệu mẫu nhất quán (xem ghi chú MockDataSeed): bản sao có mã vạch riêng theo số thứ tự liên tục (BR-19);
/// trạng thái bản sao suy ra từ phiếu mượn và đơn đặt giữ đang mở; sách Hỏng/Mất là Unavailable.
/// </summary>
public static partial class MockDataSeed
{
    private static readonly Dictionary<string, int> CopyCounts = new()
    {
        ["B001"] = 12, ["B002"] = 8, ["B003"] = 5, ["B004"] = 9, ["B005"] = 15, ["B006"] = 7, ["B007"] = 6, ["B008"] = 20,
        ["B009"] = 3, ["B010"] = 3, ["B011"] = 4, ["B012"] = 5, ["B013"] = 3, ["B014"] = 6, ["B015"] = 4, ["B016"] = 3, ["B017"] = 5, ["B018"] = 2
    };

    private static readonly string[] ReaderNames =
    {
        "Nguyễn Hoàng Anh", "Trần Gia Bảo", "Lê Thị Cẩm", "Phạm Đức Dũng", "Võ Thanh Hà", "Đặng Minh Khoa", "Bùi Thu Trang", "Hoàng Văn Lâm",
        "Ngô Phương Mai", "Dương Quốc Nam", "Lý Hải Yến", "Phan Thế Phong", "Vũ Ngọc Quyên", "Đinh Công Sơn", "Trịnh Bảo Tâm", "Mai Xuân Thịnh",
        "Cao Diệu Uyên", "Tô Anh Vinh", "Hồ Kim Xuyến", "Lâm Gia Yên", "Châu Nhật Duy", "Tạ Mỹ Linh", "Kiều Tuấn Kiệt", "Quách Bích Ngọc"
    };

    private static void Build()
    {
        Books.AddRange(BuildBooks());
        Books.AddRange(BuildExtraBooks());
        GenerateCopies();
        BuildUsers();
        BuildLoans();
        BuildReservations();
        BuildFavorites();
        BuildAudit();
    }

    private static Book Mk(string id, string title, string author, string isbn, string category, string publisher, int year,
        string shelf, string call, double rating, decimal price, BookCoverStyle style = BookCoverStyle.Generic) => new()
    {
        Id = id, Title = title, Author = author, Isbn = isbn, Category = category, Publisher = publisher, Year = year, Shelf = shelf,
        CallNumber = call, Rating = rating, Price = price, Description = DefaultDescription, CoverStyle = style
    };

    private static List<Book> BuildExtraBooks() => new()
    {
        Mk("B011", "The Pragmatic Programmer", "Andrew Hunt", "978-0-135-95705-9", "Công nghệ phần mềm", "Addison-Wesley", 2019, "Tầng 3 · B7", "005.1 HUN", 4.7, 410000),
        Mk("B012", "Giải tích 1", "Nguyễn Đình Trí", "978-6-040-10000-3", "Toán học", "NXB Giáo dục", 2020, "Tầng 2 · G1", "515 TRI", 4.0, 85000),
        Mk("B013", "Machine Learning", "Tom M. Mitchell", "978-0-070-42807-2", "Trí tuệ nhân tạo", "McGraw-Hill", 1997, "Tầng 3 · C2", "006.31 MIT", 4.4, 390000),
        Mk("B014", "Vật lý đại cương", "Lương Duyên Bình", "978-6-040-20000-4", "Khoa học tự nhiên", "NXB Giáo dục", 2019, "Tầng 2 · G3", "530 BIN", 4.1, 95000),
        Mk("B015", "Lập trình C# nâng cao", "Andrew Troelsen", "978-1-484-27869-9", "Công nghệ phần mềm", "Apress", 2022, "Tầng 3 · B8", "005.133 TRO", 4.3, 460000),
        Mk("B016", "Marketing căn bản", "Philip Kotler", "978-6-045-50000-5", "Kinh tế", "NXB Lao động", 2020, "Tầng 2 · F2", "658.8 KOT", 4.2, 150000),
        Mk("B017", "Lịch sử Việt Nam", "Trần Trọng Kim", "978-6-045-60000-6", "Nhân văn", "NXB Văn học", 2017, "Tầng 1 · H5", "959.7 KIM", 4.5, 110000),
        Mk("B018", "Cryptography and Network Security", "William Stallings", "978-0-134-44428-4", "Mạng máy tính", "Pearson", 2016, "Tầng 3 · E3", "005.82 STA", 4.2, 520000)
    };

    // ---------- Bản sao ----------

    private static int _barcodeSeq;

    /// <summary>BR-19: mã vạch duy nhất, đánh số liên tục.</summary>
    public static string NextBarcode() => $"LB-{++_barcodeSeq:000000}";

    private static void GenerateCopies()
    {
        _barcodeSeq = 0;
        foreach (var book in Books)
        {
            for (var i = 0; i < CopyCounts[book.Id]; i++)
            {
                book.Copies.Add(new BookCopy
                {
                    Barcode = NextBarcode(),
                    BookId = book.Id,
                    Location = book.Shelf,
                    AcquiredDate = new DateTime(2024, 1, 15).AddDays(i * 9)
                });
            }
        }

        Withdraw("B003", ^1, CopyCondition.Lost, "Độc giả báo mất khi trả sách (TX-2391).");
        Withdraw("B004", ^1, CopyCondition.Damaged, "Rách bìa và ướt nhiều trang (TX-2392).");
        Withdraw("B008", ^1, CopyCondition.Damaged, "Gãy gáy, rơi nhiều trang (TX-2393).");
    }

    private static void Withdraw(string bookId, Index index, CopyCondition condition, string note)
    {
        var copy = Find(bookId).Copies[index];
        copy.Status = CopyStatus.Unavailable;
        copy.Condition = condition;
        copy.Note = note;
    }

    /// <summary>Lấy bản sao khả dụng đầu tiên của đầu sách và đặt trạng thái mới.</summary>
    private static string TakeCopy(string bookId, CopyStatus status)
    {
        var copy = Find(bookId).Copies.First(c => c.Status == CopyStatus.Available);
        copy.Status = status;
        return copy.Barcode;
    }

    /// <summary>Bản sao dùng cho phiếu lịch sử (đã trả): luân phiên các bản còn tốt.</summary>
    private static string HistoryCopy(string bookId, int salt)
    {
        var good = Find(bookId).Copies.Where(c => c.Condition == CopyCondition.Good).ToList();
        return good[salt % good.Count].Barcode;
    }

    // ---------- Người dùng ----------

    private static void BuildUsers()
    {
        void Add(string id, string name, UserRole role, string domain, bool active = true, string? reason = null, DateTime? created = null, DateTime? lockedAt = null)
            => Users.Add(new LibraryUser
            {
                Id = id, FullName = name, Email = $"{id.ToLowerInvariant()}@{domain}", Role = role, IsActive = active,
                Phone = $"09{id.Aggregate(7L, (a, c) => (a * 31 + c) % 90000000) + 10000000}", CreatedAt = created ?? new DateTime(2025, 9, 1),
                LockReason = reason ?? string.Empty, LockedAt = active ? null : lockedAt ?? Now.AddDays(-9)
            });

        Users.Add(new LibraryUser { Id = "22520001", FullName = "Lê Minh Anh", Email = "anh.lm@student.uit.edu.vn", Role = UserRole.Reader, Phone = "0901234567" });
        Users.Add(new LibraryUser { Id = "22520117", FullName = "Phạm Quốc Bảo", Email = "bao.pq@student.uit.edu.vn", Role = UserRole.Reader, Phone = "0912345678" });
        Users.Add(new LibraryUser { Id = "GV0042", FullName = "Đỗ Hoàng Nam", Email = "nam.dh@uit.edu.vn", Role = UserRole.Reader, Phone = "0987654321" });
        Users.Add(new LibraryUser { Id = "NV0007", FullName = "Nguyễn Thị Lan", Email = "lan.nt@library.edu.vn", Role = UserRole.Librarian, Phone = "0933456789" });
        Users.Add(new LibraryUser { Id = "AD0001", FullName = "Trần Văn Kiên", Email = "kien.tv@library.edu.vn", Role = UserRole.Admin, Phone = "0944567890" });
        Users.Add(new LibraryUser
        {
            Id = "21520345", FullName = "Trần Thu Hà", Email = "ha.tt@student.uit.edu.vn", Role = UserRole.Reader, IsActive = false, Phone = "0955678901",
            LockReason = "Trả sách trễ nhiều lần, chờ làm việc với thư viện.", LockedAt = new DateTime(2026, 10, 3, 14, 0, 0)
        });

        for (var i = 0; i < ReaderNames.Length; i++)
        {
            var id = $"225202{i + 1:00}";
            var locked = id is "22520209" or "22520221";
            Add(id, ReaderNames[i], UserRole.Reader, "student.uit.edu.vn", !locked,
                locked ? (id == "22520209" ? "Mượn sách hộ người khác, vi phạm nội quy." : "Thẻ thư viện bị báo mất, khóa tạm thời.") : null,
                new DateTime(2025, 9, 1).AddDays(i * 11), locked ? Now.AddDays(id == "22520209" ? -12 : -2) : null);
        }

        Add("GV0017", "Lương Quang Hải", UserRole.Reader, "uit.edu.vn", created: new DateTime(2024, 2, 20));
        Add("GV0023", "Đoàn Thu Hương", UserRole.Reader, "uit.edu.vn", created: new DateTime(2024, 8, 5));
        Add("NV0012", "Phạm Khánh Linh", UserRole.Librarian, "library.edu.vn", created: new DateTime(2025, 3, 10));
        Add("AD0002", "Vương Hữu Tài", UserRole.Admin, "library.edu.vn", created: new DateTime(2024, 1, 8));
    }

    // ---------- Phiếu mượn ----------

    private static Loan OpenLoan(string id, string bookId, string userId, DateTime borrow)
    {
        var user = Users.First(u => u.Id == userId);
        var book = Find(bookId);
        var due = borrow.Date.AddDays(14);
        var overdue = due.Date < Now.Date;
        var loan = new Loan
        {
            Id = id, BookId = bookId, BookTitle = book.Title, BorrowerId = userId, BorrowerName = user.FullName, Book = book,
            CopyBarcode = TakeCopy(bookId, CopyStatus.Borrowed), BorrowDate = borrow, DueDate = due,
            Status = overdue ? LoanStatus.Overdue : LoanStatus.Borrowing,
            Fine = overdue ? LoanPolicy.LateFine(due, Now, 5000) : 0
        };
        Loans.Add(loan);
        return loan;
    }

    private static Loan ClosedLoan(string id, string bookId, string userId, DateTime borrow, DateTime returned, string barcode,
        ReturnCondition condition = ReturnCondition.Good, bool paid = true, string collector = "NV0007")
    {
        var user = Users.First(u => u.Id == userId);
        var book = Find(bookId);
        var due = borrow.Date.AddDays(14);
        var fine = LoanPolicy.LateFine(due, returned, 5000) + (condition == ReturnCondition.Good ? 0 : LoanPolicy.Compensation(book.Price, 20000));
        var loan = new Loan
        {
            Id = id, BookId = bookId, BookTitle = book.Title, BorrowerId = userId, BorrowerName = user.FullName, Book = book,
            CopyBarcode = barcode, BorrowDate = borrow, DueDate = due, ReturnDate = returned, Status = LoanStatus.Returned,
            ReturnCondition = condition, Fine = fine, IsFinePaid = fine > 0 && paid,
            FinePaidAt = fine > 0 && paid ? returned : null, FineCollectedBy = fine > 0 && paid ? collector : null
        };
        Loans.Add(loan);
        return loan;
    }

    private static void BuildLoans()
    {
        var d = (int m, int day) => new DateTime(2026, m, day);

        // --- Phiếu đang mở (28), mã giữ nguyên các phiếu gốc của prototype ---
        OpenLoan("TX-2406", "B007", "22520001", d(9, 28));
        OpenLoan("TX-2401", "B002", "22520001", d(10, 1));
        OpenLoan("TX-2402", "B001", "22520001", d(10, 5));
        OpenLoan("TX-2405", "B006", "GV0042", d(9, 30));

        var open = new (string Book, string User, int Month, int Day)[]
        {
            ("B001", "22520117", 10, 8), ("B001", "22520201", 10, 10), ("B001", "22520202", 10, 2), ("B001", "22520203", 10, 12),
            ("B002", "22520204", 10, 6), ("B002", "22520207", 10, 9), ("B002", "22520208", 10, 11), ("B002", "22520210", 10, 13), ("B002", "GV0017", 10, 14),
            ("B003", "22520211", 10, 4), ("B003", "22520213", 10, 8), ("B003", "22520214", 10, 10), ("B003", "GV0023", 10, 12),
            ("B004", "22520215", 10, 9), ("B004", "22520216", 10, 15),
            ("B005", "22520217", 10, 7), ("B005", "22520218", 10, 11), ("B005", "22520219", 10, 14),
            ("B006", "22520220", 10, 3), ("B006", "22520222", 10, 10), ("B006", "22520223", 10, 13),
            ("B007", "22520224", 10, 12),
            ("B008", "22520117", 10, 9), ("B008", "22520201", 10, 15)
        };
        for (var i = 0; i < open.Length; i++)
        {
            OpenLoan($"TX-{2410 + i}", open[i].Book, open[i].User, d(open[i].Month, open[i].Day));
        }

        // --- Lịch sử đã trả: phiếu gốc ---
        ClosedLoan("TX-2403", "B004", "21520345", d(9, 20), d(10, 2), HistoryCopy("B004", 1));
        ClosedLoan("TX-2404", "B005", "22520117", d(9, 15), d(10, 5), HistoryCopy("B005", 2));
        ClosedLoan("TX-2399", "B005", "22520001", d(9, 8), d(9, 28), HistoryCopy("B005", 3));
        ClosedLoan("TX-2398", "B004", "22520001", d(8, 20), d(9, 2), HistoryCopy("B004", 4));

        // --- Các tình huống trả sách đặc biệt (khớp bản sao Hỏng/Mất và công nợ) ---
        ClosedLoan("TX-2391", "B003", "22520206", d(9, 20), d(10, 6), Find("B003").Copies[^1].Barcode, ReturnCondition.Lost, paid: false);
        ClosedLoan("TX-2392", "B004", "22520210", d(9, 10), d(9, 25), Find("B004").Copies[^1].Barcode, ReturnCondition.Damaged, paid: true, collector: "NV0012");
        ClosedLoan("TX-2393", "B008", "22520212", d(9, 20), d(10, 2), Find("B008").Copies[^1].Barcode, ReturnCondition.Damaged, paid: true);
        ClosedLoan("TX-2394", "B005", "22520205", d(9, 20), d(10, 9), HistoryCopy("B005", 5), ReturnCondition.Good, paid: false);

        // --- Lịch sử 1/2026 - 10/2026 (xác định, không ngẫu nhiên giữa các lần chạy) ---
        var pool = Users.Where(u => u.Role == UserRole.Reader && u.IsActive
                                    && u.Id is not ("22520205" or "22520206" or "22520001")).Select(u => u.Id).ToList();
        var bookWeights = new[] { "B001", "B001", "B001", "B002", "B002", "B003", "B003", "B004", "B005", "B005", "B006", "B007", "B008", "B008", "B009", "B010",
                                  "B011", "B012", "B013", "B014", "B015", "B016", "B017", "B018" };
        var seed = 20260418u;
        uint Next(uint max) { seed = seed * 1664525u + 1013904223u; return (seed >> 8) % max; }
        var start = new DateTime(2026, 1, 2);
        for (var n = 0; n < 260; n++)
        {
            var borrow = start.AddDays(Next(280));
            var late = Next(100) < 12;
            var returned = borrow.AddDays(4 + Next(10) + (late ? 3 + Next(6) : 0));
            if (returned.Date >= Now.Date)
            {
                returned = Now.Date.AddDays(-1);
            }

            var bookId = bookWeights[(int)Next((uint)bookWeights.Length)];
            ClosedLoan($"TX-{1001 + n}", bookId, pool[(int)Next((uint)pool.Count)], borrow, returned, HistoryCopy(bookId, n),
                ReturnCondition.Good, paid: true, collector: n % 2 == 0 ? "NV0007" : "NV0012");
        }
    }

    // ---------- Đặt giữ ----------

    private static Reservation Rs(string id, string userId, string bookId, ReservationStatus status, DateTime requested, bool holdsCopy)
    {
        var user = Users.First(u => u.Id == userId);
        var reservation = new Reservation
        {
            Id = id, UserId = userId, UserName = user.FullName, Book = Find(bookId), Status = status, RequestedAt = requested,
            ExpiresAt = requested.AddHours(72), CopyBarcode = holdsCopy ? TakeCopy(bookId, CopyStatus.Reserved) : string.Empty
        };
        Reservations.Add(reservation);
        return reservation;
    }

    private static void BuildReservations()
    {
        Rs("RS-1042", "22520001", "B004", ReservationStatus.Confirmed, new DateTime(2026, 10, 17, 16, 20, 0), true);
        Rs("RS-1031", "22520001", "B002", ReservationStatus.Pending, new DateTime(2026, 10, 15, 21, 0, 0), true);
        Rs("RS-1020", "22520001", "B006", ReservationStatus.Cancelled, new DateTime(2026, 10, 2, 10, 0, 0), false);
        Rs("RS-1018", "22520001", "B007", ReservationStatus.Expired, new DateTime(2026, 10, 5, 14, 30, 0), false);
        Rs("RS-1044", "22520203", "B009", ReservationStatus.Pending, new DateTime(2026, 10, 18, 8, 10, 0), true);
        Rs("RS-1045", "22520207", "B005", ReservationStatus.Confirmed, new DateTime(2026, 10, 16, 9, 30, 0), true);
        Rs("RS-1046", "22520213", "B006", ReservationStatus.Pending, new DateTime(2026, 10, 18, 7, 40, 0), true);
        Rs("RS-1010", "22520117", "B001", ReservationStatus.Completed, new DateTime(2026, 10, 6, 15, 0, 0), false);
        Rs("RS-1012", "22520202", "B010", ReservationStatus.Rejected, new DateTime(2026, 10, 9, 11, 0, 0), false);
    }

    private static void BuildFavorites()
    {
        foreach (var pair in new[]
                 {
                     ("22520001", "B001"), ("22520001", "B004"), ("22520117", "B002"), ("22520117", "B003"), ("22520117", "B006"),
                     ("22520201", "B011"), ("22520201", "B013"), ("GV0042", "B008")
                 })
        {
            Favorites.Add(pair);
        }
    }

    // ---------- Nhật ký kiểm toán mẫu ----------

    private static void BuildAudit()
    {
        void A(int daysAgo, int hour, string actorId, string actor, AuditCategory cat, string action, string target, string detail, bool ok = true)
            => AuditLog.Add(new AuditLogEntry($"AU-{AuditLog.Count + 1:00000}", Now.Date.AddDays(-daysAgo).AddHours(hour), actorId, actor, cat, action, target, detail, ok));

        A(30, 8, "AD0001", "Trần Văn Kiên", AuditCategory.Config, "Cập nhật cấu hình", "SMTP", "Đổi cổng SMTP 25 → 587, bật SSL.");
        A(28, 9, "AD0001", "Trần Văn Kiên", AuditCategory.Account, "Tạo tài khoản", "NV0012", "Tạo tài khoản thủ thư Phạm Khánh Linh.");
        A(21, 10, "AD0001", "Trần Văn Kiên", AuditCategory.Account, "Đổi vai trò", "GV0017", "Vai trò Độc giả (giữ nguyên), cập nhật email liên hệ.");
        A(14, 14, "NV0007", "Nguyễn Thị Lan", AuditCategory.Inventory, "Nhập sách", "B018", $"Thêm 2 bản sao: {Find("B018").Copies[0].Barcode} đến {Find("B018").Copies[1].Barcode}.");
        A(12, 15, "AD0001", "Trần Văn Kiên", AuditCategory.Account, "Khóa tài khoản", "22520209", "Mượn sách hộ người khác, vi phạm nội quy.");
        A(9, 11, "NV0007", "Nguyễn Thị Lan", AuditCategory.Borrowing, "Ghi nhận trả sách hỏng", "TX-2392", $"Bản {Find("B004").Copies[^1].Barcode} hỏng, đền bù 470.000 ₫ đã thu tiền mặt.");
        A(7, 8, "AD0002", "Vương Hữu Tài", AuditCategory.Security, "Đăng nhập thất bại", "AD0002", "Sai mật khẩu 3 lần liên tiếp.", false);
        A(6, 16, "NV0012", "Phạm Khánh Linh", AuditCategory.Borrowing, "Ghi nhận trả sách hỏng", "TX-2393", $"Bản {Find("B008").Copies[^1].Barcode} hỏng, đền bù 110.000 ₫ đã thu tiền mặt.");
        A(5, 9, "AD0001", "Trần Văn Kiên", AuditCategory.Config, "Cập nhật cấu hình", "Giờ mở cửa", "Thêm giờ mở cửa thứ Bảy 08:00 - 17:00.");
        A(3, 14, "NV0007", "Nguyễn Thị Lan", AuditCategory.Borrowing, "Ghi nhận trả sách mất", "TX-2391", $"Bản {Find("B003").Copies[^1].Barcode} mất, đền bù 630.000 ₫ chưa thu (ghi nợ).");
        A(3, 15, "NV0007", "Nguyễn Thị Lan", AuditCategory.Reservation, "Từ chối đặt giữ", "RS-1012", "Sách hết bản khả dụng ngay lúc xử lý.");
        A(2, 10, "AD0001", "Trần Văn Kiên", AuditCategory.Account, "Khóa tài khoản", "22520221", "Thẻ thư viện bị báo mất, khóa tạm thời.");
        A(1, 17, "NV0007", "Nguyễn Thị Lan", AuditCategory.Inventory, "Xuất dữ liệu kho", "Kho sách", "Xuất CSV 18 đầu sách.");
    }
}
