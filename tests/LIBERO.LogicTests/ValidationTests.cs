using LIBERO.Helpers;
using static LIBERO.LogicTests.T;

namespace LIBERO.LogicTests;

/// <summary>DFID001–004: kiểm tra đầu vào phía WPF phải khớp quy tắc của server (BR-26, BR-45).</summary>
public static class ValidationTests
{
    public static void RunAll()
    {
        Group("BR-26 · FormValidation email");
        Check(FormValidation.IsValidEmail("  reader@lib.vn  "), "email hợp lệ, có khoảng trắng hai đầu");
        Check(!FormValidation.IsValidEmail("reader@lib..vn"), "hai dấu chấm liên tiếp bị từ chối");
        Check(!FormValidation.IsValidEmail(new string('a', 93) + "@lib.com"), "101 ký tự bị từ chối");
        Check(FormValidation.IsValidEmail(new string('a', 92) + "@lib.com"), "100 ký tự được chấp nhận");

        Group("BR-45 · FormValidation số điện thoại");
        Check(FormValidation.IsValidPhone("0912 345 678"), "cho phép khoảng trắng");
        Check(FormValidation.IsValidPhone("091234567"), "9 chữ số");
        Check(FormValidation.IsValidPhone("091234567890123"), "15 chữ số");
        Check(!FormValidation.IsValidPhone("0912345678901234"), "16 chữ số bị từ chối");
        Check(!FormValidation.IsValidPhone("+84912345678"), "dấu + bị từ chối như server");
    }
}
