using System.Reflection;
using LIBERO.Data.Mock;
using LIBERO.Models;
using LIBERO.Services.Data;
using static LIBERO.LogicTests.T;

namespace LIBERO.LogicTests;

public static class Phase7Tests
{
    public static void RunAll()
    {
        Users();
        Settings();
        Audit();
        Reports();
    }

    private static void Users()
    {
        Group("P7 · Quản lý người dùng (BR-26..BR-34)");
        MockDataSeed.Reset();
        MockDataSeed.CurrentUserId = "AD0001";
        MockDataSeed.CurrentUserName = "Trần Văn Kiên";
        var users = new MockUserService();

        var list = Await(users.GetUsersAsync(new UserQuery(PageSize: 10))).ValueOrThrow();
        Eq(34, list.TotalCount, "34 tài khoản mẫu");
        Eq(10, list.Items.Count, "phân trang 10 / trang");
        Eq(4, list.PageCount, "34 tài khoản → 4 trang");
        Eq(2, Await(users.GetUsersAsync(new UserQuery(Role: UserRole.Admin))).ValueOrThrow().TotalCount, "lọc vai trò Admin = 2");
        Eq(2, Await(users.GetUsersAsync(new UserQuery(Role: UserRole.Librarian))).ValueOrThrow().TotalCount, "lọc vai trò Librarian = 2");
        Eq(3, Await(users.GetUsersAsync(new UserQuery(Status: AccountStatus.Locked))).ValueOrThrow().TotalCount, "lọc trạng thái Locked = 3");
        Eq(1, Await(users.GetUsersAsync(new UserQuery(Keyword: "kien.tv"))).ValueOrThrow().TotalCount, "tìm theo email");
        Eq(1, Await(users.GetUsersAsync(new UserQuery(Keyword: "22520209"))).ValueOrThrow().TotalCount, "tìm theo mã");
        Eq(0, Await(users.GetUsersAsync(new UserQuery(Keyword: "zzzz-khong-co"))).ValueOrThrow().TotalCount, "không có kết quả → danh sách rỗng");
        Eq(3, Await(users.GetSummaryAsync()).ValueOrThrow().LockedUsers, "thống kê tài khoản khóa = 3");

        // Tạo
        var ok = Await(users.CreateAsync(new UserDraft("Nguyễn Văn Mới", "moi.nv@student.uit.edu.vn", UserRole.Reader, "0901112223", "matkhau123")));
        Check(ok.Success && ok.Value!.Id == "22520225", "tạo độc giả mã 22520225 (tiền tố 22)");
        Eq("NV0013", Await(users.CreateAsync(new UserDraft("Thủ Thư Mới", "tt.moi@library.edu.vn", UserRole.Librarian, "", "matkhau123"))).Value!.Id, "tạo thủ thư NV0013");
        Eq("AD0003", Await(users.CreateAsync(new UserDraft("Quản Trị Mới", "qt.moi@library.edu.vn", UserRole.Admin, "", "matkhau123"))).Value!.Id, "tạo quản trị AD0003");
        Check(!Await(users.CreateAsync(new UserDraft("Trùng Email", "MOI.NV@student.uit.edu.vn", UserRole.Reader, "", "matkhau123"))).Success, "email trùng (không phân biệt hoa thường) bị từ chối (BR-26)");
        Check(!Await(users.CreateAsync(new UserDraft("Sai Email", "khong-hop-le", UserRole.Reader, "", "matkhau123"))).Success, "email sai định dạng bị từ chối");
        Check(!Await(users.CreateAsync(new UserDraft("MK Ngắn", "ngan@x.vn", UserRole.Reader, "", "1234567"))).Success, "mật khẩu < 8 ký tự bị từ chối (BR-27)");
        Check(!Await(users.CreateAsync(new UserDraft("  ", "trong@x.vn", UserRole.Reader, "", "matkhau123"))).Success, "thiếu họ tên bị từ chối");
        Eq(37, MockDataSeed.Users.Count, "chỉ 3 tài khoản hợp lệ được thêm");

        // Sửa
        var upd = Await(users.UpdateAsync("22520225", new UserDraft("Nguyễn Văn Mới (sửa)", "moi.nv@student.uit.edu.vn", UserRole.Reader, "0909999999")));
        Check(upd.Success && upd.Value!.FullName.EndsWith("(sửa)"), "sửa họ tên, giữ nguyên email của chính mình không báo trùng");
        Check(!Await(users.UpdateAsync("22520225", new UserDraft("Mới", "anh.lm@student.uit.edu.vn", UserRole.Reader, ""))).Success, "sửa sang email của người khác bị từ chối");
        Check(!Await(users.UpdateAsync("KHONG-CO", new UserDraft("x", "x@x.vn", UserRole.Reader, ""))).Success, "sửa người không tồn tại báo lỗi");

        // Đổi vai trò (BR-34)
        var before = MockDataSeed.AuditLog.Count;
        var role = Await(users.UpdateAsync("22520225", new UserDraft("Nguyễn Văn Mới", "moi.nv@student.uit.edu.vn", UserRole.Librarian, "")));
        Check(role.Success && role.Value!.Role == UserRole.Librarian, "đổi vai trò Reader → Librarian");
        Check(MockDataSeed.AuditLog.Count == before + 1 && MockDataSeed.AuditLog[^1].Action == "Đổi vai trò", "đổi vai trò được ghi Audit Log");
        Check(!Await(users.UpdateAsync("AD0001", new UserDraft("Trần Văn Kiên", "kien.tv@library.edu.vn", UserRole.Librarian, ""))).Success, "không tự đổi vai trò của chính mình");
        Check(!Await(users.UpdateAsync("22520001", new UserDraft("Lê Minh Anh", "anh.lm@student.uit.edu.vn", UserRole.Librarian, ""))).Success, "độc giả còn sách mượn/đơn giữ không đổi vai trò được");

        // Khóa / mở khóa (BR-29, BR-30)
        Check(!Await(users.LockAsync("22520201", "  ")).Success, "khóa phải có lý do (BR-30)");
        Check(!Await(users.LockAsync("AD0001", "thử")).Success, "không tự khóa tài khoản đang đăng nhập (BR-30)");
        var lk = Await(users.LockAsync("22520201", "Vi phạm nội quy phòng đọc"));
        Check(lk.Success && !lk.Value!.IsActive && lk.Value.LockReason == "Vi phạm nội quy phòng đọc" && lk.Value.LockedAt != null, "khóa thành công ghi lý do + thời điểm");
        Check(!Await(users.LockAsync("22520201", "lần hai")).Success, "không khóa hai lần");
        Check(MockDataSeed.AuditLog[^1].Action == "Khóa tài khoản" && MockDataSeed.AuditLog[^1].ActorId == "AD0001", "khóa được ghi Audit Log với người thực hiện");
        Check(!Await(new MockLoanService().GetBorrowEligibilityAsync("22520201")).ValueOrThrow().IsEligible, "tài khoản khóa không mượn được (BR-29)");
        Check(!Await(new MockReservationService().ReserveAsync("22520201", "B010")).Success, "tài khoản khóa không đặt giữ được (BR-29)");
        var ul = Await(users.UnlockAsync("22520201"));
        Check(ul.Success && ul.Value!.IsActive && ul.Value.LockReason.Length == 0, "mở khóa xóa lý do");
        Check(!Await(users.UnlockAsync("22520201")).Success, "không mở khóa tài khoản đang hoạt động");
        Eq(3, Await(users.GetSummaryAsync()).ValueOrThrow().LockedUsers, "số tài khoản khóa trở về 3 sau khi mở khóa");
        MockDataSeed.CurrentUserId = "22520001";
    }

