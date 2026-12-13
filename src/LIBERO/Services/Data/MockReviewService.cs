using LIBERO.Contracts.Common;
using LIBERO.Data.Mock;
using LIBERO.Models;
using UiPagedReviews = LIBERO.Models.PagedResult<LIBERO.Models.BookReview>;

namespace LIBERO.Services.Data;

/// <summary>Bản mock đánh giá sách trong bộ nhớ (mô phỏng BR-10, BR-24, mới nhất trước).</summary>
public sealed class MockReviewService : IReviewService
{
    private readonly List<BookReview> _reviews =
    [
        new BookReview
        {
            Id = "RV-1",
            BookId = "B001",
            ReaderName = "Nguyễn Văn An",
            Rating = 5,
            Comment = "Sách trình bày rõ ràng, nhiều bài tập thuật toán rất thực tế.",
            CreatedAt = new DateTime(2026, 12, 8, 9, 30, 0, DateTimeKind.Local)
        },
        new BookReview
        {
            Id = "RV-2",
            BookId = "B002",
            ReaderName = "Trần Minh Khoa",
            Rating = 5,
            Comment = "Rất đáng đọc để rèn thói quen viết code sạch và dễ bảo trì.",
            CreatedAt = new DateTime(2026, 12, 7, 14, 15, 0, DateTimeKind.Local)
        }
    ];

    private readonly HashSet<(string UserId, string BookId)> _reviewedByUser = [];
    private int _nextId = 3;

    public async Task<ServiceResult<UiPagedReviews>> GetReviewsAsync(
        string bookId,
        int page = 1,
        int pageSize = 20,
        CancellationToken cancellationToken = default)
    {
        await Task.Delay(80, cancellationToken);
        var book = MockDataSeed.Books.FirstOrDefault(b => b.Id == bookId);
        if (book is null)
            return ServiceResult<UiPagedReviews>.Fail("Không tìm thấy đầu sách.");

        var ordered = _reviews
            .Where(r => string.Equals(r.BookId, book.Id, StringComparison.Ordinal))
            .OrderByDescending(r => r.CreatedAt)
            .ThenByDescending(r => r.Id, StringComparer.Ordinal)
            .ToList();

        var p = Math.Max(1, page);
        var ps = Math.Max(1, pageSize);
        var slice = ordered.Skip((p - 1) * ps).Take(ps).ToList();
        return ServiceResult<UiPagedReviews>.Ok(new UiPagedReviews(slice, ordered.Count, p, ps));
    }

    public async Task<ServiceResult<BookReview>> SubmitReviewAsync(
        string bookId,
        int rating,
        string comment,
        CancellationToken cancellationToken = default)
    {
        await Task.Delay(100, cancellationToken);
        var book = MockDataSeed.Books.FirstOrDefault(b => b.Id == bookId);
        if (book is null)
            return ServiceResult<BookReview>.Fail("Không tìm thấy đầu sách.");

        if (rating is < ValidationLimits.RatingMin or > ValidationLimits.RatingMax)
            return new(false, null, $"Số sao phải từ {ValidationLimits.RatingMin} đến {ValidationLimits.RatingMax}.") { ErrorCode = ApiErrorCodes.ValidationFailed };

        var text = comment?.Trim() ?? string.Empty;
        if (text.Length == 0)
            return new(false, null, "Nhập nhận xét về cuốn sách.") { ErrorCode = ApiErrorCodes.ValidationFailed };
        if (text.Length > ValidationLimits.ReviewCommentMaxLength)
            return new(false, null, $"Nhận xét tối đa {ValidationLimits.ReviewCommentMaxLength} ký tự.") { ErrorCode = ApiErrorCodes.ValidationFailed };

        var item = new BookReview
        {
            Id = $"RV-{_nextId++}",
            BookId = book.Id,
            ReaderName = "Độc giả",
            Rating = rating,
            Comment = text,
            CreatedAt = DateTime.Now
        };
        _reviews.Add(item);

        var bookReviews = _reviews.Where(r => r.BookId == book.Id).ToList();
        book.Rating = Math.Round(bookReviews.Average(r => r.Rating), 2);
        return ServiceResult<BookReview>.Ok(item, "Đã gửi đánh giá.");
    }

    public Task<ServiceResult<bool>> CanReviewAsync(
        string userId,
        string bookId,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(userId) || string.IsNullOrWhiteSpace(bookId))
            return Task.FromResult(ServiceResult<bool>.Ok(false));

        if (_reviewedByUser.Contains((userId, bookId)))
            return Task.FromResult(ServiceResult<bool>.Ok(false));

        var bookCopyBarcodes = MockDataSeed.Books.FirstOrDefault(b => b.Id == bookId)?.Copies.Select(c => c.Barcode).ToHashSet(StringComparer.Ordinal);
        if (bookCopyBarcodes is null || bookCopyBarcodes.Count == 0)
            return Task.FromResult(ServiceResult<bool>.Ok(false));

        var hasReturned = MockDataSeed.Loans.Any(l =>
            string.Equals(l.BorrowerId, userId, StringComparison.Ordinal)
            && l.Status == LoanStatus.Returned
            && bookCopyBarcodes.Contains(l.CopyBarcode));

        return Task.FromResult(ServiceResult<bool>.Ok(hasReturned));
    }

    /// <summary>Dùng nội bộ khi submit với UserId ở bản mock để khóa gửi trùng lần 2.</summary>
    internal async Task<ServiceResult<BookReview>> SubmitForUserAsync(
        string userId, string readerName, string bookId, int rating, string comment, CancellationToken cancellationToken = default)
    {
        await Task.Delay(100, cancellationToken);
        var canRes = await CanReviewAsync(userId, bookId, cancellationToken);
        if (!canRes.Success || !canRes.Value)
            return new(false, null, "Bạn cần mượn và trả thành công cuốn sách này trước khi đánh giá.") { ErrorCode = ApiErrorCodes.ReviewNotAllowed };

        if (rating is < ValidationLimits.RatingMin or > ValidationLimits.RatingMax)
            return new(false, null, $"Số sao phải từ {ValidationLimits.RatingMin} đến {ValidationLimits.RatingMax}.") { ErrorCode = ApiErrorCodes.ValidationFailed };

        var text = comment?.Trim() ?? string.Empty;
        if (text.Length == 0 || text.Length > ValidationLimits.ReviewCommentMaxLength)
            return new(false, null, "Nhận xét không hợp lệ.") { ErrorCode = ApiErrorCodes.ValidationFailed };

        var book = MockDataSeed.Books.FirstOrDefault(b => b.Id == bookId);
        if (book is null)
            return ServiceResult<BookReview>.Fail("Không tìm thấy đầu sách.");

        var item = new BookReview
        {
            Id = $"RV-{_nextId++}",
            BookId = book.Id,
            ReaderName = string.IsNullOrWhiteSpace(readerName) ? "Độc giả" : readerName,
            Rating = rating,
            Comment = text,
            CreatedAt = DateTime.Now
        };
        _reviews.Add(item);
        _reviewedByUser.Add((userId, bookId));

        var bookReviews = _reviews.Where(r => r.BookId == book.Id).ToList();
        book.Rating = Math.Round(bookReviews.Average(r => r.Rating), 2);
        return ServiceResult<BookReview>.Ok(item, "Đã gửi đánh giá.");
    }
}
