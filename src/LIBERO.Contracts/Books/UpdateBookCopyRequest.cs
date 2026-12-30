namespace LIBERO.Contracts.Books;

/// <summary>Cập nhật tình trạng và/hoặc vị trí kệ, ghi chú cho một bản sao vật lý (UC-13, BR-18, BR-19).</summary>
public sealed class UpdateBookCopyRequest
{
    /// <summary>Tình trạng mới của bản sao (null = giữ nguyên). Không đổi được khi bản sao đang Borrowed hoặc Reserved.</summary>
    public CopyCondition? ConditionStatus { get; init; }

    /// <summary>Vị trí lưu trữ của bản sao (null = giữ nguyên).</summary>
    public string? ShelfLocation { get; init; }

    /// <summary>Ghi chú / lý do (bắt buộc khi đặt ConditionStatus = Damaged hoặc Lost).</summary>
    public string? Notes { get; init; }
}