    private static void Settings()
    {
        Group("P7 · Cấu hình hệ thống (BR-35)");
        MockDataSeed.Reset();
        MockDataSeed.CurrentUserId = "AD0001";
        var svc = new MockSystemSettingsService();
        var s = Await(svc.GetAsync()).ValueOrThrow();
        Eq(5, s.MaxActiveLoans, "mặc định MaxBooks = 5");
        Eq(14, s.LoanDays, "mặc định LoanDays = 14");
        Eq(5000m, s.FinePerDay, "mặc định FineRate = 5.000");
        Eq(72, s.ReservationHoldHours, "mặc định ReserveHours = 72");
        s.MaxActiveLoans = 5;
        Check(!Await(svc.SaveBusinessAsync(s)).Success, "lưu khi không đổi gì báo 'chưa có thay đổi'");
        s.MaxActiveLoans = 0;
        Check(!Await(svc.SaveBusinessAsync(s)).Success, "MaxBooks = 0 bị từ chối");
        s.MaxActiveLoans = 51;
        Check(!Await(svc.SaveBusinessAsync(s)).Success, "MaxBooks = 51 bị từ chối");
        s.MaxActiveLoans = 50;
        Check(Await(svc.SaveBusinessAsync(s)).Success, "MaxBooks = 50 hợp lệ theo SRS/API (ST-08)");
        s.MaxActiveLoans = 5; s.LoanDays = 0;
        Check(!Await(svc.SaveBusinessAsync(s)).Success, "LoanDays = 0 bị từ chối");
        s.LoanDays = 91;
        Check(!Await(svc.SaveBusinessAsync(s)).Success, "LoanDays = 91 bị từ chối");
        s.LoanDays = 90;
        Check(Await(svc.SaveBusinessAsync(s)).Success, "LoanDays = 90 hợp lệ theo SRS/API (ST-08)");
        s.LoanDays = 14; s.FinePerDay = 0;
        Check(!Await(svc.SaveBusinessAsync(s)).Success, "FineRate = 0 bị từ chối (BR-05 / D-19)");
        s.FinePerDay = -1;
        Check(!Await(svc.SaveBusinessAsync(s)).Success, "FineRate âm bị từ chối");
        MockDataSeed.Reset();
        s = Await(svc.GetAsync()).ValueOrThrow();
        s.ReservationHoldHours = 0;
        Check(!Await(svc.SaveBusinessAsync(s)).Success, "ReserveHours = 0 bị từ chối");
        Eq(5, MockDataSeed.Settings.MaxActiveLoans, "cấu hình lỗi không làm đổi hệ thống");

        // Phiếu đang mở mang mức phạt cũ (không hồi tố)
        var loans = new MockLoanService();
        var openOverdue = MockDataSeed.Loans.First(l => l.Id == "TX-2406");
        Eq(5000m, openOverdue.FinePerDay, "phiếu có sẵn giữ mức phạt 5.000 lúc lập");

        s = Await(svc.GetAsync()).ValueOrThrow();
        s.MaxActiveLoans = 3; s.LoanDays = 10; s.FinePerDay = 8000; s.ReservationHoldHours = 48;
        var before = MockDataSeed.AuditLog.Count;
        Check(Await(svc.SaveBusinessAsync(s)).Success, "lưu cấu hình hợp lệ");
        Eq(3, LoanPolicy.MaxActiveLoans, "LoanPolicy cập nhật MaxBooks");
        Eq(10, LoanPolicy.LoanDays, "LoanPolicy cập nhật LoanDays");
        Check(MockDataSeed.AuditLog.Count == before + 1 && MockDataSeed.AuditLog[^1].Detail.Contains("MaxBooks: 5 → 3"), "đổi cấu hình ghi Audit Log kèm giá trị cũ → mới");

        var newLoan = Await(loans.CreateLoansAsync("22520212", new[] { MockDataSeed.Books.First(b => b.Id == "B010").Copies[0].Barcode }));
        Check(newLoan.Success && newLoan.Value![0].DueDate == MockDataSeed.Now.Date.AddDays(10), "phiếu mới dùng LoanDays mới");
        Eq(8000m, newLoan.Value![0].FinePerDay, "phiếu mới chụp mức phạt mới");
        var ret = Await(loans.ReturnBookAsync("TX-2406", ReturnCondition.Good, false));
        Eq(30000m, ret.Value!.Fine, "phiếu cũ vẫn tính phạt theo 5.000/ngày (không hồi tố)");
        var rs = Await(new MockReservationService().ReserveAsync("22520213", "B001"));
        Check(rs.Success && rs.Value!.ExpiresAt == MockDataSeed.Now.AddHours(48), "đơn giữ mới dùng ReserveHours mới");
        MockDataSeed.Reset();
        Eq(5, LoanPolicy.MaxActiveLoans, "Reset khôi phục cấu hình mặc định");

        // SMTP
        var smtp = Await(svc.GetAsync()).ValueOrThrow();
        smtp.SmtpHost = "";
        Check(!Await(svc.SaveSmtpAsync(smtp)).Success, "SMTP thiếu máy chủ bị từ chối");
        smtp.SmtpHost = "smtp.gmail.com"; smtp.SmtpPort = 70000;
        Check(!Await(svc.SaveSmtpAsync(smtp)).Success, "SMTP cổng ngoài khoảng bị từ chối");
        smtp.SmtpPort = 587; smtp.SmtpUser = "khong-co-a-cong";
        Check(!Await(svc.SaveSmtpAsync(smtp)).Success, "SMTP email gửi sai định dạng bị từ chối");
        smtp.SmtpUser = "library@uit.edu.vn"; smtp.SmtpPassword = "bi-mat-123";
        Check(Await(svc.SaveSmtpAsync(smtp)).Success, "lưu SMTP hợp lệ");
        Eq("smtp.gmail.com", MockDataSeed.Settings.SmtpHost, "SMTP được lưu");
        Check(!MockDataSeed.AuditLog.Any(e => e.Detail.Contains("bi-mat-123")), "mật khẩu SMTP không bị ghi vào Audit Log");
        Check(!Await(svc.SendTestEmailAsync(smtp, "khong-hop-le")).Success, "gửi thử cần email nhận hợp lệ");
        Check(Await(svc.SendTestEmailAsync(smtp, "admin@x.vn")).Success, "gửi thử hợp lệ (mô phỏng)");
        var kept = Await(svc.GetAsync()).ValueOrThrow();
        kept.SmtpPassword = "********";
        Await(svc.SaveSmtpAsync(kept));
        Eq("bi-mat-123", MockDataSeed.Settings.SmtpPassword, "để mật khẩu dạng ******** thì giữ mật khẩu cũ");
    }

