using LIBERO.Data.Mock;
using LIBERO.Models;
using LIBERO.Services.Data;
using LIBERO.ViewModels.Dialogs;
using LIBERO.ViewModels.Librarian;
using LIBERO.ViewModels.Reader;
using static LIBERO.LogicTests.T;
using V = LIBERO.LogicTests.Phase7VmTests;

namespace LIBERO.LogicTests;

public static class Phase8Tests
{
    public static void RunAll()
    {
        Profile();
        Wishlist();
        Copies();
        DebtCollection();
    }

    private static void Profile()
    {
        Group("P8 · Tài khoản: hồ sơ và đổi mật khẩu");
        MockDataSeed.Reset();
        MockDataSeed.CurrentUserId = "22520001";
        var users = new MockUserService();
        var ok = Await(users.UpdateProfileAsync("22520001", "Lê Minh Anh Mới", "0901 234 567"));
        Check(ok.Success && ok.Value!.FullName == "Lê Minh Anh Mới" && ok.Value.Phone == "0901234567", "sửa họ tên + số điện thoại (bỏ khoảng trắng)");
        Check(ok.Value!.Email == "anh.lm@student.uit.edu.vn", "email không bị đổi (định danh duy nhất, BR-26)");
        Check(!Await(users.UpdateProfileAsync("22520001", "  ", "0901234567")).Success, "họ tên trống bị từ chối");
        Check(!Await(users.UpdateProfileAsync("22520001", "A", "abc")).Success, "số điện thoại sai bị từ chối");
        Check(!Await(users.UpdateProfileAsync("KHONG-CO", "A", "")).Success, "tài khoản không tồn tại báo lỗi");
        Check(Await(users.UpdateProfileAsync("22520001", "Lê Minh Anh", "")).Success, "cho phép bỏ trống số điện thoại");

        Check(!Await(users.ChangePasswordAsync("22520001", "sai-mat-khau", "matkhaumoi1")).Success, "mật khẩu hiện tại sai bị từ chối");
        Check(MockDataSeed.AuditLog.Any(e => e.Action == "Đổi mật khẩu thất bại" && !e.Success), "đổi mật khẩu thất bại được ghi nhật ký bảo mật");
        Check(!Await(users.ChangePasswordAsync("22520001", MockDataSeed.DefaultPassword, "1234567")).Success, "mật khẩu mới < 8 ký tự bị từ chối (BR-27)");
        Check(!Await(users.ChangePasswordAsync("22520001", MockDataSeed.DefaultPassword, MockDataSeed.DefaultPassword)).Success, "mật khẩu mới trùng mật khẩu cũ bị từ chối");
        Check(Await(users.ChangePasswordAsync("22520001", MockDataSeed.DefaultPassword, "matkhaumoi1")).Success, "đổi mật khẩu thành công");
        Check(!Await(users.ChangePasswordAsync("22520001", MockDataSeed.DefaultPassword, "matkhaumoi2")).Success, "mật khẩu cũ không còn dùng được");
        Check(Await(users.ChangePasswordAsync("22520001", "matkhaumoi1", "matkhaumoi2")).Success, "đổi tiếp bằng mật khẩu vừa đặt");
        Check(!MockDataSeed.AuditLog.Any(e => e.Detail.Contains("matkhaumoi")), "mật khẩu không bị ghi vào nhật ký");

        var toasts = new V.FakeToasts();
        var vm = new AccountViewModel(users, new MockLoanService(), new FakeSession1(), toasts);
        V.WaitIdle(() => vm.IsLoading);
        Eq("22520001", vm.UserId, "hiện mã người dùng");
        Eq("Lê Minh Anh", vm.FullName, "nạp họ tên vào biểu mẫu");
        var expectedActive = MockDataSeed.Loans.Count(l => l.BorrowerId == "22520001" && l.Status is LoanStatus.Borrowing or LoanStatus.Overdue);
        Eq(expectedActive.ToString(), vm.ActiveLoansText, "số sách đang mượn khớp phiếu mượn");
        vm.FullName = ""; vm.SaveProfileCommand.Execute(null); V.WaitFor(() => vm.NameError.Length > 0);
        Check(vm.NameError.Length > 0, "lưu hồ sơ thiếu họ tên: báo lỗi ở ô");
        vm.FullName = "Lê Minh Anh B"; vm.Phone = "123"; vm.SaveProfileCommand.Execute(null); V.WaitFor(() => vm.PhoneError.Length > 0);
        Check(vm.PhoneError.Length > 0, "số điện thoại sai: báo lỗi ở ô");
        vm.Phone = "0901234567"; vm.SaveProfileCommand.Execute(null); V.WaitFor(() => toasts.Shown.Count > 0);
        Check(MockDataSeed.Users.First(u => u.Id == "22520001").FullName == "Lê Minh Anh B", "lưu hồ sơ hợp lệ ghi vào dữ liệu");
        vm.ResetProfileCommand.Execute(null);
        Eq("Lê Minh Anh B", vm.FullName, "Hoàn tác trả ô nhập về giá trị đã lưu");
        vm.ChangePasswordCommand.Execute(null); V.WaitFor(() => vm.CurrentError.Length > 0);
        Check(vm.CurrentError.Length > 0 && vm.NewError.Length > 0, "đổi mật khẩu để trống: báo lỗi các ô");
        vm.CurrentPassword = "matkhaumoi2"; vm.NewPassword = "matkhaumoi3"; vm.ConfirmPassword = "khac";
        vm.ChangePasswordCommand.Execute(null); V.WaitFor(() => vm.ConfirmError.Length > 0);
        Check(vm.ConfirmError.Length > 0, "xác nhận mật khẩu không khớp: báo lỗi");
        vm.ConfirmPassword = "matkhaumoi3"; vm.ChangePasswordCommand.Execute(null); V.WaitFor(() => vm.CurrentPassword.Length == 0);
        Check(vm.CurrentPassword.Length == 0 && MockDataSeed.Passwords["22520001"] == "matkhaumoi3", "đổi mật khẩu thành công và xóa các ô nhập");
        vm.CurrentPassword = "sai"; vm.NewPassword = "matkhaumoi4"; vm.ConfirmPassword = "matkhaumoi4";
        vm.ChangePasswordCommand.Execute(null); V.WaitFor(() => vm.CurrentError.Length > 0);
        Check(vm.CurrentError.Contains("hiện tại"), "mật khẩu hiện tại sai: lỗi hiện ở ô mật khẩu hiện tại");
    }

