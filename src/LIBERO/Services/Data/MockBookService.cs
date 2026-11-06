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

    public async Task<Book?> GetBookByCodeAsync(string code, CancellationToken cancellationToken = default)
    {
        await Task.Delay(Latency, cancellationToken);
        var normalized = NormalizeCode(code);
        if (normalized.Length == 0)
        {
            return null;
        }

        return MockDataSeed.Books.FirstOrDefault(
            b => string.Equals(b.Id, normalized, StringComparison.OrdinalIgnoreCase) || NormalizeCode(b.Isbn) == normalized);
    }

    public async Task<IReadOnlyList<Book>> GetLowStockBooksAsync(int maxAvailable, CancellationToken cancellationToken = default)
    {
        await Task.Delay(Latency, cancellationToken);
        return MockDataSeed.Books
            .Where(b => b.AvailableCopies <= maxAvailable)
            .OrderBy(b => b.AvailableCopies)
            .ThenBy(b => b.Title, StringComparer.CurrentCulture)
            .ToList();
    }

    public async Task<ServiceResult<Book>> AddBookAsync(BookDraft draft, CancellationToken cancellationToken = default)
    {
        await Task.Delay(Latency, cancellationToken);

        var error = ValidateDraft(draft, null) ?? (draft.Copies < 1 ? "Số bản nhập phải từ 1 trở lên." : null);
        if (error != null)
        {
            return ServiceResult<Book>.Fail(error);
        }

        var nextNumber = MockDataSeed.Books
            .Select(b => int.TryParse(b.Id.AsSpan(1), out var n) ? n : 0)
            .DefaultIfEmpty(0)
            .Max() + 1;

        var book = new Book
        {
            Id = $"B{nextNumber:000}",
            Title = draft.Title.Trim(),
            Author = draft.Author.Trim(),
            Isbn = draft.Isbn.Trim(),
            Category = draft.Category.Trim(),
            Publisher = draft.Publisher.Trim(),
            Year = draft.Year,
            TotalCopies = draft.Copies,
            AvailableCopies = draft.Copies,
            Shelf = draft.Shelf.Trim(),
            CallNumber = draft.CallNumber.Trim(),
            Rating = 0,
            Price = draft.Price,
            Description = draft.Description.Trim(),
            CoverStyle = BookCoverStyle.Generic,
            CoverImagePath = string.IsNullOrWhiteSpace(draft.CoverImagePath) ? null : draft.CoverImagePath
        };

        MockDataSeed.Books.Add(book);
        return ServiceResult<Book>.Ok(book, $"Đã thêm sách mới “{book.Title}” với {book.TotalCopies} bản sao.");
    }

    public async Task<ServiceResult<Book>> UpdateBookAsync(string bookId, BookDraft draft, CancellationToken cancellationToken = default)
    {
        await Task.Delay(Latency, cancellationToken);

        var book = MockDataSeed.Books.FirstOrDefault(b => b.Id == bookId);
        if (book == null)
        {
            return ServiceResult<Book>.Fail("Không tìm thấy sách cần sửa.");
        }

        var error = ValidateDraft(draft, bookId) ?? (draft.Copies < 0 ? "Số bản nhập thêm không được âm." : null);
        if (error != null)
        {
            return ServiceResult<Book>.Fail(error);
        }

        book.Title = draft.Title.Trim();
        book.Author = draft.Author.Trim();
        book.Isbn = draft.Isbn.Trim();
        book.Category = draft.Category.Trim();
        book.Publisher = draft.Publisher.Trim();
        book.Year = draft.Year;
        book.Price = draft.Price;
        book.CallNumber = draft.CallNumber.Trim();
        book.Shelf = draft.Shelf.Trim();
        book.Description = draft.Description.Trim();
        if (!string.IsNullOrWhiteSpace(draft.CoverImagePath))
        {
            book.CoverImagePath = draft.CoverImagePath;
        }

        // BR-08/09: nhập thêm bản thì tổng và khả dụng cùng tăng
        book.TotalCopies += draft.Copies;
        book.AvailableCopies += draft.Copies;

        return ServiceResult<Book>.Ok(book, $"Đã cập nhật “{book.Title}”.");
    }

    public async Task<ServiceResult<Book>> AddCopiesAsync(string bookId, int copies, CancellationToken cancellationToken = default)
    {
        await Task.Delay(Latency, cancellationToken);

        var book = MockDataSeed.Books.FirstOrDefault(b => b.Id == bookId);
        if (book == null)
        {
            return ServiceResult<Book>.Fail("Không tìm thấy sách.");
        }

        if (copies < 1)
        {
            return ServiceResult<Book>.Fail("Số bản nhập phải từ 1 trở lên.");
        }

        book.TotalCopies += copies;
        book.AvailableCopies += copies;
        return ServiceResult<Book>.Ok(book, $"Đã thêm {copies} bản sao cho “{book.Title}”.");
    }

    private static string NormalizeCode(string? code)
        => (code ?? string.Empty).Replace("-", string.Empty).Replace(" ", string.Empty).Trim().ToUpperInvariant();

    /// <summary>Kiểm tra bắt buộc và trùng ISBN (bỏ qua chính sách đang sửa). Trả về lý do lỗi hoặc null.</summary>
    private static string? ValidateDraft(BookDraft draft, string? editingBookId)
    {
        if (string.IsNullOrWhiteSpace(draft.Title)) return "Nhập tên sách.";
        if (string.IsNullOrWhiteSpace(draft.Author)) return "Nhập tác giả.";
        if (string.IsNullOrWhiteSpace(draft.Isbn)) return "Nhập ISBN.";
        if (string.IsNullOrWhiteSpace(draft.Category)) return "Chọn hoặc nhập thể loại.";
        if (draft.Price < 0) return "Giá sách không được âm.";

        var isbn = NormalizeCode(draft.Isbn);
        var duplicate = MockDataSeed.Books.Any(b => b.Id != editingBookId && NormalizeCode(b.Isbn) == isbn);
        return duplicate ? "ISBN đã tồn tại. Hãy dùng “Tra cứu” để nhập thêm bản sao." : null;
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
