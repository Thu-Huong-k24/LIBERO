using LIBERO.Api.Data;
using LIBERO.Api.Data.Entities;
using LIBERO.Api.Middleware;
using LIBERO.Api.Persistence;
using LIBERO.Contracts.Common;
using LIBERO.Contracts.Loans;
using LIBERO.Contracts.Reviews;
using LIBERO.Contracts.Users;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace LIBERO.Api.Catalog;

public interface IBookReviewService
{
    /// <summary>CONTRACT_MAPPING #30: danh sách đánh giá theo đầu sách (mới nhất trước), có phân trang.</summary>
    Task<PagedResult<ReviewDto>> GetReviewsAsync(int bookId, PagedQuery query, UserRole callerRole, CancellationToken ct = default);

    /// <summary>
    /// CONTRACT_MAPPING #31, UC-09, BR-10, BR-24: độc giả đã mượn và trả thành công cuốn sách mới được đánh giá một lần;
    /// cập nhật lại <c>RatingAverage</c> của đầu sách trong cùng transaction.
    /// </summary>
    Task<ReviewDto> CreateReviewAsync(int bookId, int readerId, CreateReviewRequest request, CancellationToken ct = default);
}

public sealed class BookReviewService(LiberoDbContext db, TimeProvider time) : IBookReviewService
{
    private const string DuplicateReviewConstraint = "uq_reviews_user_book";

    public async Task<PagedResult<ReviewDto>> GetReviewsAsync(
        int bookId, PagedQuery query, UserRole callerRole, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(query);
        ValidatePaging(query);

        if (bookId <= 0)
            throw ApiException.NotFound("Không tìm thấy đầu sách.");

        var dbBookId = IdConversion.ToDb(bookId);
        var includeInactive = callerRole != UserRole.Reader;
        var bookExists = await db.Books.AsNoTracking()
            .AnyAsync(b => b.BookId == dbBookId && (includeInactive || b.IsActive), ct);
        if (!bookExists)
            throw ApiException.NotFound("Không tìm thấy đầu sách.");

        var baseQuery =
            from r in db.Reviews.AsNoTracking()
            join u in db.Users.AsNoTracking() on r.UserId equals u.UserId
            where r.BookId == dbBookId
            select new
            {
                r.ReviewId,
                r.BookId,
                ReaderName = u.FullName,
                r.Rating,
                r.Comment,
                r.CreatedAt
            };

        var totalCount = await baseQuery.CountAsync(ct);
        if (!Paging.TryGetOffset(query.Page, query.PageSize, totalCount, out var offset))
            return Paging.Empty<ReviewDto>(query.Page, query.PageSize, totalCount);

        var rows = await baseQuery
            .OrderByDescending(r => r.CreatedAt)
            .ThenByDescending(r => r.ReviewId)
            .Skip(offset)
            .Take(query.PageSize)
            .ToListAsync(ct);

        var items = rows.Select(r => new ReviewDto
        {
            ReviewId = IdConversion.ToContract(r.ReviewId),
            BookId = bookId,
            ReaderName = r.ReaderName,
            Rating = r.Rating,
            Comment = r.Comment,
            CreatedAt = r.CreatedAt.ToUniversalTime()
        }).ToList();

        return Paging.Of<ReviewDto>(items, query.Page, query.PageSize, totalCount);
    }

