using LIBERO.Api.Persistence;
using LIBERO.Contracts.Common;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace LIBERO.Api.Admin;

/// <summary>Thông tin công khai trước khi đăng nhập (BE-110, CONTRACT_MAPPING #49, FR-AUTH-08, BR-37, D-13).</summary>
[ApiController]
[Route("api/public")]
[AllowAnonymous]
public sealed class PublicController(SystemConfigStore store) : ControllerBase
{
    /// <summary>Giờ mở cửa thư viện hiện hành (mặc định 07:30–20:00, Thứ 2–Thứ 7, nghỉ Chủ nhật).</summary>
    [HttpGet("opening-hours")]
    public async Task<ActionResult<LibraryHoursDto>> GetOpeningHours(CancellationToken ct)
        => Ok(await store.ReadOpeningHoursAsync(ct));
}

