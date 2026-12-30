using LIBERO.Data.Mock;
using LIBERO.Models;
using LIBERO.Services.Data;
using LIBERO.Services.Dialogs;
using LIBERO.Services.Navigation;
using LIBERO.Services.Session;
using LIBERO.Services.Toasts;
using LIBERO.ViewModels.Admin;
using LIBERO.ViewModels.Base;
using LIBERO.ViewModels.Dialogs;
using LIBERO.ViewModels.Librarian;
using LIBERO.ViewModels.Reader;
using LIBERO.ViewModels.Reports;
using LIBERO.ViewModels.Shell;
using static LIBERO.LogicTests.T;

namespace LIBERO.LogicTests;

/// <summary>Kiểm thử ViewModel Admin/Báo cáo bằng dịch vụ mock thật và các đối tượng giả cho hộp thoại, toast, phiên.</summary>
public static class Phase7VmTests
{
    internal sealed class FakeToasts : IToastService
    {
        public List<(string Message, ToastKind Kind)> Shown { get; } = new();
        public ToastViewModel? CurrentToast => null;
        public void Show(string message, ToastKind kind = ToastKind.Success, string? title = null) => Shown.Add((message, kind));
        public void Dismiss() { }
    }

    internal sealed class FakeDialogs : IDialogService
    {
        public bool ConfirmResult { get; set; } = true;
        public List<string> Confirms { get; } = new();
        public Action<DialogViewModelBase>? OnShow { get; set; }
        public int Shown { get; private set; }
        public DialogViewModelBase? ActiveDialog => null;

        public Task<bool> ShowAsync(DialogViewModelBase dialog)
        {
            Shown++;
            var tcs = new TaskCompletionSource<bool>();
            dialog.CloseRequested += tcs.SetResult;
            OnShow?.Invoke(dialog);
            return tcs.Task;
        }

        public Task<bool> ConfirmAsync(string title, string message, string confirmText = "Xác nhận", string cancelText = "Hủy", bool isDanger = false)
        {
            Confirms.Add(title);
            return Task.FromResult(ConfirmResult);
        }

        public Task ShowMessageAsync(string title, string message, string closeText = "Đóng") => Task.CompletedTask;
        public void CancelActive() { }
    }

    internal sealed class FakeSession : ISessionContext
    {
        public UserRole CurrentRole => UserRole.Admin;
        public string UserId => "AD0001";
        public string DisplayName => "Trần Văn Kiên";
        public string Initials => "KT";
        public string RoleDisplayName => "Quản trị viên";
        public event EventHandler? SessionChanged { add { } remove { } }
        public bool IsSignedIn => true;
        public void SignIn(LIBERO.Services.Auth.AuthenticatedUser user) { }
        public void SignOut() { }
    }

    internal static void WaitIdle(Func<bool> isLoading)
    {
        var sw = System.Diagnostics.Stopwatch.StartNew();
        while (sw.ElapsedMilliseconds < 5000)
        {
            Thread.Sleep(20);
            if (!isLoading()) { Thread.Sleep(30); return; }
        }
    }

    /// <summary>Chờ tới khi điều kiện đúng (tối đa 4 giây); lệnh bất đồng bộ của VM chạy trên mock có độ trễ giả lập.</summary>
    internal static bool WaitFor(Func<bool> condition)
    {
        var sw = System.Diagnostics.Stopwatch.StartNew();
        while (sw.ElapsedMilliseconds < 4000)
        {
            if (condition()) { Thread.Sleep(30); return true; }
            Thread.Sleep(15);
        }
        return condition();
    }

    public static void RunAll()
    {
        Routes();
        Dialogs();
        UserManagement();
        SystemConfig();
        ReportsAndDashboard();
        TopBarSearchFilters_ST06();
    }

