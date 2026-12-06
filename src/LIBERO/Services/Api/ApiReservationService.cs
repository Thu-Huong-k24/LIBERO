using LIBERO.Contracts.Common;
using LIBERO.Contracts.Reservations;
using LIBERO.Helpers;
using LIBERO.Models;
using LIBERO.Services.Data;
using ContractStatus = LIBERO.Contracts.Reservations.ReservationStatus;
using UiStatus = LIBERO.Models.ReservationStatus;

namespace LIBERO.Services.Api;

/// <summary>
/// Nối <see cref="IReservationService"/> với <c>/api/reservations</c> (FE-301, CONTRACT_MAPPING #21–#26).
/// </summary>
public sealed class ApiReservationService(ApiClient api) : IReservationService
{
    private const int FetchPageSize = 100;
    private const int MaxPages = 50;
    private static readonly ContractStatus[] ActiveStatuses = [ContractStatus.Pending, ContractStatus.Confirmed];

    public async Task<ServiceResult<IReadOnlyList<Reservation>>> GetReservationsAsync(
        string userId, ReservationQuery query, CancellationToken cancellationToken = default)
    {
        var fetched = await FetchAllAsync("api/reservations/mine", cancellationToken);
        if (!fetched.IsSuccess)
            return fetched.Failure!.ToServiceResult<IReadOnlyList<Reservation>>();

        var items = fetched.Value!
            .Where(d => MatchesKeyword(d, query.Keyword, includeReader: false))
            .OrderByDescending(d => d.ReservedAt)
            .Select(Map)
            .ToList();

        return ServiceResult<IReadOnlyList<Reservation>>.Ok(items);
    }

    public async Task<ServiceResult<Reservation?>> GetActiveReservationAsync(
        string userId, string bookId, CancellationToken cancellationToken = default)
    {
        if (!ApiIds.TryToApi(bookId, out var apiBookId))
            return ServiceResult<Reservation?>.Fail("Mã sách không hợp lệ.");

        // Chỉ tải đơn đang mở (lọc phía máy chủ) thay vì cả lịch sử; dừng ở đơn đầu tiên khớp sách.
        foreach (var status in ActiveStatuses)
        {
            var fetched = await FetchAllAsync("api/reservations/mine", cancellationToken, status);
            if (!fetched.IsSuccess)
                return fetched.Failure!.ToServiceResult<Reservation?>();

            var active = fetched.Value!.FirstOrDefault(d => d.BookId == apiBookId && d.Status == status);
            if (active is not null)
                return ServiceResult<Reservation?>.Ok(Map(active));
        }

        return ServiceResult<Reservation?>.Ok(null);
    }

    public async Task<ServiceResult<IReadOnlyList<Reservation>>> GetAllReservationsAsync(
        ReservationQuery query, CancellationToken cancellationToken = default)
    {
        var fetched = await FetchAllAsync("api/reservations", cancellationToken);
        if (!fetched.IsSuccess)
            return fetched.Failure!.ToServiceResult<IReadOnlyList<Reservation>>();

        var items = fetched.Value!
            .Where(d => MatchesKeyword(d, query.Keyword, includeReader: true))
            .OrderBy(d => d.Status == ContractStatus.Pending ? 0 : 1)
            .ThenByDescending(d => d.ReservedAt)
            .Select(Map)
            .ToList();

        return ServiceResult<IReadOnlyList<Reservation>>.Ok(items);
    }

    public async Task<ServiceResult<Reservation>> ReserveAsync(
        string userId, string bookId, CancellationToken cancellationToken = default)
    {
        if (!ApiIds.TryToApi(bookId, out var apiBookId))
            return ServiceResult<Reservation>.Fail("Mã sách không hợp lệ.");

        // Danh tính lấy từ JWT (NFR-06), bỏ qua tham số userId của interface UI.
        var result = await api.PostAsync<ReservationDto>(
            "api/reservations", new CreateReservationRequest { BookId = apiBookId }, cancellationToken);

        return result.IsSuccess
            ? ServiceResult<Reservation>.Ok(Map(result.Value!), $"Đặt giữ thành công (mã {result.Value!.ReservationCode}).")
            : result.Failure!.ToServiceResult<Reservation>();
    }

    public async Task<ServiceResult> CancelAsync(string reservationId, CancellationToken cancellationToken = default)
    {
        if (!ApiIds.TryToApi(reservationId, out var id))
            return ServiceResult.Fail("Mã đơn đặt giữ không hợp lệ.");

        var result = await api.DeleteAsync<ReservationDto>($"api/reservations/{id}/cancel", cancellationToken);
        return result.IsSuccess
            ? ServiceResult.Ok("Hủy đặt giữ thành công.")
            : result.Failure!.ToServiceResult();
    }

