using LIBERO.Data.Mock;
using LIBERO.Helpers;
using LIBERO.Models;

namespace LIBERO.Services.Data;

public sealed class MockUserService : IUserService
{
    private static readonly TimeSpan Latency = TimeSpan.FromMilliseconds(150);

    public async Task<PagedResult<LibraryUser>> GetUsersAsync(UserQuery query, CancellationToken cancellationToken = default)
    {
        await Task.Delay(Latency, cancellationToken);

        var filtered = MockDataSeed.Users
            .Where(u => TextSearch.MatchesAny(query.Keyword, u.Id, u.FullName, u.Email))
            .Where(u => query.Role == null || u.Role == query.Role)
            .Where(u => query.Status == null || u.Status == query.Status)
            .ToList();

        var pageSize = Math.Max(1, query.PageSize);
        var pageCount = Math.Max(1, (int)Math.Ceiling(filtered.Count / (double)pageSize));
        var page = Math.Clamp(query.Page, 1, pageCount);
        var items = filtered.Skip((page - 1) * pageSize).Take(pageSize).ToList();

        return new PagedResult<LibraryUser>(items, filtered.Count, page, pageSize);
    }

    public async Task<UserSummary> GetSummaryAsync(CancellationToken cancellationToken = default)
    {
        await Task.Delay(Latency, cancellationToken);
        var users = MockDataSeed.Users;
        return new UserSummary(users.Count, users.Count(u => !u.IsActive));
    }
}
