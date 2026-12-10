using ContractPaged = LIBERO.Contracts.Common;

namespace LIBERO.Services.Api;

/// <summary>
/// Tải hết mọi trang của một endpoint phân trang (<c>PagedResult&lt;T&gt;</c>) cho màn hình cần cả danh sách. Dùng chung cho các adapter
/// (phiếu, phạt, đặt giữ, yêu thích); trước đây mỗi adapter tự chép vòng lặp này.
/// <list type="bullet">
/// <item>Dừng khi nhận đủ <c>TotalCount</c> hoặc gặp trang rỗng.</item>
/// <item>Loại trùng theo id: phân trang theo offset nên dòng mới chen vào giữa hai lần gọi có thể làm một dòng xuất hiện ở hai trang.</item>
/// <item>Quá <see cref="MaxPages"/> trang thì báo lỗi với <c>tooLongMessage</c>, không trả danh sách cụt như thể đã đủ.</item>
/// </list>
/// </summary>
public static class ApiPaging
{
    public const int PageSize = 100;
    public const int MaxPages = 50;

    /// <summary>Số dòng tối đa tải được (<see cref="MaxPages"/> × <see cref="PageSize"/>), dùng trong câu thông báo "quá dài".</summary>
    public const int MaxItems = MaxPages * PageSize;

    /// <param name="buildPath">Đường dẫn cho trang <c>page</c> (đã gồm <c>page</c> và <c>pageSize</c> = <see cref="PageSize"/>).</param>
    public static async Task<ApiResult<List<TDto>>> FetchAllAsync<TDto>(
        ApiClient api,
        Func<int, string> buildPath,
        Func<TDto, int> getId,
        string tooLongMessage,
        CancellationToken ct)
    {
        var collected = new List<TDto>();
        var received = 0;
        var seen = new HashSet<int>();

        for (var page = 1; page <= MaxPages; page++)
        {
            var result = await api.GetAsync<ContractPaged.PagedResult<TDto>>(buildPath(page), ct);
            if (!result.IsSuccess)
                return ApiResult<List<TDto>>.Fail(result.Failure!);

            var batch = result.Value!;
            received += batch.Items.Count;
            foreach (var item in batch.Items)
            {
                if (seen.Add(getId(item)))
                    collected.Add(item);
            }

            if (batch.Items.Count == 0 || received >= batch.TotalCount)
                return ApiResult<List<TDto>>.Ok(collected);
        }

        return ApiResult<List<TDto>>.Fail(new ApiFailure(ApiFailureKind.Unexpected, 0, tooLongMessage));
    }
}
