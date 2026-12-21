using System.IO;
using LIBERO.Data.Mock;
using LIBERO.Services.Auth;
using LIBERO.ViewModels.Auth;
using static LIBERO.LogicTests.T;
using V = LIBERO.LogicTests.Phase7VmTests;

namespace LIBERO.LogicTests;

/// <summary>FR-AUTH-04: "Ghi nhớ đăng nhập" chỉ ghi nhớ tên đăng nhập, không bao giờ ghi nhớ mật khẩu (DEF-02).</summary>
public static class RememberLoginTests
{
    public static void RunAll()
    {
        FR_AUTH_04_RememberMe_SavesUserNameOnly_AndPrefillsNextTime();
        FR_AUTH_04_RememberMeOff_ForgetsSavedUserName();
        FR_AUTH_04_FailedSignIn_DoesNotChangeSavedUserName();
        FR_AUTH_04_FileStore_RoundTrip_NeverContainsPassword();
    }

    private sealed class MemoryStore : IRememberedLoginStore
    {
        public string? Value;
        public string? Load() => Value;
        public void Save(string userName) => Value = userName.Trim();
        public void Clear() => Value = null;
    }

    private static bool SignIn(LoginFormViewModel vm, string userName, string password)
    {
        var signedIn = false;
        vm.SignedIn += _ => signedIn = true;
        vm.UserName = userName;
        vm.Password = password;
        vm.SignInCommand.Execute(null);
        V.WaitFor(() => vm.SignInButtonText == "Đăng nhập" && (signedIn || vm.HasGeneralError));
        return signedIn;
    }

    private static void FR_AUTH_04_RememberMe_SavesUserNameOnly_AndPrefillsNextTime()
    {
        Group("FR-AUTH-04 · Ghi nhớ đăng nhập lưu tên đăng nhập và điền sẵn lần sau");
        MockDataSeed.Reset();
        var store = new MemoryStore();

        var first = new LoginFormViewModel(new MockAuthService(), store);
        Check(!first.RememberMe, "chưa ghi nhớ gì: ô Ghi nhớ đăng nhập bỏ chọn");
        first.RememberMe = true;
        Check(SignIn(first, "  libarian@gmail.com ", "12345678"), "đăng nhập thành công");
        Eq("libarian@gmail.com", store.Value, "lưu tên đăng nhập đã bỏ khoảng trắng");

        var next = new LoginFormViewModel(new MockAuthService(), store);
        Eq("libarian@gmail.com", next.UserName, "mở lại: điền sẵn tên đăng nhập đã ghi nhớ");
        Check(next.RememberMe, "mở lại: ô Ghi nhớ đăng nhập được chọn");
        Eq(string.Empty, next.Password, "mở lại: không điền mật khẩu");

        next.Password = "bat ky";
        next.Reset();
        Eq("libarian@gmail.com", next.UserName, "đăng xuất: giữ tên đăng nhập đã ghi nhớ");
        Eq(string.Empty, next.Password, "đăng xuất: xóa mật khẩu");
    }

    private static void FR_AUTH_04_RememberMeOff_ForgetsSavedUserName()
    {
        Group("FR-AUTH-04 · Bỏ chọn Ghi nhớ đăng nhập thì quên tên đã lưu");
        MockDataSeed.Reset();
        var store = new MemoryStore { Value = "libarian@gmail.com" };
        var vm = new LoginFormViewModel(new MockAuthService(), store);
        vm.RememberMe = false;
        Check(SignIn(vm, "libarian@gmail.com", "12345678"), "đăng nhập thành công");
        Check(store.Value is null, "không còn tên đăng nhập được lưu");
        vm.Reset();
        Eq(string.Empty, vm.UserName, "đăng xuất: ô tên đăng nhập trống");
    }

    private static void FR_AUTH_04_FailedSignIn_DoesNotChangeSavedUserName()
    {
        Group("FR-AUTH-04 · Đăng nhập sai không đổi tên đã ghi nhớ");
        MockDataSeed.Reset();
        var store = new MemoryStore { Value = "AD0001" };
        var vm = new LoginFormViewModel(new MockAuthService(), store) { RememberMe = true };
        Check(!SignIn(vm, "nguoi-la@gmail.com", "sai"), "sai mật khẩu: không đăng nhập");
        Eq("AD0001", store.Value, "tên đã ghi nhớ không bị ghi đè");
    }

    private static void FR_AUTH_04_FileStore_RoundTrip_NeverContainsPassword()
    {
        Group("FR-AUTH-04 · FileRememberedLoginStore chỉ lưu tên đăng nhập");
        var dir = Path.Combine(Path.GetTempPath(), "libero-remember-" + Guid.NewGuid().ToString("N"));
        var path = Path.Combine(dir, "remembered-login.json");
        try
        {
            var store = new FileRememberedLoginStore(path);
            Check(store.Load() is null, "chưa có file: không có tên ghi nhớ");

            MockDataSeed.Reset();
            var vm = new LoginFormViewModel(new MockAuthService(), store) { RememberMe = true };
            Check(SignIn(vm, "libarian@gmail.com", "12345678"), "đăng nhập thành công");
            var text = File.ReadAllText(path);
            Check(text.Contains("libarian@gmail.com") && !text.Contains("12345678"), "file có tên đăng nhập, không có mật khẩu", text);
            Eq("libarian@gmail.com", new FileRememberedLoginStore(path).Load(), "đọc lại từ file");

            File.WriteAllText(path, "{ hỏng");
            Check(store.Load() is null, "file hỏng: coi như chưa ghi nhớ, không lỗi");

            store.Save("AD0001");
            store.Clear();
            Check(!File.Exists(path), "Clear xóa file");
        }
        finally
        {
            if (Directory.Exists(dir))
            {
                Directory.Delete(dir, recursive: true);
            }
        }
    }
}
