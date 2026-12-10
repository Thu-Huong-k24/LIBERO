using LIBERO.Contracts.Common;

namespace LIBERO.Api.Persistence;

/// <summary>
/// Quy ước phân trang dùng chung cho mọi danh sách (BR-45): <c>Page</c> từ 1, <c>PageSize</c> 1..<see cref="MaxPageSize"/>,
/// trang vượt quá tổng trả danh sách rỗng kèm <c>TotalCount</c> thật. Trước đây mỗi module (Catalog, Loans, Reservations, Admin users)
/// tự viết lại phần này với câu thông báo hơi khác nhau.
/// </summary>
public static class Paging
{
    public const int MaxPageSize = 100;

    public const string PageMessage = "Số trang phải từ 1.";
    public static readonly string PageSizeMessage = $"Số dòng mỗi trang phải từ 1 đến {MaxPageSize}.";

    /// <summary>Thêm lỗi của <paramref name="page"/>/<paramref name="pageSize"/> vào <paramref name="errors"/> (khóa <c>Page</c>, <c>PageSize</c>).</summary>
    public static void CollectErrors(int page, int pageSize, IDictionary<string, string[]> errors)
    {
        if (page < 1)
            errors[nameof(PagedQuery.Page)] = [PageMessage];
        if (pageSize < 1 || pageSize > MaxPageSize)
            errors[nameof(PagedQuery.PageSize)] = [PageSizeMessage];
    }

    public static void CollectErrors(PagedQuery query, IDictionary<string, string[]> errors)
        => CollectErrors(query.Page, query.PageSize, errors);

    /// <summary>
    /// Vị trí bắt đầu của trang; <c>false</c> khi trang nằm ngoài <paramref name="totalCount"/> (khi đó trả <see cref="Empty{T}"/>).
    /// </summary>
    public static bool TryGetOffset(int page, int pageSize, int totalCount, out int offset)
    {
        var value = ((long)page - 1) * pageSize;
        if (value >= totalCount || value > int.MaxValue)
        {
            offset = 0;
            return false;
        }

        offset = (int)value;
        return true;
    }

    public static PagedResult<T> Empty<T>(int page, int pageSize, int totalCount) => new()
    {
        Items = Array.Empty<T>(),
        Page = page,
        PageSize = pageSize,
        TotalCount = totalCount
    };

    public static PagedResult<T> Of<T>(IReadOnlyList<T> items, int page, int pageSize, int totalCount) => new()
    {
        Items = items,
        Page = page,
        PageSize = pageSize,
        TotalCount = totalCount
    };
}