    private static void Audit()
    {
        Group("P7 · Audit Log (BR-36)");
        MockDataSeed.Reset();
        MockDataSeed.CurrentUserId = "AD0001";
        MockDataSeed.CurrentUserName = "Trần Văn Kiên";
        var svc = new MockAuditLogService();
        var all = Await(svc.GetEntriesAsync(new AuditQuery(PageSize: 100))).ValueOrThrow();
        Eq(13, all.TotalCount, "13 dòng nhật ký mẫu");
        Check(all.Items.Zip(all.Items.Skip(1), (a, b) => a.Time >= b.Time).All(x => x), "sắp xếp mới nhất trước");
        Check(all.Items.All(e => e.ActorId.Length > 0 && e.Action.Length > 0 && e.Target.Length > 0), "mỗi dòng có người dùng, hành động, đối tượng, thời gian (BR-36)");
        Eq(1, Await(svc.GetEntriesAsync(new AuditQuery(SuccessOnly: false))).ValueOrThrow().TotalCount, "lọc sự kiện thất bại = 1");
        Eq(4, Await(svc.GetEntriesAsync(new AuditQuery(Category: AuditCategory.Account))).ValueOrThrow().TotalCount, "lọc nhóm Tài khoản");
        Check(Await(svc.GetEntriesAsync(new AuditQuery(Keyword: "22520209"))).ValueOrThrow().TotalCount >= 1, "tìm theo đối tượng");
        Eq(0, Await(svc.GetEntriesAsync(new AuditQuery(Keyword: "zzz"))).ValueOrThrow().TotalCount, "không có kết quả → rỗng");
        var p2 = Await(svc.GetEntriesAsync(new AuditQuery(Page: 2, PageSize: 10))).ValueOrThrow();
        Eq(3, p2.Items.Count, "trang 2 (10/trang) còn 3 dòng");

        var methods = typeof(IAuditLogService).GetMethods().Select(m => m.Name).ToList();
        Check(methods.SequenceEqual(new[] { "GetEntriesAsync" }), "IAuditLogService chỉ có thao tác đọc (không sửa/xóa) — BR-36");

        var count = MockDataSeed.AuditLog.Count;
        Await(new MockUserService().LockAsync("22520203", "Kiểm thử"));
        Eq(count + 1, MockDataSeed.AuditLog.Count, "thao tác khóa tài khoản tự ghi Audit Log");
        Await(new MockLoanService().ReturnBookAsync("TX-2402", ReturnCondition.Good, false));
        Await(new MockBookService().AddCopiesAsync("B010", 1));
        Eq(count + 3, MockDataSeed.AuditLog.Count, "trả sách và nhập kho cũng ghi Audit Log");
        Check(MockDataSeed.AuditLog.Select(e => e.Id).Distinct().Count() == MockDataSeed.AuditLog.Count, "mã dòng nhật ký duy nhất");
        MockDataSeed.CurrentUserId = "22520001";
    }

