using LIBERO.Contracts.Common;
using LIBERO.Models;
using LIBERO.Services.Auth;

namespace LIBERO.Services.Api;

/// <summary>
/// Đọc giờ mở cửa thư viện công khai từ <c>GET /api/public/opening-hours</c> (BE-110, CONTRACT_MAPPING #49, BR-37, D-13).
/// </summary>
public sealed class ApiOpeningHoursService(ApiClient api) : IOpeningHoursService
{
    public const string InvalidResponseMessage = "Máy chủ trả về giờ mở cửa không hợp lệ.";

    public async Task<ServiceResult<LibraryHours>> GetOpeningHoursAsync(CancellationToken cancellationToken = default)
    {
        var result = await api.GetAsync<LibraryHoursDto>("api/public/opening-hours", cancellationToken);
        if (!result.IsSuccess)
            return result.Failure!.ToServiceResult<LibraryHours>();

        var dto = result.Value;
        if (dto is null || dto.OpenIsoWeekdays is null || dto.OpenIsoWeekdays.Count == 0)
            return ServiceResult<LibraryHours>.Fail(InvalidResponseMessage);

        var open = dto.OpenTime.ToTimeSpan();
        var close = dto.CloseTime.ToTimeSpan();
        var weekdays = dto.OpenIsoWeekdays.Distinct().Where(d => d is >= 1 and <= 7).Order().ToArray();
        if (close <= open || weekdays.Length == 0)
            return ServiceResult<LibraryHours>.Fail(InvalidResponseMessage);

        return ServiceResult<LibraryHours>.Ok(new LibraryHours(open, close, weekdays));
    }
}

