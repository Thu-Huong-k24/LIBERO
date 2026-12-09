using LIBERO.Api.Auditing;
using LIBERO.Api.Data;
using LIBERO.Api.Data.Entities;
using LIBERO.Api.Middleware;
using LIBERO.Api.Notifications;
using LIBERO.Api.Persistence;
using LIBERO.Contracts.Common;
using LIBERO.Contracts.Loans;
using LIBERO.Contracts.Reservations;
using LIBERO.Contracts.Users;
using Microsoft.EntityFrameworkCore;

namespace LIBERO.Api.Auth;

public interface IAdminUserService
{
    /// <summary>
    /// CONTRACT_MAPPING #9, FR-USER-01, UC-04. Danh sách phân trang phía server; lọc Role, Status; tìm theo mã/họ tên/email
    /// không phân biệt hoa thường và dấu tiếng Việt. Không bao giờ trả băm mật khẩu hay bộ đếm đăng nhập.
    /// </summary>
    Task<PagedResult<AdminUserDto>> ListAsync(UserSearchQuery query, CancellationToken ct = default);

    /// <summary>
    /// CONTRACT_MAPPING #10, FR-USER-02, BR-33, UC-04 [A1]. Tạo tài khoản với vai trò tùy chọn, mã do server sinh theo tiền tố,
    /// Active, mật khẩu tạm ≥ 8 ký tự. Email trùng → 409 <c>DUPLICATE_EMAIL</c>. Ghi Audit (BR-36).
    /// </summary>
    Task<AdminUserDto> CreateAsync(CreateUserRequest request, CancellationToken ct = default);

    /// <summary>
    /// CONTRACT_MAPPING #11, UC-04 [A2], BR-34, D-13, D-14. Sửa họ tên, email, vai trò. Không tự đổi vai trò của chính mình;
    /// không đổi vai trò Độc giả còn sách mượn, đơn giữ hoặc nợ phạt (400 kèm <c>FieldErrors.Role</c>, hợp đồng chưa có mã 409 riêng).
    /// Đổi vai trò ghi Audit "Đổi vai trò"; token cũ bị từ chối ở request kế tiếp (<see cref="AccountStatusGuard"/>). 404 nếu không có tài khoản;
    /// email trùng → 409 <c>DUPLICATE_EMAIL</c>. Không có thay đổi thật thì không ghi gì (idempotent).
    /// </summary>
    Task<AdminUserDto> UpdateAsync(int userId, UpdateUserRequest request, CancellationToken ct = default);

    /// <summary>
    /// CONTRACT_MAPPING #12, UC-04 bước 5–6, BR-29, BR-30. Khóa (bắt buộc lý do) hoặc mở khóa (đặt lại bộ đếm đăng nhập sai, BR-28).
    /// Tự khóa → 409 <c>CANNOT_LOCK_SELF</c>. Khóa tài khoản đã khóa hoặc mở khóa tài khoản đang hoạt động là không-làm-gì (200,
    /// giữ nguyên lý do khóa ban đầu, không ghi Audit). Có hiệu lực ngay ở request kế tiếp của tài khoản đó (D-27).
    /// </summary>
    Task<AdminUserDto> SetLockAsync(int userId, SetUserLockRequest request, CancellationToken ct = default);
}

public static class AdminUserRules
{
    public const int MaxPageSize = 100;
    public const int QueryMaxLength = 100;

    public const string CannotLockSelfMessage = "Không thể tự khóa tài khoản Admin đang đăng nhập.";
    public const string CannotChangeOwnRoleMessage = "Không thể tự đổi vai trò của tài khoản đang đăng nhập.";
    public const string RoleLockedByActivityMessage = "Độc giả còn sách đang mượn, đơn đặt giữ hoặc nợ phạt nên chưa thể đổi vai trò.";
    public const string UserNotFoundMessage = "Không tìm thấy tài khoản.";
    public const string LockReasonRequiredMessage = "Vui lòng nhập lý do khóa tài khoản.";
}