    private sealed class FakeSession1 : LIBERO.Services.Session.ISessionContext
    {
        public UserRole CurrentRole => UserRole.Reader;
        public string UserId => "22520001";
        public string DisplayName => "Lê Minh Anh";
        public string Initials => "AL";
        public string RoleDisplayName => "Độc giả";
        public event EventHandler? SessionChanged { add { } remove { } }
        public bool IsSignedIn => true;
        public void SignIn(LIBERO.Services.Auth.AuthenticatedUser user) { }
        public void SignOut() { }
    }

    private static void Wishlist()
    {
        Group("P8 · Yêu thích");
        MockDataSeed.Reset();
        var favs = new MockFavoriteService();
        var toasts = new V.FakeToasts();
        var seeded = MockDataSeed.Favorites.Where(f => f.UserId == "22520001").Select(f => f.BookId).ToList();
        var vm = new WishlistViewModel(favs, new MockBookService(), new FakeSession1(), toasts, new V.FakeNav());
        V.WaitIdle(() => vm.IsLoading);
        Eq(seeded.Count, vm.Books.Count, "danh sách khớp dữ liệu yêu thích của độc giả");
        Check(seeded.Count > 0 && !vm.IsEmpty, "không rỗng");
        Check(vm.Books.Select(b => b.Title).SequenceEqual(vm.Books.Select(b => b.Title).OrderBy(x => x, StringComparer.CurrentCulture)), "sắp xếp theo tên sách");
        Check(vm.CanSearch && vm.SearchPlaceholder.StartsWith("Lọc sách yêu thích"), "ô lọc trên thanh trên cùng được bật cho màn Yêu thích");
        var keyword = vm.Books[0].Title.Substring(0, 4).ToUpperInvariant();
        vm.ApplySearch(keyword);
        Check(vm.Books.Count >= 1 && vm.Books.Count <= seeded.Count && vm.Books.All(x => LIBERO.Helpers.TextSearch.MatchesAny(keyword, x.Title, x.Author, x.Isbn, x.CallNumber)), "lọc theo từ khóa (không phân biệt hoa thường/dấu)");
        vm.ApplySearch("zzzzzz-khong-co");
        Check(vm.Books.Count == 0 && vm.IsFilteredEmpty && !vm.IsEmpty, "không khớp: trạng thái 'Không có sách phù hợp', không nhầm với danh sách rỗng");
        vm.ApplySearch(string.Empty);
        Eq(seeded.Count, vm.Books.Count, "xóa bộ lọc: hiện lại đủ sách đã lưu");
        var first = vm.Books[0];
        vm.RemoveCommand.Execute(first); V.WaitFor(() => vm.Books.Count == seeded.Count - 1);
        Eq(seeded.Count - 1, vm.Books.Count, "bỏ yêu thích: sách biến mất khỏi danh sách");
        Check(!MockDataSeed.Favorites.Contains(("22520001", first.Id)), "bỏ yêu thích được ghi vào dữ liệu");
        Check(toasts.Shown.Count == 1, "có thông báo");
        foreach (var b in vm.Books.ToList()) { vm.RemoveCommand.Execute(b); V.WaitFor(() => !vm.Books.Contains(b)); }
        Check(vm.IsEmpty && vm.CountText.StartsWith("0"), "bỏ hết: hiện trạng thái rỗng");
        var other = Await(favs.GetFavoriteBookIdsAsync("22520002")).ValueOrThrow();
        Eq(MockDataSeed.Favorites.Count(f => f.UserId == "22520002"), other.Count, "danh sách của độc giả khác không bị ảnh hưởng");
    }

