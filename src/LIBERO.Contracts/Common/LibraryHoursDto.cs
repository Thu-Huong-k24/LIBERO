namespace LIBERO.Contracts.Common;

/// <summary>
/// Giờ mở cửa hiển thị ở màn hình đăng nhập, trước khi có token (FR-AUTH-08, BR-37; prototype: "Giờ mở cửa thư viện
/// 07:30–20:00, Thứ 2 – Thứ 7, Chủ nhật nghỉ"). Endpoint công khai <c>GET /api/public/opening-hours</c>
/// do contract đề xuất (PROVISIONAL, quyết định D-13). Chỉ đọc; chỉnh bằng SystemConfigs.
/// </summary>
public sealed class LibraryHoursDto
{
    /// <summary>Giờ mở cửa (mặc định 07:30).</summary>
    public required TimeOnly OpenTime { get; init; }

    /// <summary>Giờ đóng cửa (mặc định 20:00).</summary>
    public required TimeOnly CloseTime { get; init; }

    /// <summary>Các ngày mở cửa theo ISO-8601 (1 = Thứ hai … 7 = Chủ nhật). Mặc định 1–6 (BR-37).</summary>
    public required IReadOnlyList<int> OpenIsoWeekdays { get; init; }
}