    private static void Reports()
    {
        Group("P7 · Báo cáo và Tổng quan quản trị: số liệu tính từ dữ liệu gốc");
        MockDataSeed.Reset();
        var svc = new MockReportService();
        var loans = MockDataSeed.Loans;
        var now = MockDataSeed.Now;
        bool Oct(DateTime? d) => d != null && d.Value.Year == now.Year && d.Value.Month == now.Month;

        var r6 = Await(svc.GetReportAsync(ReportPeriod.Last6Months)).ValueOrThrow();
        Eq(6, r6.Months.Count, "kỳ 6 tháng có 6 cột");
        Eq(3, Await(svc.GetReportAsync(ReportPeriod.Last3Months)).ValueOrThrow().Months.Count, "kỳ 3 tháng có 3 cột");
        Eq(10, Await(svc.GetReportAsync(ReportPeriod.ThisYear)).ValueOrThrow().Months.Count, "kỳ 'năm nay' có 10 cột (T1..T10)");
        Eq(loans.Count(l => Oct(l.BorrowDate)), r6.BorrowedThisMonth, "Lượt mượn tháng này = số phiếu mượn trong tháng 10");
        Eq(r6.Months[^1].Borrowed, r6.BorrowedThisMonth, "cột tháng cuối khớp KPI");
        Eq(loans.Count(l => l.Status == LoanStatus.Overdue), r6.OverdueNow, "Sách quá hạn = số phiếu Overdue");
        Eq(loans.Where(l => l.IsFinePaid && Oct(l.FinePaidAt)).Sum(l => l.Fine), r6.FinesThisMonth, "Doanh thu phạt = tổng phạt đã thu trong tháng");
        Eq(r6.Overdue.Sum(o => o.Fine), loans.Where(l => l.Status == LoanStatus.Overdue).Sum(l => l.Fine), "bảng sách quá hạn khớp tổng phạt tạm tính");
        Check(r6.Overdue.Select(o => o.DaysLate).SequenceEqual(r6.Overdue.Select(o => o.DaysLate).OrderByDescending(x => x)), "sách quá hạn xếp theo số ngày trễ giảm dần");
        Check(r6.TopBooks.Count == 5 && r6.TopBooks.Select(t => t.Loans).SequenceEqual(r6.TopBooks.Select(t => t.Loans).OrderByDescending(x => x)), "top 5 sách mượn nhiều xếp giảm dần");
        var from = r6.Months[0].Month;
        var topCheck = loans.Where(l => l.BorrowDate >= from).GroupBy(l => l.BookId).Max(g => g.Count());
        Eq(topCheck, r6.TopBooks[0].Loans, "số lượt của top 1 khớp đếm trực tiếp");
        Eq(loans.Count(l => l.BorrowDate >= from), r6.Months.Sum(m => m.Borrowed), "tổng cột mượn = số phiếu trong kỳ");
        Check(r6.Months.All(m => m.Borrowed >= 0 && m.Returned >= 0 && m.FinesCollected >= 0), "không có số âm");

        var ov = Await(svc.GetAdminOverviewAsync()).ValueOrThrow();
        Eq(MockDataSeed.Users.Count, ov.TotalUsers, "Tổng người dùng khớp danh sách");
        Eq(MockDataSeed.Users.Count(u => !u.IsActive), ov.LockedUsers, "Tài khoản khóa khớp danh sách");
        Eq(ov.TotalUsers, ov.Readers + ov.Librarians + ov.Admins, "Độc giả + Thủ thư + Admin = tổng");
        Eq(r6.FinesThisMonth, ov.FinesThisMonth, "Phạt thu tháng này khớp báo cáo");
        Eq(r6.BorrowedThisMonth, ov.BorrowedThisMonth, "Lượt mượn tháng này khớp báo cáo");
        Eq(5, ov.Recent.Count, "5 hoạt động gần đây");

        // Cập nhật theo thao tác
        var fines = ov.FinesThisMonth;
        var ret = Await(new MockLoanService().ReturnBookAsync("TX-2401", ReturnCondition.Good, true));
        Eq(fines + ret.Value!.Fine, Await(svc.GetAdminOverviewAsync()).ValueOrThrow().FinesThisMonth, "thu phạt tại quầy làm tăng 'Phạt thu tháng này' đúng số tiền");
        var overdueBefore = r6.OverdueNow;
        Eq(overdueBefore - 1, Await(svc.GetReportAsync(ReportPeriod.Last6Months)).ValueOrThrow().OverdueNow, "trả sách quá hạn làm giảm số sách quá hạn");
        var borrowed = Await(svc.GetReportAsync(ReportPeriod.Last6Months)).ValueOrThrow().BorrowedThisMonth;
        Await(new MockLoanService().CreateLoansAsync("22520212", new[] { MockDataSeed.Books.First(b => b.Id == "B010").Copies[0].Barcode }));
        Eq(borrowed + 1, Await(svc.GetReportAsync(ReportPeriod.Last6Months)).ValueOrThrow().BorrowedThisMonth, "lập phiếu mượn làm tăng lượt mượn tháng này");

        // Xuất CSV
        var path = Path.Combine(Path.GetTempPath(), "libero-report-test.csv");
        var export = Await(new CsvReportExportService().ExportCsvAsync(r6, path));
        Check(export.Success && File.Exists(path), "xuất CSV tạo được file");
        var bytes = File.ReadAllBytes(path);
        Check(bytes.Length > 3 && bytes[0] == 0xEF && bytes[1] == 0xBB && bytes[2] == 0xBF, "CSV có BOM để Excel mở đúng tiếng Việt");
        var text = File.ReadAllText(path);
        Check(text.Contains("Top sách mượn nhiều") && text.Contains("Mã phiếu"), "CSV có đủ các phần");
        Check(!Await(new CsvReportExportService().ExportCsvAsync(r6, Path.Combine(Path.GetTempPath(), "khong-ton-tai-thu-muc", "x.csv"))).Success, "xuất vào thư mục không tồn tại báo lỗi, không ném ngoại lệ");
        File.Delete(path);
    }
}