    public async Task<ServiceResult> ConfirmAsync(string reservationId, CancellationToken cancellationToken = default)
    {
        if (!ApiIds.TryToApi(reservationId, out var id))
            return ServiceResult.Fail("Mã đơn đặt giữ không hợp lệ.");

        var result = await api.PutAsync<ReservationDto>($"api/reservations/{id}/confirm", null, cancellationToken);
        return result.IsSuccess
            ? ServiceResult.Ok($"Đã xác nhận đơn {result.Value!.ReservationCode}.")
            : result.Failure!.ToServiceResult();
    }

    public async Task<ServiceResult> RejectAsync(string reservationId, CancellationToken cancellationToken = default)
    {
        if (!ApiIds.TryToApi(reservationId, out var id))
            return ServiceResult.Fail("Mã đơn đặt giữ không hợp lệ.");

        var result = await api.PutAsync<ReservationDto>($"api/reservations/{id}/reject", null, cancellationToken);
        return result.IsSuccess
            ? ServiceResult.Ok($"Đã từ chối đơn {result.Value!.ReservationCode}, sách trả về kho.")
            : result.Failure!.ToServiceResult();
    }

    private async Task<ApiResult<List<ReservationDto>>> FetchAllAsync(
        string basePath, CancellationToken ct, ContractStatus? status = null)
    {
        var statusQuery = status is { } st ? $"&status={st}" : string.Empty;
        var collected = new List<ReservationDto>();
        var received = 0;
        var seen = new HashSet<int>(); // phân trang theo offset: đơn mới giữa hai lần gọi làm dòng trôi sang trang sau → loại trùng
        for (var page = 1; page <= MaxPages; page++)
        {
            var result = await api.GetAsync<LIBERO.Contracts.Common.PagedResult<ReservationDto>>(
                $"{basePath}?page={page}&pageSize={FetchPageSize}{statusQuery}", ct);
            if (!result.IsSuccess)
                return ApiResult<List<ReservationDto>>.Fail(result.Failure!);

            var batch = result.Value!;
            received += batch.Items.Count;
            foreach (var item in batch.Items)
            {
                if (seen.Add(item.ReservationId))
                    collected.Add(item);
            }

            if (batch.Items.Count == 0 || received >= batch.TotalCount)
                return ApiResult<List<ReservationDto>>.Ok(collected);
        }

        // Còn dữ liệu ngoài giới hạn trang: báo lỗi thay vì trả danh sách cụt như thể đã đủ.
        return ApiResult<List<ReservationDto>>.Fail(new ApiFailure(
            ApiFailureKind.Unexpected, 0,
            $"Danh sách đặt giữ quá dài (hơn {MaxPages * FetchPageSize} đơn). Vui lòng lọc theo từ khóa hoặc liên hệ quản trị."));
    }

    private static bool MatchesKeyword(ReservationDto dto, string? keyword, bool includeReader)
    {
        var idText = ApiIds.ToUi(dto.ReservationId);
        return includeReader
            ? TextSearch.MatchesAny(keyword, dto.ReservationCode, idText, dto.BookTitle, dto.CopyBarcode, dto.ReaderName, dto.ReaderUserCode)
            : TextSearch.MatchesAny(keyword, dto.ReservationCode, idText, dto.BookTitle, dto.CopyBarcode);
    }

    private static Reservation Map(ReservationDto dto) => new()
    {
        Id = ApiIds.ToUi(dto.ReservationId),
        UserId = dto.ReaderUserCode,
        UserName = dto.ReaderName,
        CopyBarcode = dto.CopyBarcode ?? string.Empty,
        RequestedAt = dto.ReservedAt.LocalDateTime,
        ExpiresAt = dto.ExpirationDate.LocalDateTime,
        Status = MapStatus(dto.Status),
        Book = new Book
        {
            Id = ApiIds.ToUi(dto.BookId),
            Title = dto.BookTitle,
            Author = string.Empty,
            Isbn = string.Empty,
            Category = string.Empty,
            CoverImagePath = dto.CoverImageUrl
        }
    };

    private static UiStatus MapStatus(ContractStatus status) => status switch
    {
        ContractStatus.Pending => UiStatus.Pending,
        ContractStatus.Confirmed => UiStatus.Confirmed,
        ContractStatus.Completed => UiStatus.Completed,
        ContractStatus.Cancelled => UiStatus.Cancelled,
        ContractStatus.Rejected => UiStatus.Rejected,
        ContractStatus.Expired => UiStatus.Expired,
        _ => throw new ArgumentOutOfRangeException(nameof(status), status, null)
    };
}

