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
/// (CONTRACT_MAPPING #6–#8, UC-18). Quản trị người dùng: danh sách, tổng quan và tạo đã nối (BE-105 phần 1, #9–#10); sửa, đổi vai trò, khóa/mở khóa
/// thuộc <c>BE-105</c> phần 2 và chưa có endpoint, nên trả thất bại rõ ràng thay vì giả thành công; tắt cờ <c>Api:UseUsers</c> để dùng mock.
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
        "Chức năng sửa, khóa và mở khóa người dùng chưa kết nối API (BE-105 phần 2). Tắt cờ Api:UseUsers để dùng bản mock.";

    public const string NotYourProfileMessage = "Chỉ được xem và sửa hồ sơ của chính mình.";
    public const string InvalidResponseMessage = "Máy chủ trả về hồ sơ không khớp tài khoản đang đăng nhập. Vui lòng đăng nhập lại.";
    public const string InvalidIdMessage = "Mã người dùng không hợp lệ.";
    public const string InvalidListMessage = "Máy chủ trả về danh sách người dùng không hợp lệ. Vui lòng thử lại.";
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

    // ---------- Quản trị người dùng (BE-105 phần 1: danh sách và tạo) ----------

    public const int MaxPageSize = 100;
    public const string UserCreatedMessageFormat = "Đã tạo tài khoản {0} cho {1}.";

    /// <summary><c>GET /api/admin/users</c> (CONTRACT_MAPPING #9). Phân trang và lọc do server làm; <c>PageSize</c> bị chặn trong 1..100.</summary>
    public async Task<ServiceResult<PagedResult<LibraryUser>>> GetUsersAsync(UserQuery query, CancellationToken cancellationToken = default)
    {
        var page = Math.Max(1, query.Page);
        var pageSize = Math.Clamp(query.PageSize, 1, MaxPageSize);

        var result = await api.GetAsync<LIBERO.Contracts.Common.PagedResult<AdminUserDto>>(BuildListPath(query, page, pageSize), cancellationToken);
        if (!result.IsSuccess)
            return result.Failure!.ToServiceResult<PagedResult<LibraryUser>>();

        var payload = result.Value;
        if (payload?.Items is null)
            return ServiceResult<PagedResult<LibraryUser>>.Fail(InvalidListMessage);

        return ServiceResult<PagedResult<LibraryUser>>.Ok(new PagedResult<LibraryUser>(
            payload.Items.Select(MapAdmin).ToList(), payload.TotalCount, payload.Page, payload.PageSize));
    }

    /// <summary>
    /// Tổng số tài khoản và số tài khoản bị khóa cho thẻ thống kê. API không có endpoint thống kê riêng nên lấy <c>TotalCount</c>
    /// của hai lần gọi danh sách (<c>pageSize=1</c>, có và không lọc <c>status=Locked</c>).
    /// </summary>
    public async Task<ServiceResult<UserSummary>> GetSummaryAsync(CancellationToken cancellationToken = default)
    {
        var all = await api.GetAsync<LIBERO.Contracts.Common.PagedResult<AdminUserDto>>("api/admin/users?page=1&pageSize=1", cancellationToken);
        if (!all.IsSuccess)
            return all.Failure!.ToServiceResult<UserSummary>();

        var locked = await api.GetAsync<LIBERO.Contracts.Common.PagedResult<AdminUserDto>>(
            "api/admin/users?page=1&pageSize=1&status=Locked", cancellationToken);
        if (!locked.IsSuccess)
            return locked.Failure!.ToServiceResult<UserSummary>();

        return ServiceResult<UserSummary>.Ok(new UserSummary(all.Value!.TotalCount, locked.Value!.TotalCount));
    }

    /// <summary>
    /// <c>POST /api/admin/users</c> (CONTRACT_MAPPING #10, BR-33). Mã người dùng do server sinh. <see cref="CreateUserRequest"/> không có số điện thoại
    /// nên <see cref="UserDraft.Phone"/> không được gửi (giới hạn của hợp đồng, xem báo cáo BE-105).
    /// </summary>
    public async Task<ServiceResult<LibraryUser>> CreateAsync(UserDraft draft, CancellationToken cancellationToken = default)
    {
        var request = new CreateUserRequest
        {
            FullName = (draft.FullName ?? string.Empty).Trim(),
            Email = (draft.Email ?? string.Empty).Trim(),
            Role = draft.Role switch
            {
                UiRole.Librarian => ContractRole.Librarian,
                UiRole.Admin => ContractRole.Admin,
                _ => ContractRole.Reader
            },
            TemporaryPassword = draft.TempPassword ?? string.Empty, // gửi nguyên văn
            SendActivationEmail = draft.SendActivationEmail
        };

        var result = await api.PostAsync<AdminUserDto>("api/admin/users", request, cancellationToken);
        if (!result.IsSuccess)
            return result.Failure!.ToServiceResult<LibraryUser>();

        var user = MapAdmin(result.Value!);
        return ServiceResult<LibraryUser>.Ok(user, string.Format(UserCreatedMessageFormat, result.Value!.UserCode, user.FullName));
    }

    private static string BuildListPath(UserQuery query, int page, int pageSize)
    {
        var parameters = new List<string> { $"page={page}", $"pageSize={pageSize}" };
        if (!string.IsNullOrWhiteSpace(query.Keyword))
            parameters.Add($"query={Uri.EscapeDataString(query.Keyword.Trim())}");
        if (query.Role is { } role)
        {
            parameters.Add("role=" + role switch
            {
                UiRole.Librarian => nameof(ContractRole.Librarian),
                UiRole.Admin => nameof(ContractRole.Admin),
                _ => nameof(ContractRole.Reader)
            });
        }

        if (query.Status is { } status)
            parameters.Add("status=" + (status == AccountStatus.Locked ? nameof(ContractStatus.Locked) : nameof(ContractStatus.Active)));

        return "api/admin/users?" + string.Join('&', parameters);
    }

    public Task<ServiceResult<LibraryUser>> UpdateAsync(string id, UserDraft draft, CancellationToken cancellationToken = default)
        => Task.FromResult(ServiceResult<LibraryUser>.Fail(AdminNotConnectedMessage));

    public Task<ServiceResult<LibraryUser>> LockAsync(string id, string reason, CancellationToken cancellationToken = default)
        => Task.FromResult(ServiceResult<LibraryUser>.Fail(AdminNotConnectedMessage));

    public Task<ServiceResult<LibraryUser>> UnlockAsync(string id, CancellationToken cancellationToken = default)
        => Task.FromResult(ServiceResult<LibraryUser>.Fail(AdminNotConnectedMessage));

    private bool IsSelf(string id) => session.IsSignedIn && string.Equals(session.UserId, id, StringComparison.Ordinal);

    /// <summary><see cref="AdminUserDto"/> → model giao diện, kèm lý do và thời điểm khóa (BR-30).</summary>
    internal static LibraryUser MapAdmin(AdminUserDto dto)
    {
        var user = Map(dto);
        user.LockReason = dto.LockReason ?? string.Empty;
        user.LockedAt = dto.LockedAt?.LocalDateTime;
        return user;
    }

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
