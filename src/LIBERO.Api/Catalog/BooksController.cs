using LIBERO.Api.Auth;
using LIBERO.Contracts.Books;
using LIBERO.Contracts.Common;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace LIBERO.Api.Catalog;

[ApiController]
[Route("api/books")]
[Authorize(Policy = Policies.ReaderOrLibrarian)]
public sealed class BooksController(ICatalogService catalog, ICurrentUser currentUser) : ControllerBase
{
    /// <summary>Tìm kiếm và lọc danh mục sách có phân trang (CONTRACT_MAPPING #13, FR-CAT-01/02/03/05, BR-08).</summary>
    [HttpGet("search")]
    public async Task<ActionResult<PagedResult<BookSummaryDto>>> Search([FromQuery] BookSearchQuery request, CancellationToken ct)
        => Ok(await catalog.SearchBooksAsync(request, currentUser.Role, ct));
}
