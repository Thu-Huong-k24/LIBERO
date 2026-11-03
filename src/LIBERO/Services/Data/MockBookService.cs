using LIBERO.Data.Mock;
using LIBERO.Helpers;
using LIBERO.Models;

namespace LIBERO.Services.Data;

/// <summary>Bản mock của IBookService: lọc/phân trang trong bộ nhớ, có độ trễ ngắn để mô phỏng gọi mạng.</summary>
public sealed class MockBookService : IBookService
{
    private static readonly TimeSpan Latency = TimeSpan.FromMilliseconds(150);

    public async Task<PagedResult<Book>> GetBooksAsync(BookQuery query, CancellationToken cancellationToken = default)
    {
        await Task.Delay(Latency, cancellationToken);

        var filtered = MockDataSeed.Books
            .Where(b => TextSearch.MatchesAny(query.Keyword, b.Title, b.Author, b.Isbn, b.Isbn.Replace("-", string.Empty), b.CallNumber))
            .Where(b => string.IsNullOrEmpty(query.Category) || b.Category == query.Category)
            .Where(b => query.Status == null || b.StockStatus == query.Status)
            .ToList();

        var pageSize = Math.Max(1, query.PageSize);
        var pageCount = Math.Max(1, (int)Math.Ceiling(filtered.Count / (double)pageSize));
        var page = Math.Clamp(query.Page, 1, pageCount);
        var items = filtered.Skip((page - 1) * pageSize).Take(pageSize).ToList();

        return new PagedResult<Book>(items, filtered.Count, page, pageSize);
    }

    public async Task<Book?> GetBookAsync(string id, CancellationToken cancellationToken = default)
    {
        await Task.Delay(Latency, cancellationToken);
        return MockDataSeed.Books.FirstOrDefault(b => b.Id == id);
    }

    public async Task<IReadOnlyList<string>> GetCategoriesAsync(CancellationToken cancellationToken = default)
    {
        await Task.Delay(Latency, cancellationToken);
        return MockDataSeed.Books.Select(b => b.Category).Distinct().OrderBy(c => c, StringComparer.CurrentCulture).ToList();
    }

    public async Task<IReadOnlyList<Book>> GetFeaturedBooksAsync(int count, CancellationToken cancellationToken = default)
    {
        await Task.Delay(Latency, cancellationToken);
        return MockDataSeed.Books
            .Where(b => b.AvailableCopies > 0)
            .OrderByDescending(b => b.Rating)
            .ThenBy(b => b.Title, StringComparer.CurrentCulture)
            .Take(Math.Max(0, count))
            .ToList();
    }

    public async Task<BookStockSummary> GetStockSummaryAsync(CancellationToken cancellationToken = default)
    {
        await Task.Delay(Latency, cancellationToken);
        var books = MockDataSeed.Books;
        return new BookStockSummary(books.Count, books.Sum(b => b.TotalCopies), books.Sum(b => b.AvailableCopies));
    }
}
