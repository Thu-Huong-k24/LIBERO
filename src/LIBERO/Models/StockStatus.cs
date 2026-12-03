namespace LIBERO.Models;

/// <summary>Tình trạng tồn kho của một đầu sách (quy tắc BR-08 trong prototype).</summary>
public enum StockStatus
{
    /// <summary>Hơn 3 bản sao khả dụng.</summary>
    Available,

    /// <summary>Còn 1 đến 3 bản sao.</summary>
    Limited,

    /// <summary>Hết bản sao.</summary>
    Unavailable
}