    private static void Routes()
    {
        Group("P7 · Phân quyền route theo vai trò (BR-32)");
        var adminOnly = new[] { AppRoute.Users, AppRoute.SystemConfig };
        var librarianOnly = new[] { AppRoute.Desk, AppRoute.BookManagement, AppRoute.AddEditBook };
        var readerOnly = new[] { AppRoute.Browse, AppRoute.Reservations, AppRoute.MyLoans, AppRoute.Wishlist, AppRoute.Account };
        Check(adminOnly.All(r => RouteCatalog.IsRouteAllowed(r, UserRole.Admin) && !RouteCatalog.IsRouteAllowed(r, UserRole.Librarian) && !RouteCatalog.IsRouteAllowed(r, UserRole.Reader)), "Người dùng và Cấu hình chỉ Admin vào được");
        Check(librarianOnly.All(r => RouteCatalog.IsRouteAllowed(r, UserRole.Librarian) && !RouteCatalog.IsRouteAllowed(r, UserRole.Admin) && !RouteCatalog.IsRouteAllowed(r, UserRole.Reader)), "Quầy mượn trả và Kho sách chỉ Thủ thư vào được");
        Check(readerOnly.All(r => RouteCatalog.IsRouteAllowed(r, UserRole.Reader) && !RouteCatalog.IsRouteAllowed(r, UserRole.Librarian) && !RouteCatalog.IsRouteAllowed(r, UserRole.Admin)), "Tra cứu, đặt giữ, lịch sử, yêu thích, tài khoản chỉ Độc giả");
        Check(RouteCatalog.IsRouteAllowed(AppRoute.Reports, UserRole.Admin) && RouteCatalog.IsRouteAllowed(AppRoute.Reports, UserRole.Librarian) && !RouteCatalog.IsRouteAllowed(AppRoute.Reports, UserRole.Reader), "Báo cáo: Admin và Thủ thư, không phải Độc giả");
        Check(Enum.GetValues<UserRole>().All(r => RouteCatalog.IsRouteAllowed(AppRoute.Dashboard, r)), "Tổng quan: mọi vai trò");
        Check(RouteCatalog.IsRouteAllowed(AppRoute.BookDetail, UserRole.Reader) && !RouteCatalog.IsRouteAllowed(AppRoute.BookDetail, UserRole.Admin) && !RouteCatalog.IsRouteAllowed(AppRoute.BookDetail, UserRole.Librarian), "Chi tiết sách chỉ mở cho Độc giả (Thủ thư dùng Quản lý kho + bản sao)");
    }

    private static void Dialogs()
    {
        Group("P7 · Hộp thoại khóa tài khoản và thêm/sửa người dùng");
        MockDataSeed.Reset();
        var lockDlg = new LockReasonDialogViewModel("Nguyễn Văn A");
        bool? result = null;
        lockDlg.CloseRequested += r => result = r;
        lockDlg.ConfirmCommand.Execute(null);
        Check(result == null && lockDlg.ReasonError.Length > 0, "khóa không có lý do: không đóng, hiện lỗi");
        lockDlg.Reason = "Vi phạm";
        Check(lockDlg.ReasonError.Length == 0, "nhập lý do thì lỗi biến mất");
        lockDlg.ConfirmCommand.Execute(null);
        Check(result == true, "có lý do: xác nhận đóng với true");
        var back = new LockReasonDialogViewModel("B"); bool? r2 = null; back.CloseRequested += r => r2 = r; back.BackCommand.Execute(null);
        Check(r2 == false, "nút quay lại đóng với false");

        MockDataSeed.CurrentUserId = "AD0001";
        var users = new MockUserService();
        var create = new UserEditorDialogViewModel(users, null, "AD0001");
        bool? closed = null; create.CloseRequested += r => closed = r;
        create.SaveCommand.Execute(null); WaitFor(() => create.HasFormError);
        Check(closed == null && create.NameError.Length > 0 && create.EmailError.Length > 0 && create.PasswordError.Length > 0 && create.HasFormError, "biểu mẫu trống: báo lỗi từng ô, không đóng");
        create.FullName = "Hoàng Thị Mới"; create.Email = "hoang.moi@student.uit.edu.vn"; create.TempPassword = "matkhau88";
        create.SaveCommand.Execute(null); WaitFor(() => closed != null);
        Check(closed == true && create.Saved?.Id == "22520225", "điền hợp lệ: lưu và đóng, trả về tài khoản mới");
        var dup = new UserEditorDialogViewModel(users, null, "AD0001") { FullName = "Trùng", Email = "hoang.moi@student.uit.edu.vn", TempPassword = "matkhau88" };
        bool? c2 = null; dup.CloseRequested += r => c2 = r;
        dup.SaveCommand.Execute(null); WaitFor(() => dup.EmailError.Length > 0);
        Check(c2 == null && dup.EmailError.Length > 0, "email trùng báo lỗi ngay ở ô Email", $"c2={c2} email='{dup.EmailError}' form='{dup.FormError}'");
        var self = new UserEditorDialogViewModel(users, MockDataSeed.Users.First(u => u.Id == "AD0001"), "AD0001");
        Check(!self.CanChangeRole && self.RoleHint.Length > 0, "sửa chính mình: khóa ô Vai trò");
        var other = new UserEditorDialogViewModel(users, MockDataSeed.Users.First(u => u.Role == UserRole.Reader && u.Id != "22520001"), "AD0001");
        Check(other.CanChangeRole && !other.IsCreate && other.SaveText == "Lưu thay đổi", "sửa người khác: đổi được vai trò");
        MockDataSeed.CurrentUserId = "22520001";
    }

