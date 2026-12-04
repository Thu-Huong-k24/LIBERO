using LIBERO.Api.Auth;
using LIBERO.Api.Middleware;
using LIBERO.Contracts.Auth;
using LIBERO.Contracts.Common;
using LIBERO.Contracts.Users;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace LIBERO.Api.Tests.Infrastructure;

/// <summary>Endpoint công khai chỉ tồn tại trong test, để kích hoạt từng loại lỗi và quy ước JSON.</summary>
[ApiController]
[Route("_test")]
[AllowAnonymous]
public sealed class TestErrorsController : ControllerBase
{
    [HttpGet("not-found")] public IActionResult ThrowNotFound() => throw ApiException.NotFound("Không tìm thấy sách.");

    [HttpGet("conflict")]
    public IActionResult ThrowConflict()
        => throw ApiException.Conflict(ApiErrorCodes.LoanLimitExceeded, "Độc giả đã vượt hạn mức mượn.");

    [HttpGet("bad-gateway")]
    public IActionResult ThrowBadGateway()
        => throw ApiException.BadGateway(ApiErrorCodes.SmtpTestFailed, "Không gửi được email thử.");

    [HttpGet("validation")]
    public IActionResult ThrowValidation()
        => throw ApiException.Validation(new Dictionary<string, string[]> { ["Email"] = ["Email đã được dùng."] });

    [HttpGet("locked")]
    public IActionResult ThrowLocked()
        => throw ApiException.Forbidden("Tài khoản của bạn đã bị khóa.", ApiErrorCodes.AccountLocked);

    [HttpGet("boom")]
    public IActionResult Boom()
        => throw new InvalidOperationException("SECRET-INTERNAL-DETAIL connection=Host=db;Password=hunter2");

    [HttpGet("empty-404")] public IActionResult EmptyNotFound() => NotFound();

    [HttpPost("register")]
    public IActionResult Register([FromBody] RegisterRequest request) => Ok(new { request.Email });

    [HttpPost("create-user")]
    public IActionResult CreateUser([FromBody] CreateUserRequest request) => Ok(new { request.Role });

    [HttpGet("paged")]
    public IActionResult Paged([FromQuery] PagedQuery query) => Ok(new { query.Page, query.PageSize });

    [HttpGet("enum")] public IActionResult EnumShape() => Ok(new { Role = UserRole.Librarian, FullName = "A" });

    [HttpGet("anon")] public IActionResult Anon() => Ok();
}

/// <summary>Endpoint để kiểm tra xác thực/phân quyền. Không có [AllowAnonymous] cấp class.</summary>
[ApiController]
[Route("_test/auth")]
public sealed class TestAuthController(ICurrentUser currentUser) : ControllerBase
{
    /// <summary>Không có thuộc tính xác thực nào: phải rơi vào fallback policy (BR-41).</summary>
    [HttpGet("no-attribute")] public IActionResult NoAttribute() => Ok();

    [HttpGet("any")][Authorize(Policy = Policies.AnyRole)] public IActionResult Any() => Ok();
    [HttpGet("reader")][Authorize(Policy = Policies.ReaderOnly)] public IActionResult Reader() => Ok();
    [HttpGet("librarian")][Authorize(Policy = Policies.LibrarianOnly)] public IActionResult Librarian() => Ok();
    [HttpGet("admin")][Authorize(Policy = Policies.AdminOnly)] public IActionResult Admin() => Ok();
    [HttpGet("reader-or-librarian")][Authorize(Policy = Policies.ReaderOrLibrarian)] public IActionResult ReaderOrLibrarian() => Ok();
    [HttpGet("librarian-or-admin")][Authorize(Policy = Policies.LibrarianOrAdmin)] public IActionResult LibrarianOrAdmin() => Ok();

    [HttpGet("me")]
    public IActionResult Me() => Ok(new { currentUser.UserId, Role = currentUser.Role });
}
