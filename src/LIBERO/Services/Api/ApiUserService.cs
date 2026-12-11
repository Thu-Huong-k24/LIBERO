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
/// (CONTRACT_MAPPING #6–#8, UC-18). Quản trị người dùng của Admin: danh sách, tổng quan, tạo (BE-105 phần 1, #9–#10), sửa/đổi vai trò
/// và khóa/mở khóa (BE-105 phần 2, #11–#12) đều gọi API thật (FE-105); tắt cờ <c>Api:UseUsers</c> để dùng mock.
/// <para>
/// API lấy danh tính từ JWT (NFR-06) và bỏ qua <c>id</c> của giao diện; adapter chỉ cho phép <c>id</c> là chính người đang đăng nhập
/// (<see cref="ISessionContext.UserId"/>) để một lời gọi nhầm không âm thầm sửa hồ sơ của người khác.
/// </para>
/// <para>
/// <see cref="LibraryUser.Id"/> là id số của API (cùng giá trị với <see cref="ISessionContext.UserId"/>), chỉ dùng để gọi dịch vụ.
/// Mã người dùng / mã thẻ (<c>UserDto.UserCode</c>) và số CCCD/thẻ SV (<c>UserDto.IdentityNumber</c>) được giữ ở
/// <see cref="LibraryUser.UserCode"/> và <see cref="LibraryUser.IdentityNumber"/>; giao diện hiển thị <see cref="LibraryUser.DisplayCode"/>.
/// </para>
/// </summary>
public sealed class ApiUserService(ApiClient api, ISessionContext session) : IUserService
{
    /// <summary>API không có <c>GET /admin/users/{id}</c>; hồ sơ của người khác chỉ xem được qua danh sách.</summary>
    public const string OtherUserNotSupportedMessage = "Chỉ xem được hồ sơ của chính mình. Xem người khác qua danh sách quản lý người dùng.";

    public const string NotYourProfileMessage = "Chỉ được xem và sửa hồ sơ của chính mình.";
    public const string InvalidResponseMessage = "Máy chủ trả về hồ sơ không khớp tài khoản đang đăng nhập. Vui lòng đăng nhập lại.";
    /// <summary>Phản hồi của thao tác Admin lên người khác trả về sai người (khác với <see cref="InvalidResponseMessage"/> của <c>/api/me</c>).</summary>
    public const string AdminResponseMismatchMessage = "Máy chủ trả về dữ liệu không khớp tài khoản vừa thao tác. Vui lòng tải lại danh sách và kiểm tra lại.";
    public const string InvalidIdMessage = "Mã người dùng không hợp lệ.";
    public const string InvalidListMessage = "Máy chủ trả về danh sách người dùng không hợp lệ. Vui lòng thử lại.";
    public const string ProfileUpdatedMessage = "Đã cập nhật hồ sơ.";
    public const string PasswordChangedMessage = "Đã đổi mật khẩu.";

    public async Task<ServiceResult<LibraryUser?>> GetUserAsync(string id, CancellationToken cancellationToken = default)
    {
        if (!ApiIds.TryToApi(id, out var apiId))
            return ServiceResult<LibraryUser?>.Fail(InvalidIdMessage);

        // Chỉ có hồ sơ của chính mình (GET /me); người khác không có endpoint chi tiết riêng.
        if (!IsSelf(id))
            return ServiceResult<LibraryUser?>.Fail(OtherUserNotSupportedMessage);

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
            Role = ToContractRole(draft.Role),
            TemporaryPassword = draft.TempPassword ?? string.Empty, // gửi nguyên văn
            SendActivationEmail = draft.SendActivationEmail
        };

        var result = await api.PostAsync<AdminUserDto>("api/admin/users", request, cancellationToken);
        if (!result.IsSuccess)
            return FailWithFieldMessage<LibraryUser>(result.Failure!);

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

    public const string UserUpdatedMessageFormat = "Đã cập nhật {0}.";
    public const string UserLockedMessageFormat = "Đã khóa tài khoản {0}.";
    public const string UserUnlockedMessageFormat = "Đã mở khóa tài khoản {0}.";
    public const string LockReasonRequiredMessage = "Nhập lý do khóa tài khoản.";

