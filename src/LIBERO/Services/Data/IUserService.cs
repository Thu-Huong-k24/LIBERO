using LIBERO.Models;

namespace LIBERO.Services.Data;

public interface IUserService
{
    Task<PagedResult<LibraryUser>> GetUsersAsync(UserQuery query, CancellationToken cancellationToken = default);

    Task<UserSummary> GetSummaryAsync(CancellationToken cancellationToken = default);
}
