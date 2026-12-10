using LIBERO.Data.Mock;

namespace LIBERO.Services.Time;

/// <summary>
/// "Bây giờ" của giao diện. Trước đây các ViewModel đọc thẳng <see cref="MockDataSeed.Now"/> (cố định 18/10/2026), nên khi bật API thật
/// số ngày trễ, phạt tạm tính, hạn trả và thời gian giữ chỗ vẫn tính theo ngày giả. Inject đồng hồ để màn hình dùng giờ thật khi nối API.
/// </summary>
public interface IClock
{
    DateTime Now { get; }
}

/// <summary>Đồng hồ của dữ liệu mẫu: luôn là <see cref="MockDataSeed.Now"/>, để dữ liệu mock (hạn trả, đơn giữ) hiển thị nhất quán.</summary>
public sealed class MockClock : IClock
{
    public static MockClock Instance { get; } = new();

    public DateTime Now => MockDataSeed.Now;
}

/// <summary>Giờ máy (giờ địa phương). Dùng khi có nhóm dịch vụ nối API thật.</summary>
public sealed class SystemClock : IClock
{
    public static SystemClock Instance { get; } = new();

    public DateTime Now => DateTime.Now;
}