    private static void UserManagement()
    {
        Group("P7 · Màn Quản lý người dùng (ViewModel)");
        MockDataSeed.Reset();
        MockDataSeed.CurrentUserId = "AD0001"; MockDataSeed.CurrentUserName = "Trần Văn Kiên";
        var toasts = new FakeToasts(); var dialogs = new FakeDialogs();
        var vm = new UserManagementViewModel(new MockUserService(), dialogs, toasts, new FakeSession());
        WaitIdle(() => vm.IsLoading);
        Eq(8, vm.Rows.Count, "trang 1 có 8 dòng");
        Eq(34, vm.TotalCount, "tổng 34 người dùng");
        Eq("3", vm.LockedUsersText, "thẻ 'Đang bị khóa' = 3");
        Check(vm.Rows.Single(r => r.Id == "AD0001").CanToggleLock == false || vm.Rows.All(r => r.Id != "AD0001"), "dòng của chính Admin không cho khóa");

        vm.SelectedRole = vm.Roles.First(r => r.Value == UserRole.Librarian); WaitIdle(() => vm.IsLoading);
        Eq(2, vm.Rows.Count, "lọc Thủ thư còn 2 dòng");
        vm.SelectedStatus = vm.Statuses.First(s => s.Value == AccountStatus.Locked); WaitIdle(() => vm.IsLoading);
        Check(vm.IsEmpty, "lọc Thủ thư + Đã khóa: trạng thái rỗng");
        vm.ClearFiltersCommand.Execute(null); WaitIdle(() => vm.IsLoading);
        Eq(34, vm.TotalCount, "Xóa bộ lọc trả về đủ 34");

        vm.Keyword = "22520209"; WaitIdle(() => vm.IsLoading);
        Eq(1, vm.Rows.Count, "tìm theo mã còn 1 dòng");
        var locked = vm.Rows[0];
        Check(locked.IsLocked, "22520209 đang bị khóa");
        dialogs.ConfirmResult = false;
        vm.ToggleLockCommand.Execute(locked); Thread.Sleep(200);
        Check(MockDataSeed.Users.First(u => u.Id == "22520209").IsActive == false, "hủy xác nhận mở khóa: không đổi");
        dialogs.ConfirmResult = true;
        vm.ToggleLockCommand.Execute(locked); WaitFor(() => MockDataSeed.Users.First(x => x.Id == "22520209").IsActive); WaitIdle(() => vm.IsLoading);
        Check(MockDataSeed.Users.First(u => u.Id == "22520209").IsActive, "xác nhận: mở khóa thành công");
        Check(toasts.Shown.Any(t => t.Kind == ToastKind.Success), "có toast thành công");
        Eq("2", vm.LockedUsersText, "thẻ khóa giảm còn 2");

        // Khóa qua hộp thoại lý do
        vm.Keyword = "22520210"; WaitIdle(() => vm.IsLoading);
        dialogs.OnShow = d => { if (d is LockReasonDialogViewModel l) { l.Reason = "Mượn không trả nhiều lần"; l.ConfirmCommand.Execute(null); } };
        vm.ToggleLockCommand.Execute(vm.Rows[0]); WaitFor(() => !MockDataSeed.Users.First(x => x.Id == "22520210").IsActive); WaitIdle(() => vm.IsLoading);
        var u = MockDataSeed.Users.First(x => x.Id == "22520210");
        Check(!u.IsActive && u.LockReason == "Mượn không trả nhiều lần", "khóa qua hộp thoại ghi đúng lý do");
        dialogs.OnShow = d => d.BackCommand.Execute(null);
        vm.Keyword = "22520211"; WaitIdle(() => vm.IsLoading);
        vm.ToggleLockCommand.Execute(vm.Rows[0]); Thread.Sleep(200);
        Check(MockDataSeed.Users.First(x => x.Id == "22520211").IsActive, "đóng hộp thoại lý do bằng nút quay lại: không khóa");
        MockDataSeed.CurrentUserId = "22520001";
    }