    /// <summary>
    /// <c>PUT /api/admin/users/{id}</c> (CONTRACT_MAPPING #11, BR-34, D-13, D-14). Gửi họ tên, email, vai trò; <see cref="UserDraft.Phone"/>
    /// không được gửi vì <see cref="UpdateUserRequest"/> không có số điện thoại (giới hạn của hợp đồng).
    /// </summary>
    public async Task<ServiceResult<LibraryUser>> UpdateAsync(string id, UserDraft draft, CancellationToken cancellationToken = default)
    {
        if (!ApiIds.TryToApi(id, out var apiId))
            return ServiceResult<LibraryUser>.Fail(InvalidIdMessage);

        var request = new UpdateUserRequest
        {
            FullName = (draft.FullName ?? string.Empty).Trim(),
            Email = (draft.Email ?? string.Empty).Trim(),
            Role = ToContractRole(draft.Role)
        };

        var result = await api.PutAsync<AdminUserDto>($"api/admin/users/{apiId}", request, cancellationToken);
        if (!result.IsSuccess)
            return FailWithFieldMessage<LibraryUser>(result.Failure!);

        return result.Value!.UserId == apiId
            ? ServiceResult<LibraryUser>.Ok(MapAdmin(result.Value), string.Format(UserUpdatedMessageFormat, result.Value.FullName))
            : ServiceResult<LibraryUser>.Fail(AdminResponseMismatchMessage);
    }

    /// <summary><c>PUT /api/admin/users/{id}/lock</c> với <c>IsLocked = true</c> (CONTRACT_MAPPING #12, BR-29, BR-30). Tự khóa bị server chặn (409 <c>CANNOT_LOCK_SELF</c>).</summary>
    public async Task<ServiceResult<LibraryUser>> LockAsync(string id, string reason, CancellationToken cancellationToken = default)
    {
        if (!ApiIds.TryToApi(id, out var apiId))
            return ServiceResult<LibraryUser>.Fail(InvalidIdMessage);
        if (string.IsNullOrWhiteSpace(reason))
            return ServiceResult<LibraryUser>.Fail(LockReasonRequiredMessage);

        return await SetLockAsync(apiId, new SetUserLockRequest { IsLocked = true, Reason = reason.Trim() }, UserLockedMessageFormat, cancellationToken);
    }

    /// <summary><c>PUT /api/admin/users/{id}/lock</c> với <c>IsLocked = false</c>: mở khóa và đặt lại bộ đếm đăng nhập sai (BR-28).</summary>
    public async Task<ServiceResult<LibraryUser>> UnlockAsync(string id, CancellationToken cancellationToken = default)
    {
        if (!ApiIds.TryToApi(id, out var apiId))
            return ServiceResult<LibraryUser>.Fail(InvalidIdMessage);

        return await SetLockAsync(apiId, new SetUserLockRequest { IsLocked = false }, UserUnlockedMessageFormat, cancellationToken);
    }

    private async Task<ServiceResult<LibraryUser>> SetLockAsync(int apiId, SetUserLockRequest request, string messageFormat, CancellationToken ct)
    {
        var result = await api.PutAsync<AdminUserDto>($"api/admin/users/{apiId}/lock", request, ct);
        if (!result.IsSuccess)
            return FailWithFieldMessage<LibraryUser>(result.Failure!);

        return result.Value!.UserId == apiId
            ? ServiceResult<LibraryUser>.Ok(MapAdmin(result.Value), string.Format(messageFormat, result.Value.FullName))
            : ServiceResult<LibraryUser>.Fail(AdminResponseMismatchMessage);
    }

    /// <summary>
    /// Lỗi 400 có <c>FieldErrors</c>: ViewModel hiện <c>Message</c> (hộp thoại không đọc <c>FieldErrors</c>), nên đưa thông báo của trường đầu tiên
    /// lên <c>Message</c> thay cho câu chung "Dữ liệu không hợp lệ" (vd. "Không thể tự đổi vai trò…", "Vui lòng nhập lý do khóa…"). <c>FieldErrors</c> vẫn được giữ.
    /// </summary>
    private static ServiceResult<T> FailWithFieldMessage<T>(ApiFailure failure)
    {
        var first = failure.FieldErrors?.Values.SelectMany(v => v).FirstOrDefault(m => !string.IsNullOrWhiteSpace(m));
        var result = failure.ToServiceResult<T>();
        return failure.Kind == ApiFailureKind.Validation && first is not null ? result with { Message = first } : result;
    }

    private static ContractRole ToContractRole(UiRole role) => role switch
    {
        UiRole.Librarian => ContractRole.Librarian,
        UiRole.Admin => ContractRole.Admin,
        _ => ContractRole.Reader
    };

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
        UserCode = dto.UserCode ?? string.Empty,
        IdentityNumber = dto.IdentityNumber?.Trim() ?? string.Empty,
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
