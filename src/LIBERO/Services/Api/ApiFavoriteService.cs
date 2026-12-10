using System.Globalization;
using LIBERO.Contracts.Books;
using LIBERO.Models;
using LIBERO.Services.Data;
using ContractPagedBooks = LIBERO.Contracts.Common.PagedResult<LIBERO.Contracts.Books.BookSummaryDto>;

namespace LIBERO.Services.Api;

/// <summary>
/// Adapter <see cref="IFavoriteService"/> gọi <c>LIBERO.Api</c> (BE-207, CONTRACT_MAPPING #14, #27–#29):
/// kiểm tra trạng thái yêu thích từ <c>GET /api/books/{id}</c> (<see cref="BookDetailDto.IsWishlisted"/>),
/// thêm/bỏ qua <c>POST / DELETE /api/wishlist/{bookId}</c> và liệt kê <c>GET /api/wishlist</c>.
/// Tham số <c>userId</c> của interface UI được bỏ qua vì máy chủ lấy danh tính từ JWT (NFR-06).
/// <para>
/// <see cref="ToggleFavoriteAsync"/> chỉ trả <c>bool</c> (trạng thái sau khi đổi), không báo được lỗi. Khi lỗi, adapter trả trạng thái
/// <b>đã biết gần nhất</b> (từ <see cref="IsFavoriteAsync"/>, <see cref="GetFavoriteBookIdsAsync"/> hoặc lần đổi trước) để nút không đổi sai;
/// lỗi được báo qua bộ xử lý lỗi chung. Giới hạn: ViewModel vẫn hiện toast "Đã thêm/Đã bỏ…" sau đó vì interface không có kênh báo lỗi
/// (review PR-27; muốn hết phải đổi interface sang <c>ServiceResult&lt;bool&gt;</c>).
/// </para>
/// </summary>
public sealed class ApiFavoriteService(ApiClient api) : IFavoriteService
{
    private const int FetchPageSize = 100;
    private const int MaxPages = 50;

    private readonly ApiClient _api = api ?? throw new ArgumentNullException(nameof(api));

    // Trạng thái yêu thích đã biết gần nhất theo id sách của API; một adapter phục vụ một phiên đăng nhập của ứng dụng.
    private readonly Dictionary<int, bool> _known = new();
    private readonly object _knownLock = new();

    private void Remember(int bookId, bool isFavorite)
    {
        lock (_knownLock) _known[bookId] = isFavorite;
    }

    private bool LastKnown(int bookId)
    {
        lock (_knownLock) return _known.TryGetValue(bookId, out var value) && value;
    }

    public async Task<ServiceResult<bool>> IsFavoriteAsync(string userId, string bookId, CancellationToken cancellationToken = default)
    {
        if (!ApiIds.TryToApi(bookId, out var id))
            return ServiceResult<bool>.Fail("Mã sách không hợp lệ.");

        var result = await _api.GetAsync<BookDetailDto>(
            $"api/books/{id.ToString(CultureInfo.InvariantCulture)}", cancellationToken);
        if (result.IsSuccess)
        {
            var isFavorite = result.Value!.IsWishlisted == true;
            Remember(id, isFavorite);
            return ServiceResult<bool>.Ok(isFavorite);
        }

        if (result.Failure!.Kind == ApiFailureKind.NotFound)
            return ServiceResult<bool>.Ok(false);

        return result.Failure.ToServiceResult<bool>();
    }

    public async Task<bool> ToggleFavoriteAsync(string userId, string bookId, CancellationToken cancellationToken = default)
    {
        if (!ApiIds.TryToApi(bookId, out var id))
            return false;

        var idText = id.ToString(CultureInfo.InvariantCulture);
        var current = await _api.GetAsync<BookDetailDto>($"api/books/{idText}", cancellationToken);
        if (!current.IsSuccess)
            return LastKnown(id); // không biết trạng thái hiện tại: giữ trạng thái đã biết, không gửi POST/DELETE

        var isCurrentlyFavorite = current.Value!.IsWishlisted == true;
        bool after;
        if (isCurrentlyFavorite)
        {
            var removed = await _api.DeleteAsync($"api/wishlist/{idText}", cancellationToken);
            after = !removed.IsSuccess;
        }
        else
        {
            var added = await _api.PostAsync($"api/wishlist/{idText}", body: null, cancellationToken);
            after = added.IsSuccess;
        }

        Remember(id, after);
        return after;
    }

    public async Task<ServiceResult<IReadOnlyList<string>>> GetFavoriteBookIdsAsync(string userId, CancellationToken cancellationToken = default)
    {
        var collected = new List<string>();
        var received = 0;
        var seen = new HashSet<int>();

        for (var page = 1; page <= MaxPages; page++)
        {
            var result = await _api.GetAsync<ContractPagedBooks>(
                $"api/wishlist?page={page}&pageSize={FetchPageSize}", cancellationToken);
            if (!result.IsSuccess)
                return result.Failure!.ToServiceResult<IReadOnlyList<string>>();

            var batch = result.Value!;
            received += batch.Items.Count;
            foreach (var item in batch.Items)
            {
                if (seen.Add(item.BookId))
                {
                    collected.Add(ApiIds.ToUi(item.BookId));
                    Remember(item.BookId, true);
                }
            }

            if (batch.Items.Count == 0 || received >= batch.TotalCount)
                return ServiceResult<IReadOnlyList<string>>.Ok(collected);
        }

        return ServiceResult<IReadOnlyList<string>>.Fail(
            $"Danh sách sách yêu thích quá dài (hơn {MaxPages * FetchPageSize} cuốn).");
    }
}
