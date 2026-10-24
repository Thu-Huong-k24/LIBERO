namespace LIBERO.Config;

/// <summary>
/// Cấu hình toàn ứng dụng ở giai đoạn demo (chưa có backend).
/// </summary>
public static class AppConfig
{
    public const string ApplicationName = "LIBERO";

    /// <summary>
    /// Bật các chức năng chỉ dành cho bản demo: dữ liệu mock, menu đổi vai trò demo,
    /// lớp nền trang trí chuyển động (các giai đoạn sau). Đặt false để tắt.
    /// </summary>
    public static bool IsDemoMode { get; set; } = true;
}