    private static void SystemConfig()
    {
        Group("P7 · Màn Cấu hình & Audit log (ViewModel)");
        MockDataSeed.Reset();
        MockDataSeed.CurrentUserId = "AD0001";
        var toasts = new FakeToasts(); var dialogs = new FakeDialogs();
        var vm = new SystemConfigViewModel(new MockSystemSettingsService(), new MockAuditLogService(), dialogs, toasts);
        WaitIdle(() => vm.IsLoading);
        Eq("5", vm.MaxLoansText, "nạp MaxBooks = 5"); Eq("14", vm.LoanDaysText, "nạp LoanDays = 14");
        Eq("5000", vm.FineRateText, "nạp FineRate = 5000"); Eq("72", vm.HoldHoursText, "nạp ReserveHours = 72");
        Check(vm.IsBusinessTab && !vm.CanSearch, "mở ở tab Tham số, ô tìm kiếm chung bị tắt");
        vm.MaxLoansText = "abc"; vm.SaveBusinessCommand.Execute(null); WaitFor(() => vm.HasBusinessError);
        Check(vm.HasBusinessError, "nhập chữ vào số: báo lỗi định dạng");
        vm.MaxLoansText = "0"; vm.SaveBusinessCommand.Execute(null); WaitFor(() => vm.HasBusinessError && vm.BusinessError.Contains("1 đến 50"));
        Check(vm.HasBusinessError && MockDataSeed.Settings.MaxActiveLoans == 5, "MaxBooks = 0: báo lỗi 1 đến 50 và không đổi hệ thống");
        vm.MaxLoansText = "4"; vm.FineRateText = "6.000"; vm.SaveBusinessCommand.Execute(null); WaitFor(() => MockDataSeed.Settings.MaxActiveLoans == 4); WaitIdle(() => vm.IsLoading);
        Check(!vm.HasBusinessError && MockDataSeed.Settings.MaxActiveLoans == 4 && MockDataSeed.Settings.FinePerDay == 6000m, "lưu hợp lệ (chấp nhận dấu chấm ngăn cách nghìn)");
        Check(toasts.Shown.Any(t => t.Kind == ToastKind.Success), "có toast lưu thành công");
        dialogs.ConfirmResult = false;
        vm.ResetBusinessCommand.Execute(null); Thread.Sleep(300);
        Eq(4, MockDataSeed.Settings.MaxActiveLoans, "hủy khôi phục mặc định: giữ nguyên");
        dialogs.ConfirmResult = true;
        vm.ResetBusinessCommand.Execute(null); WaitFor(() => MockDataSeed.Settings.MaxActiveLoans == 5); WaitIdle(() => vm.IsLoading);
        Check(MockDataSeed.Settings.MaxActiveLoans == 5 && MockDataSeed.Settings.FinePerDay == 5000m, "khôi phục mặc định thành công");

        vm.SmtpHost = ""; vm.SaveSmtpCommand.Execute(null); WaitFor(() => vm.HasSmtpError);
        Check(vm.HasSmtpError, "SMTP thiếu máy chủ: báo lỗi");
        vm.SmtpHost = "smtp.gmail.com"; vm.SmtpUser = "library@uit.edu.vn"; vm.SmtpPassword = "mat-khau-moi";
        vm.SaveSmtpCommand.Execute(null); WaitFor(() => vm.SmtpPassword == SystemConfigViewModel.PasswordMask);
        Check(!vm.HasSmtpError && MockDataSeed.Settings.SmtpPassword == "mat-khau-moi" && vm.SmtpPassword == SystemConfigViewModel.PasswordMask, "lưu SMTP rồi che mật khẩu thành ********");
        vm.TestRecipient = "sai"; vm.TestEmailCommand.Execute(null); WaitFor(() => vm.HasSmtpError);
        Check(vm.HasSmtpError, "email thử sai định dạng: báo lỗi");
        vm.TestRecipient = "admin@x.vn"; vm.TestEmailCommand.Execute(null); WaitFor(() => toasts.Shown.Any(s => s.Message.Contains("thử")) || !vm.HasSmtpError); Thread.Sleep(200);
        Check(!vm.HasSmtpError, "email thử hợp lệ: không lỗi");

        vm.TabIndex = 2; WaitIdle(() => vm.IsLoading);
        Check(vm.IsAuditTab && vm.CanSearch && vm.AuditRows.Count > 0, "tab Audit log: bật tìm kiếm, có dòng");
        Check(vm.AuditRows.Zip(vm.AuditRows.Skip(1), (a, b) => a.Entry.Time >= b.Entry.Time).All(x => x), "Audit xếp mới nhất trước");
        Check(vm.AuditRows.Any(r => r.Action.Contains("cấu hình", StringComparison.OrdinalIgnoreCase)), "thay đổi cấu hình vừa làm hiện trong nhật ký");
        vm.SelectedResult = vm.Results.First(r => r.Value == false); WaitIdle(() => vm.IsLoading);
        Check(vm.AuditRows.All(r => !r.Entry.Success) && vm.AuditRows.Count >= 1, "lọc 'Thất bại' chỉ còn sự kiện thất bại");
        vm.ClearFiltersCommand.Execute(null); WaitIdle(() => vm.IsLoading);
        Check(vm.TotalCount >= 13, "Xóa bộ lọc: hiện lại đủ nhật ký");
        var tab = new SystemConfigViewModel(new MockSystemSettingsService(), new MockAuditLogService(), dialogs, toasts, 2);
        Check(tab.IsAuditTab, "mở thẳng tab Audit khi điều hướng từ Tổng quan");
        MockDataSeed.CurrentUserId = "22520001";
    }

