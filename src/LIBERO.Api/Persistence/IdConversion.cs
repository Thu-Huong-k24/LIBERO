namespace LIBERO.Api.Persistence;

/// <summary>
/// Ranh giới kiểu id phía máy chủ (D-28): DB và entity dùng <c>long</c> (BIGINT), Contracts và các bản ghi trong
/// <see cref="CirculationRecords"/> dùng <c>int</c>. Chuyển kiểu chỉ xảy ra ở repository (entity ↔ bản ghi) và ở lớp
/// ánh xạ ra DTO, luôn qua lớp này để tràn số được phát hiện thay vì cắt cụt âm thầm.
/// </summary>
public static class IdConversion
{
    /// <summary>Id trong DB → id của Contracts. Ném <see cref="OverflowException"/> khi không vừa <c>int</c> (không bao giờ cắt cụt).</summary>
    public static int ToContract(long id)
        => id is >= int.MinValue and <= int.MaxValue
            ? (int)id
            : throw new OverflowException($"Id {id} vượt phạm vi int của Contracts. Đổi kiểu id của Contracts (cần changelog và tăng version) trước khi dữ liệu tới ngưỡng này.");

    public static int? ToContract(long? id) => id is { } value ? ToContract(value) : null;

    /// <summary>Id của Contracts → id trong DB (luôn an toàn, mở rộng kiểu).</summary>
    public static long ToDb(int id) => id;
}
