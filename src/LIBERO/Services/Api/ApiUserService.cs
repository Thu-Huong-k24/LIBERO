using LIBERO.Contracts.Users;
using LIBERO.Models;
using LIBERO.Services.Data;
using LIBERO.Services.Session;
using ContractRole = LIBERO.Contracts.Users.UserRole;
using ContractStatus = LIBERO.Contracts.Users.UserStatus;
using UiRole = LIBERO.Models.UserRole;

namespace LIBERO.Services.Api;

/// <summary>
/// FE-101 (phần 2): hồ sơ cá nhân và đổi mật khẩu của <b>chính người đang đăng nhập</b> qua <c>/api/me</c>
/// (CONTRACT_MAPPING #6–#8, UC-18). Các thao tác quản trị người dùng (danh sách, tạo, sửa, đổi vai trò, khóa/mở khóa) thuộc
/// <c>BE-105</c>/<c>FE-105</c> và chưa có endpoint, nên trả thất bại rõ ràng thay vì giả thành công; tắt cờ <c>Api:UseUsers</c> để dùng mock.
/// <para>
/// API lấy danh tính từ JWT (NFR-06) và bỏ qua <c>id</c> của giao diện; adapter chỉ cho phép <c>id</c> là chính người đang đăng nhập
/// (<see cref="ISessionContext.UserId"/>) để một lời gọi nhầm không âm thầm sửa hồ sơ của người khác.
/// </para>
/// <para>
/// Giới hạn đã biết: <see cref="LibraryUser.Id"/> là id số của API (cùng giá trị với <see cref="ISessionContext.UserId"/>), không phải
/// mã người dùng/mã thẻ (<c>UserDto.UserCode</c>) mà mock dùng làm id, nên màn Tài khoản của độc giả hiện id số ở dòng "Mã người dùng".
/// </para>
/// </summary>
public sealed class ApiUserService(ApiClient api, ISessionContext session) : IUserService
{
    public const string AdminNotConnectedMessage =
        "Chức năng quản lý người dùng chưa kết nối API (BE-105). Tắt cờ Api:UseUsers để dùng bản mock.";

    public const string NotYourProfileMessage = "Chỉ được xem và sửa hồ sơ của chính mình.";
    public const string InvalidResponseMessage = "Máy chủ trả về hồ sơ không khớp tài khoản đang đăng nhập. Vui lòng đăng nhập lại.";
    public const string InvalidIdMessage = "Mã người dùng không hợp lệ.";
    public const string ProfileUpdatedMessage = "Đã cập nhật hồ sơ.";
    public const string PasswordChangedMessage = "Đã đổi mật khẩu.";

    public async Task<ServiceResult<LibraryUser?>> GetUserAsync(string id, CancellationToken cancellationToken = default)
    {
        if (!ApiIds.TryToApi(id, out var apiId))
            return ServiceResult<LibraryUser?>.Fail(InvalidIdMessage);

        // Chỉ có hồ sơ của chính mình (GET /me). Người khác cần GET /admin/users (BE-105).
        if (!IsSelf(id))
            return ServiceResult<LibraryUser?>.Fail(AdminNotConnectedMessage);

        var result = await api.GetAsync<UserDto>("api/me", cancellationToken);
        if (!result.IsSuccess)
            return result.Failure!.ToServiceResult<LibraryUser?>();

        return result.Value!.UserId == apiId
            ? ServiceResult<LibraryUser?>.Ok(Map(result.Value))
            : ServiceResult<LibraryUser?>.Fail(InvalidResponseMessage);
    }