    private static void ReportsAndDashboard()
    {
        Group("P7 · Báo cáo và Tổng quan Admin (ViewModel)");
        MockDataSeed.Reset();
        var toasts = new FakeToasts();
        var svc = new MockReportService();
        var vm = new ReportsViewModel(svc, new CsvReportExportService(), new FakeFiles(), toasts);
        WaitIdle(() => vm.IsLoading);
        var data = Await(svc.GetReportAsync(ReportPeriod.Last6Months)).ValueOrThrow();
        Eq(6, vm.Labels.Count, "mặc định kỳ 6 tháng: 6 nhãn");
        Eq(data.BorrowedThisMonth.ToString("N0"), vm.BorrowedText, "thẻ KPI lượt mượn khớp dữ liệu");
        Eq(data.OverdueNow.ToString("N0"), vm.OverdueText, "thẻ KPI sách quá hạn khớp dữ liệu");
        Eq(5, vm.TopBooks.Count, "5 sách mượn nhiều");
        vm.SelectedPeriod = vm.Periods.First(p => p.Value == ReportPeriod.Last3Months); WaitIdle(() => vm.IsLoading);
        Eq(3, vm.Labels.Count, "đổi sang 3 tháng: 3 nhãn, biểu đồ cập nhật");
        vm.SelectedPeriod = vm.Periods.First(p => p.Value == ReportPeriod.ThisYear); WaitIdle(() => vm.IsLoading);
        Eq(10, vm.Labels.Count, "năm nay: 10 nhãn");
        Check(vm.BorrowedTrend.Contains("so với tháng trước") || vm.BorrowedTrend.Contains("tháng trước"), "KPI có dòng xu hướng");
        vm.ExportCommand.Execute(null); WaitFor(() => toasts.Shown.Count > 0);
        Check(toasts.Shown.Any(t => t.Message.Length > 0) && File.Exists(FakeFiles.LastPath ?? "") , "xuất CSV ghi file và báo toast");
        if (FakeFiles.LastPath != null) File.Delete(FakeFiles.LastPath);

        var dash = new AdminDashboardViewModel(svc, new FakeSession(), new FakeNav());
        WaitIdle(() => dash.IsLoading);
        var ov = Await(svc.GetAdminOverviewAsync()).ValueOrThrow();
        Eq(ov.TotalUsers.ToString("N0"), dash.UsersText, "Tổng quan: tổng người dùng khớp");
        Eq(ov.LockedUsers.ToString("N0"), dash.LockedText, "Tổng quan: tài khoản khóa khớp");
        Eq(5, dash.Recent.Count, "Tổng quan: 5 hoạt động gần đây");
        Eq(6, dash.Labels.Count, "Tổng quan: biểu đồ 6 tháng");
        Check(dash.HeroText.Contains("34"), "Hero nêu số tài khoản thật");
        Eq("Xin chào, Kiên.", dash.Greeting, "lời chào dùng tên cuối");
        var routes = new List<(AppRoute, object?)>();
        var nav = new FakeNav(routes);
        var d2 = new AdminDashboardViewModel(svc, new FakeSession(), nav);
        d2.GoUsersCommand.Execute(null); d2.GoReportsCommand.Execute(null); d2.GoConfigCommand.Execute(null); d2.GoAuditCommand.Execute(null);
        Check(routes.Select(r => r.Item1).SequenceEqual(new[] { AppRoute.Users, AppRoute.Reports, AppRoute.SystemConfig, AppRoute.SystemConfig }) && (int?)routes[3].Item2 == 2, "thao tác nhanh điều hướng đúng (Audit mở tab 3)");
    }

