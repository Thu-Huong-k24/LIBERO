using LIBERO.Contracts.Common;
using LIBERO.Contracts.Users;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace LIBERO.Api.Auth;

/// <summary>Quản lý người dùng của Admin (CONTRACT_MAPPING #9–#12, UC-04). BE-105 phần 1: danh sách và tạo; sửa/khóa ở phần 2.</summary>
[ApiController]
[Route("api/admin/users")]
[Authorize(Policy = Policies.AdminOnly)]
public sealed class AdminUsersController(IAdminUserService users) : ControllerBase
{
    /// <summary>CONTRACT_MAPPING #9, FR-USER-01. Tên tham số không được là <c>query</c>: trùng tên thuộc tính <c>Query</c> làm binder bỏ qua các thuộc tính còn lại.</summary>
    [HttpGet]
    public async Task<ActionResult<PagedResult<AdminUserDto>>> List([FromQuery] UserSearchQuery request, CancellationToken ct)
        => Ok(await users.ListAsync(request, ct));

    /// <summary>CONTRACT_MAPPING #10, FR-USER-02, BR-33: 201.</summary>
    [HttpPost]
    public async Task<ActionResult<AdminUserDto>> Create([FromBody] CreateUserRequest request, CancellationToken ct)
    {
        var created = await users.CreateAsync(request, ct);
        return StatusCode(StatusCodes.Status201Created, created);
    }
}
