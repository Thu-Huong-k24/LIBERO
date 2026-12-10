using LIBERO.Api.Security;
using LIBERO.Contracts.Books;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace LIBERO.Api.Catalog;

[ApiController]
[Route("api/categories")]
[Authorize(Policy = Policies.ReaderOrLibrarian)]
public sealed class CategoriesController(ICatalogQueries catalog) : ControllerBase
{
    /// <summary>Danh sách thể loại đang hoạt động (CONTRACT_MAPPING #20, D-06).</summary>
    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<CategoryDto>>> GetAll(CancellationToken ct)
        => Ok(await catalog.GetCategoriesAsync(ct));
}