    public async Task<ServiceResult<LibraryUser>> UpdateProfileAsync(
        string id, string fullName, string phone, CancellationToken cancellationToken = default)
    {
        if (!ApiIds.TryToApi(id, out var apiId))
            return ServiceResult<LibraryUser>.Fail(InvalidIdMessage);
        if (!IsSelf(id))
            return ServiceResult<LibraryUser>.Fail(NotYourProfileMessage);

        // Email = null: giữ nguyên (UI chỉ cho sửa họ tên và số điện thoại, BR-26). Phone rỗng = xóa số điện thoại.
        var request = new UpdateProfileRequest
        {
            FullName = (fullName ?? string.Empty).Trim(),
            Phone = string.IsNullOrWhiteSpace(phone) ? null : phone.Replace(" ", string.Empty)
        };

        var result = await api.PutAsync<UserDto>("api/me", request, cancellationToken);
        if (!result.IsSuccess)
            return result.Failure!.ToServiceResult<LibraryUser>();

        return result.Value!.UserId == apiId
            ? ServiceResult<LibraryUser>.Ok(Map(result.Value), ProfileUpdatedMessage)
            : ServiceResult<LibraryUser>.Fail(InvalidResponseMessage);
    }

    public async Task<ServiceResult> ChangePasswordAsync(
        string id, string currentPassword, string newPassword, CancellationToken cancellationToken = default)
    {
        if (!ApiIds.TryToApi(id, out _))
            return ServiceResult.Fail(InvalidIdMessage);
        if (!IsSelf(id))
            return ServiceResult.Fail(NotYourProfileMessage);

        // Mật khẩu gửi nguyên văn, không cắt khoảng trắng (khoảng trắng có thể là một phần của mật khẩu).
        var result = await api.PutAsync("api/me/password",
            new ChangePasswordRequest { CurrentPassword = currentPassword ?? string.Empty, NewPassword = newPassword ?? string.Empty },
            cancellationToken);
        return result.ToServiceResult(PasswordChangedMessage);
    }

    // ---------- Quản trị người dùng: chưa có endpoint (BE-105) ----------

    public Task<ServiceResult<PagedResult<LibraryUser>>> GetUsersAsync(UserQuery query, CancellationToken cancellationToken = default)
        => Task.FromResult(ServiceResult<PagedResult<LibraryUser>>.Fail(AdminNotConnectedMessage));

    public Task<ServiceResult<UserSummary>> GetSummaryAsync(CancellationToken cancellationToken = default)
        => Task.FromResult(ServiceResult<UserSummary>.Fail(AdminNotConnectedMessage));

    public Task<ServiceResult<LibraryUser>> CreateAsync(UserDraft draft, CancellationToken cancellationToken = default)
        => Task.FromResult(ServiceResult<LibraryUser>.Fail(AdminNotConnectedMessage));

    public Task<ServiceResult<LibraryUser>> UpdateAsync(string id, UserDraft draft, CancellationToken cancellationToken = default)
        => Task.FromResult(ServiceResult<LibraryUser>.Fail(AdminNotConnectedMessage));

    public Task<ServiceResult<LibraryUser>> LockAsync(string id, string reason, CancellationToken cancellationToken = default)
        => Task.FromResult(ServiceResult<LibraryUser>.Fail(AdminNotConnectedMessage));

    public Task<ServiceResult<LibraryUser>> UnlockAsync(string id, CancellationToken cancellationToken = default)
        => Task.FromResult(ServiceResult<LibraryUser>.Fail(AdminNotConnectedMessage));

    private bool IsSelf(string id) => session.IsSignedIn && string.Equals(session.UserId, id, StringComparison.Ordinal);

    /// <summary><see cref="UserDto"/> → model giao diện (id <c>int</c> → <c>string</c>, <c>UserStatus</c> → <c>IsActive</c>, UTC → giờ máy).</summary>
    internal static LibraryUser Map(UserDto dto) => new()
    {
        Id = ApiIds.ToUi(dto.UserId),
        FullName = dto.FullName,
        Email = dto.Email,
        Role = dto.Role switch
        {
            ContractRole.Librarian => UiRole.Librarian,
            ContractRole.Admin => UiRole.Admin,
            _ => UiRole.Reader
        },
        IsActive = dto.Status == ContractStatus.Active,
        Phone = dto.Phone ?? string.Empty,
        CreatedAt = dto.CreatedAt.LocalDateTime
    };
}
