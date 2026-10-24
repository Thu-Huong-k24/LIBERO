using System.ComponentModel.DataAnnotations;

namespace LIBERO.Contracts.Common;

/// <summary>
/// Tham số phân trang phía server (NFR-04, FR-USER-01, FR-CAT-03, UC-05 bước 4).
/// Lớp cơ sở cho các query của danh sách lớn.
/// </summary>
public class PagedQuery
{
    /// <summary>Số trang, bắt đầu từ 1.</summary>
    [Range(1, int.MaxValue)]
    public int Page { get; set; } = 1;

    /// <summary>
    /// Số dòng mỗi trang. FR-CAT-03 cho chọn 4, 8, 24 ở danh mục sách.
    /// Giá trị mặc định 8 và mức tối đa là ĐỀ XUẤT (tài liệu chưa quy định).
    /// </summary>
    [Range(1, int.MaxValue)]
    public int PageSize { get; set; } = 8;
}