    private static void TopBarSearchFilters_ST06()
    {
        Group("ST-06 · Ô lọc trên thanh trên cùng cho Dashboard, Báo cáo và Quầy");
        MockDataSeed.Reset();
        var toasts = new FakeToasts();
        var dialogs = new FakeDialogs();
        var books = new MockBookService();
        var loans = new MockLoanService();
        var reservations = new MockReservationService();
        var reports = new MockReportService();

        // 1. ReaderDashboardViewModel
        var readerDash = new ReaderDashboardViewModel(books, loans, reservations, new FakeReaderSession(), new FakeNav());
        WaitIdle(() => readerDash.IsLoading);
        Check(readerDash.CanSearch, "ReaderDashboard bật ô lọc");
        var totalDue = readerDash.DueLoans.Count;
        var totalFeatured = readerDash.FeaturedBooks.Count;
        Check(totalDue > 0 && totalFeatured > 0, "ReaderDashboard có dữ liệu mẫu trước khi lọc");
        var dueTitle = readerDash.DueLoans[0].Title;
        readerDash.ApplySearch(dueTitle[..Math.Min(5, dueTitle.Length)]);
        Check(readerDash.DueLoans.Count >= 1 && readerDash.DueLoans.All(d => LIBERO.Helpers.TextSearch.MatchesAny(dueTitle[..Math.Min(5, dueTitle.Length)], d.Id, d.Title, d.Author, d.CopyBarcode, d.Loan.Book?.Isbn)),
            "ReaderDashboard lọc sách cần trả theo từ khóa");
        readerDash.ApplySearch("zzzz-khong-ton-tai");
        Check(readerDash.DueLoans.Count == 0 && readerDash.FeaturedBooks.Count == 0 && !readerDash.HasDueLoans && !readerDash.HasFeaturedBooks,
            "ReaderDashboard không khớp từ khóa → rỗng");
        readerDash.ApplySearch(string.Empty);
        Eq(totalDue, readerDash.DueLoans.Count, "ReaderDashboard xóa lọc → khôi phục danh sách");
        Eq(totalFeatured, readerDash.FeaturedBooks.Count, "ReaderDashboard xóa lọc → khôi phục sách nổi bật");

        // 2. LibrarianDashboardViewModel
        var libDash = new LibrarianDashboardViewModel(books, loans, reservations, new FakeSession(), new FakeNav());
        WaitIdle(() => libDash.IsLoading);
        Check(libDash.CanSearch, "LibrarianDashboard bật ô lọc");
        var totalLow = libDash.LowStockBooks.Count;
        Check(totalLow > 0, "LibrarianDashboard có sách sắp hết trước khi lọc");
        var lowTitle = libDash.LowStockBooks[0].Title;
        libDash.ApplySearch(lowTitle[..Math.Min(5, lowTitle.Length)]);
        Check(libDash.LowStockBooks.Count >= 1 && libDash.LowStockBooks.Count <= totalLow, "LibrarianDashboard lọc sách sắp hết");
        libDash.ApplySearch(string.Empty);
        Eq(totalLow, libDash.LowStockBooks.Count, "LibrarianDashboard xóa lọc → khôi phục");

        // 3. AdminDashboardViewModel
        var adminDash = new AdminDashboardViewModel(reports, new FakeSession(), new FakeNav());
        WaitIdle(() => adminDash.IsLoading);
        Check(adminDash.CanSearch, "AdminDashboard bật ô lọc");
        var totalRecent = adminDash.Recent.Count;
        Check(totalRecent > 0, "AdminDashboard có hoạt động gần đây");
        var actionKeyword = adminDash.Recent[0].Action;
        adminDash.ApplySearch(actionKeyword);
        Check(adminDash.Recent.Count >= 1 && adminDash.Recent.All(r => LIBERO.Helpers.TextSearch.MatchesAny(actionKeyword, r.ShortTimeText, r.Action, r.Target, r.Actor, r.Detail)),
            "AdminDashboard lọc hoạt động gần đây");
        adminDash.ApplySearch("zzzz-khong-co");
        Check(adminDash.Recent.Count == 0 && !adminDash.HasRecent, "AdminDashboard không khớp → HasRecent=false");
        adminDash.ApplySearch(string.Empty);
        Eq(totalRecent, adminDash.Recent.Count, "AdminDashboard xóa lọc → khôi phục");

        // 4. ReportsViewModel
        var rptVm = new ReportsViewModel(reports, new CsvReportExportService(), new FakeFiles(), toasts);
        WaitIdle(() => rptVm.IsLoading);
        Check(rptVm.CanSearch, "ReportsViewModel bật ô lọc");
        var totalTop = rptVm.TopBooks.Count;
        var topTitle = rptVm.TopBooks[0].Title;
        rptVm.ApplySearch(topTitle[..Math.Min(5, topTitle.Length)]);
        Check(rptVm.TopBooks.Count >= 1 && rptVm.TopBooks.All(b => LIBERO.Helpers.TextSearch.MatchesAny(topTitle[..Math.Min(5, topTitle.Length)], b.Title, b.BookId)),
            "ReportsViewModel lọc bảng Top sách");
        rptVm.ApplySearch(string.Empty);
        Eq(totalTop, rptVm.TopBooks.Count, "ReportsViewModel xóa lọc → khôi phục TopBooks");

        // 5. DeskViewModel (3 tab: Mượn, Trả, Đặt giữ)
        var desk = new DeskViewModel(loans, books, reservations, dialogs, toasts, 0);
        Check(desk.CanSearch, "DeskViewModel bật ô lọc");
        desk.Borrow.MemberCode = "22520212";
        desk.Borrow.VerifyMemberCommand.Execute(null);
        WaitFor(() => desk.Borrow.IsEligible);
        var b1Copy = MockDataSeed.Books.First(b => b.Id == "B001").Copies.First(c => c.Status == CopyStatus.Available);
        var b2Copy = MockDataSeed.Books.First(b => b.Id == "B002").Copies.First(c => c.Status == CopyStatus.Available);
        desk.Borrow.BookCode = b1Copy.Barcode;
        desk.Borrow.AddBookCommand.Execute(null);
        WaitFor(() => desk.Borrow.Cart.Count == 1);
        desk.Borrow.BookCode = b2Copy.Barcode;
        desk.Borrow.AddBookCommand.Execute(null);
        WaitFor(() => desk.Borrow.Cart.Count == 2);
        desk.ApplySearch(b1Copy.Barcode);
        Eq(1, desk.Borrow.VisibleCart.Count, "Tab Mượn: lọc VisibleCart theo mã vạch mà giữ nguyên Cart");
        Eq(2, desk.Borrow.Cart.Count, "Tab Mượn: Cart gốc vẫn đủ 2 cuốn để lập phiếu");
        desk.ApplySearch(string.Empty);
        Eq(2, desk.Borrow.VisibleCart.Count, "Tab Mượn: xóa lọc hiện đủ 2 cuốn");

        desk.SelectedTab = 1;
        var borrowedLoan = MockDataSeed.Loans.First(l => l.Status != LoanStatus.Returned);
        desk.Return.ScanCode = borrowedLoan.CopyBarcode;
        desk.Return.ScanCommand.Execute(null);
        WaitFor(() => desk.Return.Candidates.Count == 1);
        desk.ApplySearch("zzzz-khong-khop");
        Eq(0, desk.Return.VisibleCandidates.Count, "Tab Trả: lọc VisibleCandidates không khớp");
        desk.ApplySearch(borrowedLoan.CopyBarcode);
        Eq(1, desk.Return.VisibleCandidates.Count, "Tab Trả: lọc VisibleCandidates khớp mã vạch");

        string? pushed = null;
        desk.SearchTextPushed += t => pushed = t;
        desk.SelectedTab = 2;
        WaitIdle(() => desk.Queue.IsLoading);
        var queueCount = desk.Queue.Rows.Count;
        Check(queueCount > 0, "Tab Đặt giữ có dữ liệu");
        desk.Queue.Keyword = desk.Queue.Rows[0].Id;
        WaitIdle(() => desk.Queue.IsLoading);
        Eq(desk.Queue.Rows[0].Id, pushed, "Tab Đặt giữ: gõ ở ô nội dung đẩy lên thanh tìm kiếm trên cùng");
        desk.ApplySearch(string.Empty);
        WaitIdle(() => desk.Queue.IsLoading);
        Eq(queueCount, desk.Queue.Rows.Count, "Tab Đặt giữ: xóa lọc từ thanh trên cùng khôi phục hàng đợi");
    }

