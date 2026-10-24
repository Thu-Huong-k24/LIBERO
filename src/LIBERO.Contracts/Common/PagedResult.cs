namespace LIBERO.Contracts.Common;

/// <summary>Kết quả một trang của danh sách, kèm tổng số bản ghi (UC-05: "n đầu sách").</summary>
public sealed class PagedResult<T>
{
    public required IReadOnlyList<T> Items { get; init; }

    public required int Page { get; init; }

    public required int PageSize { get; init; }

    /// <summary>Tổng số bản ghi thỏa điều kiện lọc (trên mọi trang).</summary>
    public required int TotalCount { get; init; }
}
