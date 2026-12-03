using LIBERO.Data.Mock;
using LIBERO.Models;
using LIBERO.Services.Auth;
using LIBERO.Services.Data;
using LIBERO.Services.Navigation;
using LIBERO.Services.Session;
using LIBERO.ViewModels.Auth;
using static LIBERO.LogicTests.T;
using V = LIBERO.LogicTests.Phase7VmTests;

namespace LIBERO.LogicTests;

/// <summary>
/// Kiểm thử 3 tài khoản demo: vai trò được xác định từ TÀI KHOẢN (không còn ô chọn vai trò), phiên đăng nhập/đăng xuất
/// không giữ phiên cũ, và quyền truy cập màn hình vẫn được kiểm ở tầng điều hướng (không chỉ ẩn nút).
/// </summary>
public static class DemoAccountTests
{
    public static void RunAll()
    {
        Accounts();
        SignIn();
        Session();
        LoginViewModel();
        Permissions();
    }

    private static void Accounts()
    {
        Group("Demo · Danh sách 3 tài khoản");
        MockDataSeed.Reset();
        Eq(3, DemoAccounts.All.Count, "đúng 3 tài khoản demo");
        Eq("user@gmail.com", DemoAccounts.All.Single(a => a.Role == UserRole.Reader).LoginName, "Độc giả: user@gmail.com");
        Eq("libarian@gmail.com", DemoAccounts.All.Single(a => a.Role == UserRole.Librarian).LoginName, "Thủ thư: libarian@gmail.com (đúng chính tả được yêu cầu)");
        Eq("admin@gmail.com", DemoAccounts.All.Single(a => a.Role == UserRole.Admin).LoginName, "Quản trị: admin@gmail.com");
        Check(DemoAccounts.All.Select(a => a.UserId).Distinct().Count() == 3, "mỗi tài khoản trỏ tới một người dùng riêng");
        Check(DemoAccounts.All.All(a => MockDataSeed.Users.Any(u => u.Id == a.UserId && u.Role == a.Role)), "vai trò khai báo khớp vai trò của người dùng trong dữ liệu mẫu");
        Check(DemoAccounts.FindUser("librarian@gmail.com") == null, "'librarian@gmail.com' (viết khác) không tự được sửa thành tài khoản demo");
    }