    private sealed class FakeReaderSession : ISessionContext
    {
        public UserRole CurrentRole => UserRole.Reader;
        public string UserId => "22520001";
        public string DisplayName => "Lê Minh Anh";
        public string Initials => "LA";
        public string RoleDisplayName => "Độc giả";
        public event EventHandler? SessionChanged { add { } remove { } }
        public bool IsSignedIn => true;
        public void SignIn(LIBERO.Services.Auth.AuthenticatedUser user) { }
        public void SignOut() { }
    }

    internal sealed class FakeFiles : IFileDialogService
    {
        public static string? LastPath;
        public string? PickImage(out string? error) { error = null; return null; }
        public string? PickSaveCsv(string suggestedFileName) => LastPath = Path.Combine(Path.GetTempPath(), "p7-" + suggestedFileName);
    }

    internal sealed class FakeNav : INavigationService
    {
        private readonly List<(AppRoute, object?)> _log;
        public FakeNav(List<(AppRoute, object?)>? log = null) { _log = log ?? new(); }
        public AppRoute CurrentRoute => AppRoute.Dashboard;
        public object? CurrentParameter => null;
        public LIBERO.ViewModels.Pages.PageViewModelBase? CurrentPage => null;
        public bool CanGoBack => false;
        public Func<double>? ScrollOffsetProvider { get; set; }
        public event EventHandler<NavigatedEventArgs>? Navigated { add { } remove { } }
        public void Navigate(AppRoute route, object? parameter = null) => _log.Add((route, parameter));
        public void NavigateRoot(AppRoute route, object? parameter = null) => _log.Add((route, parameter));
        public void GoBack() { }
    }
}
