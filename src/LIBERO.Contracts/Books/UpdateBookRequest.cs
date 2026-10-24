using System.ComponentModel.DataAnnotations;
using LIBERO.Contracts.Common;

namespace LIBERO.Contracts.Books;

/// <summary>
/// Sửa đầu sách và/hoặc nhập thêm bản sao (UC-13, SDD "PUT /api/books/{id}").
/// ISBN không đổi được qua request này (ĐỀ XUẤT — BR-20 khóa các trường thư mục khi tra cứu thấy ISBN).
/// </summary>
public sealed class UpdateBookRequest : BookWriteRequestBase
{
    /// <summary>false = vô hiệu hóa đầu sách thay cho xóa cứng (BR-21).</summary>
    public required bool IsActive { get; init; }

    /// <summary>Số bản nhập thêm, ≥ 0 khi sửa (SDD §3.6).</summary>
    [Range(0, int.MaxValue)]
    public int AdditionalCopies { get; init; }

    /// <summary>Mã vạch bắt đầu cho các bản nhập thêm; bắt buộc khi <see cref="AdditionalCopies"/> &gt; 0 (BR-19).</summary>
    [StringLength(ValidationLimits.BarcodeMaxLength)]
    public string? StartBarcode { get; init; }

    public CopyCondition InitialCondition { get; init; } = CopyCondition.Good;
}
