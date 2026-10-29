namespace LIBERO.Models;

/// <summary>Một trang kết quả. Thiết kế sẵn cho phân trang phía máy chủ khi có API.</summary>
public sealed record PagedResult<T>(IReadOnlyList<T> Items, int TotalCount, int Page, int PageSize)
{
    public int PageCount => PageSize <= 0 ? 0 : (int)Math.Ceiling(TotalCount / (double)PageSize);

    public static PagedResult<T> Empty(int pageSize) => new(Array.Empty<T>(), 0, 1, pageSize);
}
