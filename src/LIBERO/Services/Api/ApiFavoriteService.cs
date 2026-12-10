using System.Globalization;
using LIBERO.Contracts.Books;
using LIBERO.Models;
using LIBERO.Services.Data;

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
        var fetched = await ApiPaging.FetchAllAsync<BookSummaryDto>(
            _api,
            page => $"api/wishlist?page={page}&pageSize={ApiPaging.PageSize}",
            dto => dto.BookId,
            $"Danh sách sách yêu thích quá dài (hơn {ApiPaging.MaxItems} cuốn).",
            cancellationToken);
        if (!fetched.IsSuccess)
            return fetched.Failure!.ToServiceResult<IReadOnlyList<string>>();

        foreach (var item in fetched.Value!)
            Remember(item.BookId, true);
        return ServiceResult<IReadOnlyList<string>>.Ok(fetched.Value!.Select(b => ApiIds.ToUi(b.BookId)).ToList());
    }
}
