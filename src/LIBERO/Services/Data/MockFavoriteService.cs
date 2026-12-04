using LIBERO.Models;
using LIBERO.Data.Mock;

namespace LIBERO.Services.Data;

public sealed class MockFavoriteService : IFavoriteService
{
    private static readonly TimeSpan Latency = TimeSpan.FromMilliseconds(100);

    public async Task<ServiceResult<bool>> IsFavoriteAsync(string userId, string bookId, CancellationToken cancellationToken = default)
    {
        await Task.Delay(Latency, cancellationToken);
        return ServiceResult<bool>.Ok(MockDataSeed.Favorites.Contains((userId, bookId)));
    }

    public async Task<bool> ToggleFavoriteAsync(string userId, string bookId, CancellationToken cancellationToken = default)
    {
        await Task.Delay(Latency, cancellationToken);
        var key = (userId, bookId);
        if (!MockDataSeed.Favorites.Remove(key))
        {
            MockDataSeed.Favorites.Add(key);
            return true;
        }

        return false;
    }

    public async Task<ServiceResult<IReadOnlyList<string>>> GetFavoriteBookIdsAsync(string userId, CancellationToken cancellationToken = default)
    {
        await Task.Delay(Latency, cancellationToken);
        return ServiceResult<IReadOnlyList<string>>.Ok(MockDataSeed.Favorites.Where(f => f.UserId == userId).Select(f => f.BookId).ToList());
    }
}
