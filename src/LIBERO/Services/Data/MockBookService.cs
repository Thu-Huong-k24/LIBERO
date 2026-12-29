using System.IO;
using LIBERO.Data.Mock;
using LIBERO.Helpers;
using LIBERO.Models;
using ValidationLimits = LIBERO.Contracts.Common.ValidationLimits;

namespace LIBERO.Services.Data;

/// <summary>Bản mock của IBookService: lọc/phân trang trong bộ nhớ, có độ trễ ngắn để mô phỏng gọi mạng.</summary>
public sealed class MockBookService : IBookService
{
    private static readonly TimeSpan Latency = TimeSpan.FromMilliseconds(150);

    public async Task<ServiceResult<PagedResult<Book>>> GetBooksAsync(BookQuery query, CancellationToken cancellationToken = default)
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

        return ServiceResult<PagedResult<Book>>.Ok(new PagedResult<Book>(items, filtered.Count, page, pageSize));
    }

    public async Task<ServiceResult<Book?>> GetBookAsync(string id, CancellationToken cancellationToken = default)
    {
        await Task.Delay(Latency, cancellationToken);
        return ServiceResult<Book?>.Ok(MockDataSeed.Books.FirstOrDefault(b => b.Id == id));
    }

    public async Task<ServiceResult<IReadOnlyList<string>>> GetCategoriesAsync(CancellationToken cancellationToken = default)
    {
        await Task.Delay(Latency, cancellationToken);
        return ServiceResult<IReadOnlyList<string>>.Ok(MockDataSeed.Books.Select(b => b.Category).Distinct().OrderBy(c => c, StringComparer.CurrentCulture).ToList());
    }

    public async Task<ServiceResult<Book?>> GetBookByCodeAsync(string code, CancellationToken cancellationToken = default)
    {
        await Task.Delay(Latency, cancellationToken);
        var normalized = NormalizeCode(code);
        if (normalized.Length == 0)
        {
            return ServiceResult<Book?>.Ok(null);
        }

        return ServiceResult<Book?>.Ok(MockDataSeed.Books.FirstOrDefault(
            b => string.Equals(b.Id, normalized, StringComparison.OrdinalIgnoreCase) || NormalizeCode(b.Isbn) == normalized));
    }

    public async Task<ServiceResult<IReadOnlyList<Book>>> GetLowStockBooksAsync(int maxAvailable, CancellationToken cancellationToken = default)
    {
        await Task.Delay(Latency, cancellationToken);
        return ServiceResult<IReadOnlyList<Book>>.Ok(MockDataSeed.Books
            .Where(b => b.AvailableCopies <= maxAvailable)
            .OrderBy(b => b.AvailableCopies)
            .ThenBy(b => b.Title, StringComparer.CurrentCulture)
            .ToList());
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
            Shelf = draft.Shelf.Trim(),
            CallNumber = draft.CallNumber.Trim(),
            Rating = 0,
            Price = draft.Price,
            Description = draft.Description.Trim(),
            CoverStyle = BookCoverStyle.Generic,
            CoverImagePath = string.IsNullOrWhiteSpace(draft.CoverImagePath) ? null : draft.CoverImagePath
        };

        GenerateCopies(book, draft.Copies);
        MockDataSeed.Books.Add(book);
        MockDataSeed.Audit(AuditCategory.Inventory, "Thêm sách mới", book.Id, $"{book.Title}: {book.TotalCopies} bản ({book.Copies[0].Barcode} - {book.Copies[^1].Barcode}).");
        return ServiceResult<Book>.Ok(book, $"Đã thêm sách mới “{book.Title}” với {book.TotalCopies} bản sao ({book.Copies[0].Barcode} - {book.Copies[^1].Barcode}).");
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

        // BR-08/09/19: nhập thêm bản thì sinh thêm bản sao có mã vạch riêng
        GenerateCopies(book, draft.Copies);
        MockDataSeed.Audit(AuditCategory.Inventory, "Sửa thông tin sách", book.Id, draft.Copies > 0 ? $"{book.Title}; nhập thêm {draft.Copies} bản." : book.Title);
        return ServiceResult<Book>.Ok(book, draft.Copies > 0
            ? $"Đã cập nhật “{book.Title}” và nhập thêm {draft.Copies} bản sao."
            : $"Đã cập nhật “{book.Title}”.");
    }

    public async Task<ServiceResult<Book>> UploadCoverAsync(string bookId, string filePath, CancellationToken cancellationToken = default)
    {
        await Task.Delay(Latency, cancellationToken);

        var book = MockDataSeed.Books.FirstOrDefault(b => b.Id == bookId);
        if (book == null)
        {
            return ServiceResult<Book>.Fail("Không tìm thấy sách cần cập nhật ảnh bìa.");
        }

        if (string.IsNullOrWhiteSpace(filePath))
        {
            return ServiceResult<Book>.Fail("Vui lòng chọn tệp ảnh bìa.");
        }

        var ext = Path.GetExtension(filePath).ToLowerInvariant();
        if (ext is not (".jpg" or ".jpeg" or ".png" or ".webp"))
        {
            return ServiceResult<Book>.Fail("Chỉ chấp nhận ảnh định dạng JPG, PNG hoặc WEBP.");
        }

        if (File.Exists(filePath) && new FileInfo(filePath).Length > ValidationLimits.CoverImageMaxBytes)
        {
            return ServiceResult<Book>.Fail("Ảnh vượt quá 5 MB.");
        }

        book.CoverImagePath = filePath.Trim();
        MockDataSeed.Audit(AuditCategory.Inventory, "Cập nhật ảnh bìa", book.Id, book.Title);
        return ServiceResult<Book>.Ok(book, $"Đã cập nhật ảnh bìa cho “{book.Title}”.");
    }

    public Task<ServiceResult<Book>> AddCopiesAsync(string bookId, int copies, string? startBarcode, CancellationToken cancellationToken = default)
        => AddCopiesAsync(bookId, copies, cancellationToken);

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

        var first = book.Copies.Count;
        GenerateCopies(book, copies);
        MockDataSeed.Audit(AuditCategory.Inventory, "Nhập thêm bản sao", book.Id, $"{book.Title}: +{copies} bản ({book.Copies[first].Barcode} - {book.Copies[^1].Barcode}).");
        return ServiceResult<Book>.Ok(book, $"Đã thêm {copies} bản sao cho “{book.Title}” ({book.Copies[first].Barcode} - {book.Copies[^1].Barcode}).");
    }

    /// <summary>BR-19: sinh mã vạch duy nhất, liên tiếp cho từng bản sao mới.</summary>
    private static void GenerateCopies(Book book, int count)
    {
        for (var i = 0; i < count; i++)
        {
            book.Copies.Add(new BookCopy
            {
                Barcode = MockDataSeed.NextBarcode(),
                BookId = book.Id,
                Location = book.Shelf,
                AcquiredDate = MockDataSeed.Now.Date
            });
        }
    }

    public async Task<ServiceResult<IReadOnlyList<BookCopy>>> GetCopiesAsync(string bookId, CancellationToken cancellationToken = default)
    {
        await Task.Delay(Latency, cancellationToken);
        return ServiceResult<IReadOnlyList<BookCopy>>.Ok(MockDataSeed.Books.FirstOrDefault(b => b.Id == bookId)?.Copies.ToList() ?? new List<BookCopy>());
    }

    public async Task<ServiceResult<ScannedCopy?>> FindCopyAsync(string barcode, CancellationToken cancellationToken = default)
    {
        await Task.Delay(Latency, cancellationToken);
        return ServiceResult<ScannedCopy?>.Ok(MockDataSeed.FindCopy(barcode));
    }

    public async Task<ServiceResult<BookCopy>> SetCopyConditionAsync(string barcode, CopyCondition condition, string note, CancellationToken cancellationToken = default)
    {
        await Task.Delay(Latency, cancellationToken);
        var scanned = MockDataSeed.FindCopy(barcode);
        if (scanned == null)
        {
            return ServiceResult<BookCopy>.Fail("Không tìm thấy bản sao với mã vạch này.");
        }

        var copy = scanned.Copy;
        if (copy.Status is CopyStatus.Borrowed or CopyStatus.Reserved)
        {
            return ServiceResult<BookCopy>.Fail(copy.Status == CopyStatus.Borrowed
                ? "Bản sao đang được mượn. Hãy xử lý khi độc giả trả sách."
                : "Bản sao đang giữ cho đơn đặt giữ. Hãy hủy/từ chối đơn trước.");
        }

        if (condition != CopyCondition.Good && string.IsNullOrWhiteSpace(note))
        {
            return ServiceResult<BookCopy>.Fail("Nhập lý do khi ghi nhận bản sao hỏng hoặc mất.");
        }

        copy.Condition = condition;
        copy.Status = condition == CopyCondition.Good ? CopyStatus.Available : CopyStatus.Unavailable;
        copy.Note = note.Trim();
        MockDataSeed.Audit(AuditCategory.Inventory, condition == CopyCondition.Good ? "Khôi phục bản sao" : "Ghi nhận bản sao hỏng/mất", copy.Barcode, $"{scanned.Title}: {condition}. {copy.Note}");
        return ServiceResult<BookCopy>.Ok(copy, condition == CopyCondition.Good ? "Đã đưa bản sao trở lại kho." : "Đã chuyển bản sao sang Không khả dụng.");
    }

    public async Task<ServiceResult<BookCopy>> UpdateCopyAsync(string barcode, string location, string note, CancellationToken cancellationToken = default)
    {
        await Task.Delay(Latency, cancellationToken);
        var scanned = MockDataSeed.FindCopy(barcode);
        if (scanned == null)
        {
            return ServiceResult<BookCopy>.Fail("Không tìm thấy bản sao với mã vạch này.");
        }

        if (string.IsNullOrWhiteSpace(location))
        {
            return ServiceResult<BookCopy>.Fail("Nhập vị trí lưu trữ.");
        }

        scanned.Copy.Location = location.Trim();
        scanned.Copy.Note = note.Trim();
        MockDataSeed.Audit(AuditCategory.Inventory, "Sửa bản sao", barcode, $"Vị trí: {scanned.Copy.Location}");
        return ServiceResult<BookCopy>.Ok(scanned.Copy, "Đã cập nhật bản sao.");
    }

    private static string NormalizeCode(string? code)
        => (code ?? string.Empty).Replace("-", string.Empty).Replace(" ", string.Empty).Trim().ToUpperInvariant();

    /// <summary>Kiểm tra bắt buộc và trùng ISBN (bỏ qua chính sách đang sửa). Trả về lý do lỗi hoặc null.</summary>
    private static string? ValidateDraft(BookDraft draft, string? editingBookId)
    {
        if (string.IsNullOrWhiteSpace(draft.Title)) return "Nhập tên sách.";
        if (string.IsNullOrWhiteSpace(draft.Author)) return "Nhập tác giả.";
        if (string.IsNullOrWhiteSpace(draft.Isbn)) return "Nhập ISBN.";
        if (!FormValidation.IsValidIsbn(draft.Isbn)) return "ISBN phải gồm 10 hoặc 13 chữ số.";
        if (string.IsNullOrWhiteSpace(draft.Category)) return "Chọn hoặc nhập thể loại.";
        if (draft.Price < 0) return "Giá sách không được âm.";

        var isbn = NormalizeCode(draft.Isbn);
        var duplicate = MockDataSeed.Books.Any(b => b.Id != editingBookId && NormalizeCode(b.Isbn) == isbn);
        return duplicate ? "ISBN đã tồn tại. Hãy dùng “Tra cứu” để nhập thêm bản sao." : null;
    }

    public async Task<ServiceResult<IReadOnlyList<Book>>> GetFeaturedBooksAsync(int count, CancellationToken cancellationToken = default)
    {
        await Task.Delay(Latency, cancellationToken);
        return ServiceResult<IReadOnlyList<Book>>.Ok(MockDataSeed.Books
            .Where(b => b.AvailableCopies > 0)
            .OrderByDescending(b => b.Rating)
            .ThenBy(b => b.Title, StringComparer.CurrentCulture)
            .Take(Math.Max(0, count))
            .ToList());
    }

    public async Task<ServiceResult<BookStockSummary>> GetStockSummaryAsync(CancellationToken cancellationToken = default)
    {
        await Task.Delay(Latency, cancellationToken);
        var books = MockDataSeed.Books;
        return ServiceResult<BookStockSummary>.Ok(new BookStockSummary(
            books.Count, books.Sum(b => b.TotalCopies), books.Sum(b => b.AvailableCopies),
            books.Sum(b => b.BorrowedCopies), books.Sum(b => b.ReservedCopies), books.Sum(b => b.UnavailableCopies)));
    }
}
