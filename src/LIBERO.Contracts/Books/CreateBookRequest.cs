using System.ComponentModel.DataAnnotations;
using LIBERO.Contracts.Common;

namespace LIBERO.Contracts.Books;

/// <summary>Thêm đầu sách mới kèm bản sao (UC-13, SDD "POST /api/books"). ISBN trùng → 409 (BR-20).</summary>
public sealed class CreateBookRequest : BookWriteRequestBase
{
    [StringLength(ValidationLimits.IsbnMaxLength, MinimumLength = 1)]
    public required string Isbn { get; init; }

    /// <summary>Số bản nhập, ≥ 1 khi thêm mới (SDD §3.6).</summary>
    [Range(1, int.MaxValue)]
    public required int CopyCount { get; init; }

    /// <summary>Mã vạch bắt đầu; server sinh CopyCount mã liên tiếp (BR-19).</summary>
    [StringLength(ValidationLimits.BarcodeMaxLength, MinimumLength = 1)]
    public required string StartBarcode { get; init; }

    /// <summary>Tình trạng ban đầu của các bản nhập. Prototype cho chọn "Tốt" / "Hỏng nhẹ".</summary>
    public CopyCondition InitialCondition { get; init; } = CopyCondition.Good;
}
