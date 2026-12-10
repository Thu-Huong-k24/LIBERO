using LIBERO.Api.Security;
using LIBERO.Contracts.Books;
using LIBERO.Contracts.Common;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace LIBERO.Api.Catalog;

[ApiController]
[Route("api/wishlist")]
[Authorize(Policy = Policies.ReaderOnly)]
public sealed class WishlistController(IWishlistService wishlist, ICurrentUser currentUser) : ControllerBase
{
    /// <summary>Danh sách đầu sách yêu thích của độc giả đang đăng nhập (CONTRACT_MAPPING #29, BE-207, FR-WISH-02, BR-21).</summary>
    [HttpGet]
    public async Task<ActionResult<PagedResult<BookSummaryDto>>> GetMine([FromQuery] PagedQuery request, CancellationToken ct)
        => Ok(await wishlist.GetWishlistAsync(currentUser.UserId, request, ct));

    /// <summary>Thêm đầu sách vào danh sách yêu thích; trùng bỏ qua theo UC-08 [E2] (CONTRACT_MAPPING #27, BE-207, FR-WISH-01).</summary>
    [HttpPost("{bookId:int}")]
    public async Task<IActionResult> Add(int bookId, CancellationToken ct)
    {
        await wishlist.AddToWishlistAsync(currentUser.UserId, bookId, ct);
        return NoContent();
    }

    /// <summary>Xóa đầu sách khỏi danh sách yêu thích; không có trong wishlist vẫn trả 204 (CONTRACT_MAPPING #28, BE-207, FR-WISH-01).</summary>
    [HttpDelete("{bookId:int}")]
    public async Task<IActionResult> Remove(int bookId, CancellationToken ct)
    {
        await wishlist.RemoveFromWishlistAsync(currentUser.UserId, bookId, ct);
        return NoContent();
    }
}