public sealed class AdminUserService(
    LiberoDbContext db,
    IUserCodeGenerator codes,
    TimeProvider time,
    IAuditLogWriter audit,
    IEmailSender email,
    ICurrentUser currentUser) : IAdminUserService
{
    public async Task<PagedResult<AdminUserDto>> ListAsync(UserSearchQuery query, CancellationToken ct = default)
    {
        ValidateQuery(query);

        IQueryable<User> users = db.Users.AsNoTracking();

        var normalized = TextNormalizer.Normalize(query.Query);
        if (normalized.Length > 0)
        {
            // Chuẩn hóa cả hai phía bằng cùng hàm của DB (bỏ dấu, chữ thường) để "nguyen" khớp "Nguyễn".
            var pattern = $"%{TextNormalizer.EscapeLikePattern(normalized)}%";
            users = db.Users.FromSql($"""
                SELECT * FROM users
                WHERE fn_normalize_search_text(user_code) LIKE {pattern} ESCAPE '\'
                   OR fn_normalize_search_text(email) LIKE {pattern} ESCAPE '\'
                   OR fn_normalize_search_text(full_name) LIKE {pattern} ESCAPE '\'
                """);
        }

        if (query.Role.HasValue)
            users = users.Where(u => u.Role == query.Role.Value);
        if (query.Status.HasValue)
            users = users.Where(u => u.Status == query.Status.Value);

        var totalCount = await users.CountAsync(ct);

        var offset = ((long)query.Page - 1) * query.PageSize;
        if (offset >= totalCount || offset > int.MaxValue)
        {
            return new PagedResult<AdminUserDto>
            {
                Items = Array.Empty<AdminUserDto>(),
                Page = query.Page,
                PageSize = query.PageSize,
                TotalCount = totalCount
            };
        }

        var page = await users
            .OrderBy(u => u.UserId)
            .Skip((int)offset)
            .Take(query.PageSize)
            .ToListAsync(ct);

        return new PagedResult<AdminUserDto>
        {
            Items = page.Select(ToAdminDto).ToList(),
            Page = query.Page,
            PageSize = query.PageSize,
            TotalCount = totalCount
        };
    }

    public async Task<AdminUserDto> CreateAsync(CreateUserRequest request, CancellationToken ct = default)
    {
        var (fullName, emailAddress, password) = ValidateCreate(request);

        await using var tx = await db.Database.BeginTransactionAsync(ct);

        var userCode = await codes.NextAsync(request.Role, ct);

        if (await db.Users.AnyAsync(u => u.Email == emailAddress, ct))
            throw AccountRules.DuplicateEmail();

        var now = time.GetUtcNow();
        var user = new User
        {
            UserCode = userCode,
            FullName = fullName,
            Email = emailAddress,
            PasswordHash = PasswordHashing.Hash(password),
            Role = request.Role,
            Status = UserStatus.Active,
            CreatedAt = now,
            UpdatedAt = now
        };
        db.Users.Add(user);

        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException ex) when (AccountRules.IsUniqueViolation(ex, AccountRules.EmailConstraint))
        {
            throw AccountRules.DuplicateEmail();
        }

        audit.Add(new AuditEntry(
            AuditActions.AccountCreated,
            EntityType: "User",
            EntityId: user.UserCode,
            Details: new
            {
                after = new { role = user.Role.ToString(), status = user.Status.ToString() },
                note = request.SendActivationEmail ? "Admin tạo tài khoản, có gửi email kích hoạt." : "Admin tạo tài khoản."
            }));

        if (request.SendActivationEmail)
        {
            // BR-33, D-29: chỉ xếp hàng trong cùng giao dịch, worker gửi sau. Thư không chứa mật khẩu tạm.
            await email.QueueAsync(new EmailMessage(
                user.Email,
                "Tài khoản LIBERO của bạn đã được tạo",
                $"Xin chào {user.FullName},\n\nQuản trị viên đã tạo tài khoản LIBERO cho bạn (mã {user.UserCode}). " +
                "Hãy đăng nhập bằng email này và mật khẩu tạm do quản trị viên cung cấp, sau đó đổi mật khẩu ngay.",
                UserId: IdConversion.ToContract(user.UserId),
                DedupeKey: $"account-created:{user.UserCode}"), ct);
        }

        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);

        return ToAdminDto(user);
    }

    public async Task<AdminUserDto> UpdateAsync(int userId, UpdateUserRequest request, CancellationToken ct = default)
    {
        var (fullName, emailAddress) = ValidateUpdate(request);
        if (userId <= 0)
            throw ApiException.NotFound(AdminUserRules.UserNotFoundMessage);

        await using var tx = await db.Database.BeginTransactionAsync(ct);

        // Khóa dòng trước khi đọc: hai thao tác Admin đồng thời trên cùng tài khoản được xếp hàng, và một phiếu mượn đang chạy
        // của độc giả này (khóa cùng dòng) hoặc đã xong được thấy đầy đủ khi kiểm D-14 bên dưới.
        var user = await db.LockUserAsync(IdConversion.ToDb(userId), ct);
        if (user is null)
            throw ApiException.NotFound(AdminUserRules.UserNotFoundMessage);

        var roleChanged = request.Role != user.Role;
        if (roleChanged)
        {
            // D-13: tự hạ quyền (hoặc đổi vai trò) sẽ làm Admin mất quyền quản trị của chính mình.
            if (userId == currentUser.UserId)
                throw RoleError(AdminUserRules.CannotChangeOwnRoleMessage);

            // D-14: Độc giả còn giao dịch dở thì giữ nguyên vai trò để không mất dữ liệu gắn với độc giả.
            if (user.Role == UserRole.Reader && await HasOpenReaderActivityAsync(user.UserId, ct))
                throw RoleError(AdminUserRules.RoleLockedByActivityMessage);
        }

        var emailChanged = !string.Equals(user.Email, emailAddress, StringComparison.Ordinal);
        var nameChanged = !string.Equals(user.FullName, fullName, StringComparison.Ordinal);
        if (!roleChanged && !emailChanged && !nameChanged)
            return ToAdminDto(user);

        if (emailChanged && await db.Users.AnyAsync(u => u.Email == emailAddress && u.UserId != user.UserId, ct))
            throw AccountRules.DuplicateEmail();

        var before = new { fullName = user.FullName, email = user.Email, role = user.Role.ToString() };
        user.FullName = fullName!;
        user.Email = emailAddress!;
        user.Role = request.Role;
        user.UpdatedAt = time.GetUtcNow();

        // Audit cùng DbContext nên chỉ lưu khi giao dịch này lưu: một lần SaveChanges cho cả thay đổi và dòng log.
        audit.Add(new AuditEntry(
            roleChanged ? AuditActions.RoleChanged : AuditActions.AccountUpdated,
            EntityType: "User",
            EntityId: user.UserCode,
            Details: new
            {
                before,
                after = new { fullName = user.FullName, email = user.Email, role = user.Role.ToString() },
                note = roleChanged ? "Vai trò mới có hiệu lực từ lần xác thực tiếp theo (BR-34)." : "Admin sửa thông tin tài khoản."
            }));

        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException ex) when (AccountRules.IsUniqueViolation(ex, AccountRules.EmailConstraint))
        {
            throw AccountRules.DuplicateEmail();
        }

        await tx.CommitAsync(ct);

        return ToAdminDto(user);
    }

    public async Task<AdminUserDto> SetLockAsync(int userId, SetUserLockRequest request, CancellationToken ct = default)
    {
        var reason = request.Reason?.Trim() ?? string.Empty;
        if (request.IsLocked)
        {
            var errors = new Dictionary<string, string[]>(StringComparer.Ordinal);
            if (reason.Length == 0)
                errors[nameof(SetUserLockRequest.Reason)] = [AdminUserRules.LockReasonRequiredMessage];
            else if (reason.Length > ValidationLimits.LockReasonMaxLength)
                errors[nameof(SetUserLockRequest.Reason)] = [$"Tối đa {ValidationLimits.LockReasonMaxLength} ký tự."];
            if (errors.Count > 0)
                throw ApiException.Validation(errors);
        }

        // BR-30: kiểm trước khi chạm DB. Quy tắc này theo danh tính của người gọi, không phụ thuộc trạng thái dòng.
        if (request.IsLocked && userId == currentUser.UserId)
            throw ApiException.Conflict(ApiErrorCodes.CannotLockSelf, AdminUserRules.CannotLockSelfMessage);

        if (userId <= 0)
            throw ApiException.NotFound(AdminUserRules.UserNotFoundMessage);

        await using var tx = await db.Database.BeginTransactionAsync(ct);

        var user = await db.LockUserAsync(IdConversion.ToDb(userId), ct);
        if (user is null)
            throw ApiException.NotFound(AdminUserRules.UserNotFoundMessage);

        var isLocked = user.Status == UserStatus.Locked;
        if (isLocked == request.IsLocked)
            return ToAdminDto(user); // đã đúng trạng thái yêu cầu: không đè lý do khóa cũ, không ghi Audit

        var now = time.GetUtcNow();
        if (request.IsLocked)
        {
            user.Status = UserStatus.Locked;
            user.LockReason = reason;
            user.LockedAt = now;
        }
        else
        {
            user.Status = UserStatus.Active;
            user.LockReason = null;
            user.LockedAt = null;
            user.FailedLoginCount = 0; // BR-28: mở khóa bắt đầu lại bộ đếm đăng nhập sai
        }

        user.UpdatedAt = now;

        audit.Add(new AuditEntry(
            request.IsLocked ? AuditActions.AccountLocked : AuditActions.AccountUnlocked,
            EntityType: "User",
            EntityId: user.UserCode,
            Details: request.IsLocked
                ? new { before = new { status = UserStatus.Active.ToString() }, after = new { status = UserStatus.Locked.ToString() }, note = reason }
                : new { before = new { status = UserStatus.Locked.ToString() }, after = new { status = UserStatus.Active.ToString() }, note = "Admin mở khóa tài khoản." }));

        await db.SaveChangesAsync(ct); // một lần cho cả thay đổi và dòng Audit
        await tx.CommitAsync(ct);

        return ToAdminDto(user);
    }

    /// <summary>D-14: có phiếu chưa trả, đơn đặt giữ còn hiệu lực hoặc khoản phạt chưa thu của độc giả.</summary>
    private async Task<bool> HasOpenReaderActivityAsync(long dbUserId, CancellationToken ct)
        => await db.Loans.AnyAsync(l => l.UserId == dbUserId && l.Status != LoanStatus.Returned, ct)
            || await db.Reservations.AnyAsync(r => r.UserId == dbUserId
                && (r.Status == ReservationStatus.Pending || r.Status == ReservationStatus.Confirmed), ct)
            || await db.Fines.AnyAsync(f => f.Status == FineStatus.Unpaid && f.Loan!.UserId == dbUserId, ct);

    private static ApiException RoleError(string message)
        => ApiException.Validation(new Dictionary<string, string[]> { [nameof(UpdateUserRequest.Role)] = [message] });

    internal static AdminUserDto ToAdminDto(User user) => new()
    {
        UserId = IdConversion.ToContract(user.UserId),
        UserCode = user.UserCode,
        FullName = user.FullName,
        Email = user.Email,
        Phone = user.Phone,
        IdentityNumber = user.IdentityNumber,
        Role = user.Role,
        Status = user.Status,
        CreatedAt = user.CreatedAt.ToUniversalTime(),
        LockReason = user.LockReason,
        LockedAt = user.LockedAt?.ToUniversalTime()
    };

    private static void ValidateQuery(UserSearchQuery query)
    {
        var errors = new Dictionary<string, string[]>(StringComparer.Ordinal);

        if (query.Page < 1)
            errors[nameof(UserSearchQuery.Page)] = ["Số trang phải từ 1."];
        if (query.PageSize < 1)
            errors[nameof(UserSearchQuery.PageSize)] = ["Số dòng mỗi trang phải từ 1."];
        else if (query.PageSize > AdminUserRules.MaxPageSize)
            errors[nameof(UserSearchQuery.PageSize)] = [$"Số dòng mỗi trang không được vượt quá {AdminUserRules.MaxPageSize}."];
        if (query.Role.HasValue && !Enum.IsDefined(query.Role.Value))
            errors[nameof(UserSearchQuery.Role)] = ["Vai trò không hợp lệ."];
        if (query.Status.HasValue && !Enum.IsDefined(query.Status.Value))
            errors[nameof(UserSearchQuery.Status)] = ["Trạng thái không hợp lệ."];
        if (query.Query is { Length: > AdminUserRules.QueryMaxLength })
            errors[nameof(UserSearchQuery.Query)] = [$"Tối đa {AdminUserRules.QueryMaxLength} ký tự."];

        if (errors.Count > 0)
            throw ApiException.Validation(errors);
    }

    private static (string FullName, string Email) ValidateUpdate(UpdateUserRequest request)
    {
        var errors = new Dictionary<string, string[]>();

        var fullName = AccountRules.ValidateFullName(request.FullName, nameof(UpdateUserRequest.FullName), errors);
        var emailAddress = AccountRules.ValidateEmail(request.Email, nameof(UpdateUserRequest.Email), errors);
        if (!Enum.IsDefined(request.Role))
            errors[nameof(UpdateUserRequest.Role)] = ["Vai trò không hợp lệ."];

        if (errors.Count > 0)
            throw ApiException.Validation(errors);

        return (fullName!, emailAddress!);
    }

    private static (string FullName, string Email, string Password) ValidateCreate(CreateUserRequest request)
    {
        var errors = new Dictionary<string, string[]>();

        var fullName = AccountRules.ValidateFullName(request.FullName, nameof(CreateUserRequest.FullName), errors);
        var emailAddress = AccountRules.ValidateEmail(request.Email, nameof(CreateUserRequest.Email), errors);
        var password = AccountRules.ValidatePassword(request.TemporaryPassword, nameof(CreateUserRequest.TemporaryPassword), errors);
        if (!Enum.IsDefined(request.Role))
            errors[nameof(CreateUserRequest.Role)] = ["Vai trò không hợp lệ."];

        if (errors.Count > 0)
            throw ApiException.Validation(errors);

        return (fullName!, emailAddress!, password!);
    }
}