    private static void SignIn()
    {
        Group("Demo · Đăng nhập xác định vai trò từ tài khoản");
        MockDataSeed.Reset();
        var auth = new MockAuthService();

        var reader = Await(auth.SignInAsync("user@gmail.com", "12345678"));
        Check(reader.Success && reader.User != null, "user@gmail.com đăng nhập được");
        Eq(UserRole.Reader, reader.User!.Role, "user@gmail.com -> Độc giả");
        Eq("Lê Minh Anh", reader.User.FullName, "tên hồ sơ Độc giả");
        Eq("22520001", reader.User.Id, "mã người dùng Độc giả");

        var librarian = Await(auth.SignInAsync("libarian@gmail.com", "12345678"));
        Eq(UserRole.Librarian, librarian.User!.Role, "libarian@gmail.com -> Thủ thư");
        Eq("Nguyễn Thị Lan", librarian.User.FullName, "tên hồ sơ Thủ thư");

        var admin = Await(auth.SignInAsync("admin@gmail.com", "12345678"));
        Eq(UserRole.Admin, admin.User!.Role, "admin@gmail.com -> Quản trị viên");
        Eq("Trần Văn Kiên", admin.User.FullName, "tên hồ sơ Quản trị");

        Eq(UserRole.Admin, Await(auth.SignInAsync("  ADMIN@Gmail.com ", "12345678")).User?.Role, "email không phân biệt hoa thường, bỏ khoảng trắng hai đầu");

        var wrongPw = Await(auth.SignInAsync("user@gmail.com", "sai-mat-khau"));
        var unknown = Await(auth.SignInAsync("khong-co@gmail.com", "12345678"));
        Check(!wrongPw.Success && wrongPw.User == null, "sai mật khẩu bị từ chối");
        Check(!unknown.Success && unknown.User == null, "tài khoản không tồn tại bị từ chối");
        Eq(wrongPw.ErrorMessage, unknown.ErrorMessage, "cùng một thông báo cho sai mật khẩu và tài khoản lạ (không lộ tài khoản nào tồn tại)");
        Check(!Await(auth.SignInAsync("", "")).Success, "để trống bị từ chối");

        // Mật khẩu đổi ở Hồ sơ có hiệu lực cho lần đăng nhập sau
        var users = new MockUserService();
        MockDataSeed.CurrentUserId = "22520001";
        Check(Await(users.ChangePasswordAsync("22520001", MockDataSeed.DefaultPassword, "matkhaumoi9")).Success, "đổi mật khẩu Độc giả");
        Check(!Await(auth.SignInAsync("user@gmail.com", "12345678")).Success, "mật khẩu cũ không còn dùng được");
        Check(Await(auth.SignInAsync("user@gmail.com", "matkhaumoi9")).Success, "mật khẩu mới đăng nhập được");

        // Tài khoản bị khóa không đăng nhập được
        MockDataSeed.Users.Single(u => u.Id == "NV0007").IsActive = false;
        var locked = Await(auth.SignInAsync("libarian@gmail.com", "12345678"));
        Check(!locked.Success && locked.User == null && (locked.ErrorMessage ?? "").Contains("khóa"), "tài khoản bị khóa bị từ chối");

        // Đăng ký: email demo coi là đã tồn tại
        MockDataSeed.Reset();
        Check(!Await(auth.RegisterAsync(new RegistrationRequest("A", "admin@gmail.com", "", "1", "12345678"))).Success, "không đăng ký trùng email tài khoản demo");
        Check(Await(auth.RegisterAsync(new RegistrationRequest("A", "moi@gmail.com", "", "1", "12345678"))).Success, "email mới đăng ký được");
    }

    private static void Session()
    {
        Group("Demo · Phiên đăng nhập / đăng xuất");
        MockDataSeed.Reset();
        var session = new DemoSessionContext();
        var changed = 0;
        session.SessionChanged += (_, _) => changed++;

        Check(!session.IsSignedIn && session.UserId.Length == 0 && session.DisplayName.Length == 0, "ban đầu chưa có người dùng");
        Eq(string.Empty, MockDataSeed.CurrentUserId, "kho dữ liệu mẫu không có người thao tác khi chưa đăng nhập");

        session.SignIn(new AuthenticatedUser("22520001", "Lê Minh Anh", "user@gmail.com", UserRole.Reader));
        Check(session.IsSignedIn, "đã đăng nhập");
        Eq(UserRole.Reader, session.CurrentRole, "vai trò Độc giả");
        Eq("Độc giả", session.RoleDisplayName, "tên vai trò hiển thị");
        Eq("Lê Minh Anh", session.DisplayName, "tên người dùng");
        Eq("22520001", MockDataSeed.CurrentUserId, "Audit Log ghi đúng người thao tác");

        session.SignOut();
        Check(!session.IsSignedIn, "đăng xuất xóa phiên");
        Check(session.UserId.Length == 0 && session.DisplayName.Length == 0 && session.RoleDisplayName.Length == 0, "không giữ lại mã/tên/vai trò của phiên trước");
        Eq(string.Empty, MockDataSeed.CurrentUserId, "kho dữ liệu mẫu cũng quên người thao tác cũ");
        Eq(UserRole.Reader, session.CurrentRole, "chưa đăng nhập thì chỉ ở mức quyền thấp nhất");

        session.SignIn(new AuthenticatedUser("AD0001", "Trần Văn Kiên", "admin@gmail.com", UserRole.Admin));
        Eq(UserRole.Admin, session.CurrentRole, "đăng nhập tài khoản khác: vai trò mới");
        Eq("Trần Văn Kiên", session.DisplayName, "tên của tài khoản mới, không còn tên cũ");
        Eq("AD0001", MockDataSeed.CurrentUserId, "người thao tác là tài khoản mới");
        Eq(3, changed, "mỗi lần đăng nhập/đăng xuất đều báo SessionChanged");
        session.SignOut();
        MockDataSeed.CurrentUserId = "22520001"; MockDataSeed.CurrentUserName = "Lê Minh Anh";
    }