    private static void Copies()
    {
        Group("P8 · Quản lý bản sao (BR-18, BR-19)");
        MockDataSeed.Reset();
        MockDataSeed.CurrentUserId = "NV0007";
        var books = new MockBookService();
        var toasts = new V.FakeToasts();
        var book = MockDataSeed.Books.First(b => b.Id == "B001");
        var dlg = new BookCopiesDialogViewModel(books, toasts, book);
        V.WaitFor(() => dlg.Rows.Count > 0);
        Eq(book.Copies.Count, dlg.Rows.Count, "liệt kê đủ bản sao của đầu sách");
        Check(dlg.Rows.Select(r => r.Barcode).Distinct().Count() == dlg.Rows.Count, "mã vạch duy nhất (BR-19)");
        Check(dlg.Summary.StartsWith(book.Copies.Count + " bản"), "tóm tắt số bản");
        var avail = dlg.Rows.First(r => r.Status == CopyStatus.Available);
        var before = book.AvailableCopies;
        dlg.MarkDamagedCommand.Execute(avail); V.WaitFor(() => toasts.Shown.Count > 0);
        Check(avail.Status == CopyStatus.Available && toasts.Shown[^1].Kind == ToastKind.Danger, "ghi nhận hỏng mà thiếu lý do bị từ chối");
        avail.Note = "Rách bìa, mất trang 40";
        dlg.MarkDamagedCommand.Execute(avail); V.WaitFor(() => avail.Status == CopyStatus.Unavailable);
        Check(avail.Status == CopyStatus.Unavailable && avail.Condition == CopyCondition.Damaged, "có lý do: chuyển sang Không khả dụng + Hỏng");
        Eq(before - 1, book.AvailableCopies, "số bản khả dụng giảm 1 (BR-09)");
        Check(avail.CanRestore && !avail.CanMarkProblem, "bản hỏng chỉ còn nút Đưa lại kho");
        dlg.RestoreCommand.Execute(avail); V.WaitFor(() => avail.Status == CopyStatus.Available);
        Check(avail.Status == CopyStatus.Available && avail.Condition == CopyCondition.Good && book.AvailableCopies == before, "đưa lại kho: Khả dụng và số bản trở về");
        var borrowed = dlg.Rows.FirstOrDefault(r => r.Status == CopyStatus.Borrowed);
        if (borrowed != null)
        {
            Check(!borrowed.CanChangeCondition, "bản đang mượn không đổi được tình trạng");
            borrowed.Note = "thử"; var n = toasts.Shown.Count;
            dlg.MarkLostCommand.Execute(borrowed); V.WaitFor(() => toasts.Shown.Count > n);
            Check(borrowed.Status == CopyStatus.Borrowed, "ép ghi mất bản đang mượn bị dịch vụ chặn");
        }
        else Check(false, "dữ liệu mẫu B001 có bản đang mượn");
        avail.Location = "Kệ Z9"; var m = toasts.Shown.Count;
        dlg.SaveLocationCommand.Execute(avail); V.WaitFor(() => toasts.Shown.Count > m);
        Eq("Kệ Z9", MockDataSeed.FindCopy(avail.Barcode)!.Copy.Location, "sửa vị trí bản sao");
        avail.Location = " "; m = toasts.Shown.Count;
        dlg.SaveLocationCommand.Execute(avail); V.WaitFor(() => toasts.Shown.Count > m);
        Eq("Kệ Z9", MockDataSeed.FindCopy(avail.Barcode)!.Copy.Location, "vị trí trống bị từ chối, giữ giá trị cũ");
        bool? closed = null; dlg.CloseRequested += r => closed = r; dlg.CloseCommand.Execute(null);
        Check(closed == true, "nút Đóng đóng hộp thoại");

        var dialogs = new V.FakeDialogs();
        dialogs.OnShow = d => d.BackCommand.Execute(null);
        var mb = new ManageBooksViewModel(books, new CsvBookExportService(), new V.FakeFiles(), toasts, new V.FakeNav(), dialogs);
        V.WaitIdle(() => mb.IsLoading);
        mb.ManageCopiesCommand.Execute(book); V.WaitFor(() => dialogs.Shown > 0);
        Check(dialogs.Shown == 1, "Quản lý kho mở hộp thoại bản sao");
        MockDataSeed.CurrentUserId = "22520001";
    }

