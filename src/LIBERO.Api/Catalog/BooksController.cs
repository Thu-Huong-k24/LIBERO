using LIBERO.Api.Middleware;
using LIBERO.Api.Security;
using LIBERO.Contracts.Books;
using LIBERO.Contracts.Common;
using LIBERO.Contracts.Reviews;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace LIBERO.Api.Catalog;

[ApiController]
[Route("api/books")]
[Authorize]
public sealed class BooksController(
    ICatalogQueries catalog,
    IBookAdminService books,
    IBookReviewService reviews,
    ICurrentUser currentUser) : ControllerBase
{
    /// <summary>Tìm kiếm và lọc danh mục sách có phân trang (CONTRACT_MAPPING #13, FR-CAT-01/02/03/05, BR-08).</summary>
    [HttpGet("search")]
    [Authorize(Policy = Policies.ReaderOrLibrarian)]
    public async Task<ActionResult<PagedResult<BookSummaryDto>>> Search([FromQuery] BookSearchQuery request, CancellationToken ct)
        => Ok(await catalog.SearchBooksAsync(request, currentUser.Role, ct));

    /// <summary>Chi tiết đầu sách (CONTRACT_MAPPING #14, FR-CAT-04, BR-21, D-22).</summary>
    [HttpGet("{id:int}")]
    [Authorize(Policy = Policies.ReaderOrLibrarian)]
    public async Task<ActionResult<BookDetailDto>> GetById(int id, CancellationToken ct)
        => Ok(await catalog.GetBookByIdAsync(id, currentUser.Role, currentUser.UserId, ct));

    /// <summary>Tra cứu nhanh đầu sách theo ISBN hoặc bản sao theo mã vạch (CONTRACT_MAPPING #15, FR-DESK-02, BR-13, BR-20, D-03, D-05).</summary>
    [HttpGet("lookup")]
    [Authorize(Policy = Policies.LibrarianOnly)]
    public async Task<ActionResult<BookLookupResultDto>> Lookup([FromQuery] BookLookupQuery query, CancellationToken ct)
        => Ok(await catalog.LookupBookAsync(query, ct));

    /// <summary>Thống kê toàn kho theo bản sao (CONTRACT_MAPPING #50, FR-BOOK-01, BR-18, D-07, D-26).</summary>
    [HttpGet("inventory/stats")]
    [Authorize(Policy = Policies.LibrarianOnly)]
    public async Task<ActionResult<InventoryStatsDto>> GetInventoryStats(CancellationToken ct)
        => Ok(await catalog.GetInventoryStatsAsync(ct));

    /// <summary>Thêm đầu sách mới kèm các bản sao liên tiếp (CONTRACT_MAPPING #16, FR-BOOK-02, BR-19, BR-20, D-06, D-25).</summary>
    [HttpPost]
    [Authorize(Policy = Policies.LibrarianOnly)]
    public async Task<ActionResult<BookDetailDto>> Create([FromBody] CreateBookRequest request, CancellationToken ct)
    {
        var created = await books.CreateBookAsync(request, ct);
        return CreatedAtAction(nameof(GetById), new { id = created.BookId }, created);
    }

    /// <summary>Cập nhật thông tin đầu sách và/hoặc nhập thêm bản sao (CONTRACT_MAPPING #17, FR-BOOK-03/08, BR-19, BR-21, D-06, D-25, D-36).</summary>
    [HttpPut("{id:int}")]
    [Authorize(Policy = Policies.LibrarianOnly)]
    public async Task<ActionResult<BookDetailDto>> Update(int id, [FromBody] UpdateBookRequest request, CancellationToken ct)
        => Ok(await books.UpdateBookAsync(id, request, ct));

    /// <summary>Danh sách bản sao vật lý của một đầu sách (CONTRACT_MAPPING #56, UC-13, BR-18, BR-19, SYS-DF06).</summary>
    [HttpGet("{id:int}/copies")]
    [Authorize(Policy = Policies.LibrarianOnly)]
    public async Task<ActionResult<IReadOnlyList<BookCopyDto>>> GetCopies(int id, CancellationToken ct)
        => Ok(await catalog.GetBookCopiesAsync(id, ct));

    /// <summary>Cập nhật tình trạng và/hoặc vị trí kệ, ghi chú một bản sao lẻ (CONTRACT_MAPPING #57, UC-13, BR-09, BR-18, BR-36, SYS-DF06).</summary>
    [HttpPut("copies/{barcode}")]
    [Authorize(Policy = Policies.LibrarianOnly)]
    public async Task<ActionResult<BookCopyDto>> UpdateCopy(string barcode, [FromBody] UpdateBookCopyRequest request, CancellationToken ct)
        => Ok(await books.UpdateBookCopyAsync(barcode, request, ct));

    /// <summary>Tải ảnh bìa đầu sách dạng multipart/form-data (CONTRACT_MAPPING #52, FR-BOOK-04, BR-22, D-08).</summary>
    [HttpPost("{id:int}/cover")]
    [Authorize(Policy = Policies.LibrarianOnly)]
    [RequestSizeLimit(CoverStorageOptions.MaxMultipartRequestBytes)]
    [RequestFormLimits(MultipartBodyLengthLimit = CoverStorageOptions.MaxMultipartRequestBytes)]
    public async Task<ActionResult<BookDetailDto>> UploadCover(int id, CancellationToken ct)
    {
        if (!Request.HasFormContentType)
            throw new ApiException(StatusCodes.Status415UnsupportedMediaType, ApiMessages.UnsupportedMediaType);

        IFormCollection form;
        try
        {
            form = await Request.ReadFormAsync(ct);
        }
        catch (InvalidDataException)
        {
            throw ApiException.Validation(
                new Dictionary<string, string[]>(StringComparer.Ordinal) { ["File"] = ["Dữ liệu tải lên không hợp lệ hoặc vượt quá giới hạn cho phép."] });
        }

        var file = form.Files.GetFile("file");
        return Ok(await books.UploadCoverAsync(id, file, ct));
    }

    /// <summary>Danh sách đánh giá của đầu sách, mới nhất trước (CONTRACT_MAPPING #30, UC-09, BR-24).</summary>
    [HttpGet("{id:int}/reviews")]
    [Authorize(Policy = Policies.ReaderOrLibrarian)]
    public async Task<ActionResult<PagedResult<ReviewDto>>> GetReviews(int id, [FromQuery] PagedQuery query, CancellationToken ct)
        => Ok(await reviews.GetReviewsAsync(id, query, currentUser.Role, ct));

    /// <summary>Độc giả gửi đánh giá sau khi đã mượn và trả thành công cuốn sách (CONTRACT_MAPPING #31, UC-09, BR-10, BR-24).</summary>
    [HttpPost("{id:int}/reviews")]
    [Authorize(Policy = Policies.ReaderOnly)]
    public async Task<ActionResult<ReviewDto>> CreateReview(int id, [FromBody] CreateReviewRequest request, CancellationToken ct)
    {
        var created = await reviews.CreateReviewAsync(id, currentUser.UserId, request, ct);
        return StatusCode(StatusCodes.Status201Created, created);
    }
}