    private static void LoginViewModel()
    {
        Group("Demo · Biểu mẫu đăng nhập (không có ô chọn vai trò)");
        MockDataSeed.Reset();
        var vm = new LoginFormViewModel(new MockAuthService());
        Check(typeof(LoginFormViewModel).GetProperty("SelectedRole") == null && typeof(LoginFormViewModel).GetProperty("Roles") == null, "ViewModel không còn thuộc tính chọn vai trò");
        Eq(string.Empty, vm.UserName, "không điền sẵn tên đăng nhập");

        AuthenticatedUser? signedIn = null;
        vm.SignedIn += u => signedIn = u;

        vm.SignInCommand.Execute(null);
        Check(vm.UserNameError.Length > 0 && vm.PasswordError.Length > 0 && signedIn == null, "để trống: báo lỗi từng ô, không đăng nhập");

        vm.UserName = "libarian@gmail.com"; vm.Password = "sai";
        vm.SignInCommand.Execute(null);
        V.WaitFor(() => vm.SignInButtonText == "Đăng nhập");
        Check(signedIn == null && vm.HasGeneralError, "sai mật khẩu: báo lỗi chung, không phát sự kiện đăng nhập");

        vm.Password = "12345678";
        vm.SignInCommand.Execute(null);
        V.WaitFor(() => signedIn != null);
        Eq(UserRole.Librarian, signedIn?.Role, "đăng nhập libarian@gmail.com phát sự kiện với vai trò Thủ thư");
        Eq(string.Empty, vm.Password, "mật khẩu được xóa sau khi đăng nhập");

        vm.UserName = "x"; vm.Password = "y";
        vm.Reset();
        Check(vm.UserName.Length == 0 && vm.Password.Length == 0 && !vm.HasGeneralError, "Reset (đăng xuất) xóa tên đăng nhập, mật khẩu và lỗi");
    }

    private static void Permissions()
    {
        Group("Demo · Quyền truy cập kiểm tra ở tầng điều hướng");
        Check(!RouteCatalog.IsRouteAllowed(AppRoute.Users, UserRole.Reader), "Độc giả không vào được Quản lý người dùng");
        Check(!RouteCatalog.IsRouteAllowed(AppRoute.SystemConfig, UserRole.Reader), "Độc giả không vào được Cấu hình");
        Check(!RouteCatalog.IsRouteAllowed(AppRoute.BookManagement, UserRole.Reader), "Độc giả không vào được Quản lý kho");
        Check(!RouteCatalog.IsRouteAllowed(AppRoute.Desk, UserRole.Reader), "Độc giả không vào được Quầy mượn trả");
        Check(!RouteCatalog.IsRouteAllowed(AppRoute.Users, UserRole.Librarian), "Thủ thư không vào được Quản lý người dùng");
        Check(RouteCatalog.IsRouteAllowed(AppRoute.Users, UserRole.Admin) && RouteCatalog.IsRouteAllowed(AppRoute.Reports, UserRole.Admin), "Quản trị vào được Người dùng và Báo cáo");
        Check(RouteCatalog.IsRouteAllowed(AppRoute.Desk, UserRole.Librarian) && !RouteCatalog.IsRouteAllowed(AppRoute.Desk, UserRole.Admin), "Quầy mượn trả chỉ của Thủ thư");
    }
}