    private static void DebtCollection()
    {
        Group("P8 · Thu nợ phạt tại quầy (BR-16, BR-07)");
        MockDataSeed.Reset();
        MockDataSeed.CurrentUserId = "NV0007";
        var loans = new MockLoanService();
        var toasts = new V.FakeToasts(); var dialogs = new V.FakeDialogs();
        var vm = new BorrowDeskViewModel(loans, toasts, dialogs);
        vm.MemberCode = "22520205";
        vm.VerifyMemberCommand.Execute(null); V.WaitFor(() => vm.HasMember);
        Check(vm.HasDebt && !vm.IsEligible, "độc giả 22520205 có nợ phạt nên không đủ điều kiện mượn");
        dialogs.ConfirmResult = false;
        vm.CollectDebtCommand.Execute(null); Thread.Sleep(300);
        Check(vm.HasDebt, "hủy xác nhận: nợ vẫn còn");
        dialogs.ConfirmResult = true;
        vm.CollectDebtCommand.Execute(null); V.WaitFor(() => !vm.HasDebt);
        Check(!vm.HasDebt && vm.IsEligible, "thu xong: hết nợ và đủ điều kiện mượn lại");
        Check(!MockDataSeed.Loans.Any(l => l.BorrowerId == "22520205" && l.HasUnpaidRecordedFine), "dữ liệu: khoản phạt đã đánh dấu đã thu");
        Check(MockDataSeed.Loans.Where(l => l.BorrowerId == "22520205" && l.FinePaidAt != null).All(l => l.FineCollectedBy == "NV0007"), "ghi nhận thủ thư thu tiền");
        Check(MockDataSeed.AuditLog.Any(e => e.Action == "Thu tiền phạt" && e.Target == "22520205"), "ghi nhật ký thu tiền phạt");
        Check(!Await(loans.CollectFinesAsync("22520205")).Success, "không thu hai lần");
        MockDataSeed.CurrentUserId = "22520001";
    }
}
