using LIBERO.Data.Mock;
using LIBERO.Models;
using LIBERO.Services.Data;
using LIBERO.Services.Navigation;
using LIBERO.Services.Toasts;
using LIBERO.ViewModels.Dialogs;
using static LIBERO.LogicTests.T;
using V = LIBERO.LogicTests.Phase7VmTests;

namespace LIBERO.LogicTests;

/// <summary>Kiểm thử phần logic của thanh tiêu đề (tên màn hình) và hộp thoại Hồ sơ cá nhân của Thủ thư/Quản trị.</summary>
public static class WindowShellTests
{
    public static void RunAll()
    {
        WindowTitle();
        StaffProfile();
    }

    private static void WindowTitle()
    {
        Group("Window · Tên màn hình trên thanh tiêu đề");
        Eq("Đăng nhập", RouteCatalog.GetWindowTitle(false, false, 0, AppRoute.Dashboard, UserRole.Reader), "chưa đăng nhập, tab Đăng nhập");
        Eq("Đăng ký", RouteCatalog.GetWindowTitle(false, false, 1, AppRoute.Dashboard, UserRole.Reader), "chưa đăng nhập, tab Đăng ký");
        Eq("Quên mật khẩu", RouteCatalog.GetWindowTitle(false, true, 0, AppRoute.Dashboard, UserRole.Reader), "chế độ quên mật khẩu ưu tiên hơn tab");
        Eq("Trang chủ", RouteCatalog.GetWindowTitle(true, false, 0, AppRoute.Dashboard, UserRole.Reader), "Độc giả: Dashboard = Trang chủ");
        Eq("Tổng quan", RouteCatalog.GetWindowTitle(true, false, 0, AppRoute.Dashboard, UserRole.Librarian), "Thủ thư: Dashboard = Tổng quan");
        Eq("Quản lý kho sách", RouteCatalog.GetWindowTitle(true, false, 0, AppRoute.BookManagement, UserRole.Librarian), "Quản lý kho sách");
        Eq("Quản lý người dùng", RouteCatalog.GetWindowTitle(true, false, 0, AppRoute.Users, UserRole.Admin), "Quản lý người dùng");
        Eq("Tra cứu sách", RouteCatalog.GetWindowTitle(true, true, 1, AppRoute.Browse, UserRole.Reader), "đã đăng nhập: bỏ qua trạng thái xác thực cũ");
        var all = Enum.GetValues<AppRoute>().Where(r => r != AppRoute.ControlGallery);
        Check(all.All(r => !string.IsNullOrWhiteSpace(RouteCatalog.GetWindowTitle(true, false, 0, r, UserRole.Admin))), "mọi route đều có tên (không để trống)");
    }

    private static void StaffProfile()
    {
        Group("Window · Hồ sơ cá nhân (Thủ thư / Quản trị)");
        MockDataSeed.Reset();
        var users = new MockUserService();
        var user = Await(users.GetUserAsync("NV0007")).ValueOrThrow()!;
        var toasts = new V.FakeToasts();

        var vm = new StaffProfileDialogViewModel(user, users, toasts);
        Check(vm.Email == "lan.nt@library.edu.vn" && vm.FullName == "Nguyễn Thị Lan" && vm.RoleName.Length > 0, "nạp họ tên, email (chỉ đọc) và vai trò");

        bool? closed = null;
        vm.CloseRequested += r => closed = r;
        vm.FullName = "  ";
        vm.SaveCommand.Execute(null);
        V.WaitFor(() => vm.NameError.Length > 0);
        Check(vm.NameError.Length > 0 && closed == null, "họ tên trống bị chặn, hộp thoại không đóng");

        vm.FullName = "Nguyễn Thị Lan";
        vm.NewPassword = "matkhaumoi1";
        vm.SaveCommand.Execute(null);
        V.WaitFor(() => vm.CurrentError.Length > 0);
        Check(vm.CurrentError.Length > 0 && closed == null, "nhập mật khẩu mới mà thiếu mật khẩu hiện tại bị chặn");

        vm.CurrentPassword = "sai-mat-khau";
        vm.SaveCommand.Execute(null);
        V.WaitFor(() => vm.CurrentError.Contains("không đúng"));
        Check(vm.CurrentError.Contains("không đúng") && closed == null, "mật khẩu hiện tại sai bị từ chối ngay trong hộp thoại");

        vm.CurrentPassword = MockDataSeed.DefaultPassword;
        vm.NewPassword = "1234567";
        vm.SaveCommand.Execute(null);
        V.WaitFor(() => vm.NewError.Length > 0);
        Check(vm.NewError.Length > 0 && closed == null, "mật khẩu mới < 8 ký tự bị chặn (BR-27)");

        vm.FullName = "Nguyễn Thị Lan (Trưởng quầy)";
        vm.NewPassword = "matkhaumoi1";
        vm.SaveCommand.Execute(null);
        V.WaitFor(() => closed != null);
        var saved = Await(users.GetUserAsync("NV0007")).ValueOrThrow()!;
        Check(closed == true && saved.FullName == "Nguyễn Thị Lan (Trưởng quầy)", "lưu thành công: đóng hộp thoại và ghi họ tên qua IUserService");
        Check(saved.Email == "lan.nt@library.edu.vn", "email không bị đổi");
        Check(MockDataSeed.Passwords.TryGetValue("NV0007", out var pw) && pw == "matkhaumoi1", "mật khẩu mới được ghi qua IUserService");
        Check(toasts.Shown.Any(t => t.Kind == ToastKind.Success), "có thông báo thành công");

        var cancel = new StaffProfileDialogViewModel(saved, users, toasts);
        bool? cr = null;
        cancel.CloseRequested += r => cr = r;
        cancel.CancelCommand.Execute(null);
        Check(cr == false, "nút Hủy đóng với kết quả false");
    }
}