    public async Task<ReviewDto> CreateReviewAsync(
        int bookId, int readerId, CreateReviewRequest request, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        var (rating, comment) = ValidateCreateRequest(request);

        if (bookId <= 0)
            throw ApiException.NotFound("Không tìm thấy đầu sách.");

        var dbBookId = IdConversion.ToDb(bookId);
        var dbUserId = IdConversion.ToDb(readerId);

        await using var tx = await db.Database.BeginTransactionAsync(ct);

        // Khóa dòng books để tuần tự hóa tính lại RatingAverage khi nhiều độc giả gửi đánh giá cùng lúc (BR-24).
        var book = (await db.LockBooksAsync([dbBookId], ct)).SingleOrDefault();
        if (book is null || !book.IsActive)
            throw ApiException.NotFound("Không tìm thấy đầu sách.");

        var hasReturnedLoan = await db.Loans.AsNoTracking()
            .AnyAsync(l => l.UserId == dbUserId
                && l.Status == LoanStatus.Returned
                && l.BookCopy!.BookId == dbBookId, ct);
        if (!hasReturnedLoan)
            throw ApiException.Conflict(
                ApiErrorCodes.ReviewNotAllowed,
                "Bạn cần mượn và trả thành công cuốn sách này trước khi đánh giá.");

        var alreadyReviewed = await db.Reviews.AsNoTracking()
            .AnyAsync(r => r.UserId == dbUserId && r.BookId == dbBookId, ct);
        if (alreadyReviewed)
            throw ApiException.Conflict(
                ApiErrorCodes.ReviewNotAllowed,
                "Bạn đã đánh giá cuốn sách này rồi.");

        var now = time.GetUtcNow();
        var review = new Review
        {
            UserId = dbUserId,
            BookId = dbBookId,
            Rating = rating,
            Comment = comment,
            CreatedAt = now,
            UpdatedAt = now
        };
        db.Reviews.Add(review);

        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException ex) when (IsDuplicateReview(ex))
        {
            throw ApiException.Conflict(
                ApiErrorCodes.ReviewNotAllowed,
                "Bạn đã đánh giá cuốn sách này rồi.");
        }

        var stats = await db.Reviews.AsNoTracking()
            .Where(r => r.BookId == dbBookId)
            .GroupBy(_ => 1)
            .Select(g => new { Sum = g.Sum(r => (int)r.Rating), Count = g.Count() })
            .SingleAsync(ct);

        book.RatingAverage = Math.Round((decimal)stats.Sum / stats.Count, 2, MidpointRounding.AwayFromZero);
        book.UpdatedAt = now;
        await db.SaveChangesAsync(ct);

        var readerName = await db.Users.AsNoTracking()
            .Where(u => u.UserId == dbUserId)
            .Select(u => u.FullName)
            .SingleAsync(ct);

        await tx.CommitAsync(ct);

        return new ReviewDto
        {
            ReviewId = IdConversion.ToContract(review.ReviewId),
            BookId = bookId,
            ReaderName = readerName,
            Rating = review.Rating,
            Comment = review.Comment,
            CreatedAt = review.CreatedAt.ToUniversalTime()
        };
    }

    private static void ValidatePaging(PagedQuery query)
    {
        var errors = new Dictionary<string, string[]>(StringComparer.Ordinal);
        Paging.CollectErrors(query, errors);
        if (errors.Count > 0)
            throw ApiException.Validation(errors);
    }

    private static (short Rating, string Comment) ValidateCreateRequest(CreateReviewRequest request)
    {
        var errors = new Dictionary<string, string[]>(StringComparer.Ordinal);

        if (request.Rating is < ValidationLimits.RatingMin or > ValidationLimits.RatingMax)
            errors[nameof(CreateReviewRequest.Rating)] = [$"Số sao phải từ {ValidationLimits.RatingMin} đến {ValidationLimits.RatingMax}."];

        var comment = request.Comment?.Trim() ?? string.Empty;
        if (comment.Length == 0)
            errors[nameof(CreateReviewRequest.Comment)] = ["Nhập nhận xét về cuốn sách."];
        else if (comment.Length > ValidationLimits.ReviewCommentMaxLength)
            errors[nameof(CreateReviewRequest.Comment)] = [$"Nhận xét tối đa {ValidationLimits.ReviewCommentMaxLength} ký tự."];

        if (errors.Count > 0)
            throw ApiException.Validation(errors);

        return ((short)request.Rating, comment);
    }

    private static bool IsDuplicateReview(DbUpdateException ex)
        => ex.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation } pg
            && string.Equals(pg.ConstraintName, DuplicateReviewConstraint, StringComparison.Ordinal);
}
