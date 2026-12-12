using LIBERO.Models;

namespace LIBERO.Services.Auth;

/// <summary>Giờ mở cửa thư viện (BR-37, D-13).</summary>
public sealed record LibraryHours(TimeSpan OpenTime, TimeSpan CloseTime, IReadOnlyList<int> OpenIsoWeekdays)
{
    public static readonly LibraryHours Default = new(
        new TimeSpan(7, 30, 0),
        new TimeSpan(20, 0, 0),
        [1, 2, 3, 4, 5, 6]);
}

public interface IOpeningHoursService
{
    Task<ServiceResult<LibraryHours>> GetOpeningHoursAsync(CancellationToken cancellationToken = default);
}

