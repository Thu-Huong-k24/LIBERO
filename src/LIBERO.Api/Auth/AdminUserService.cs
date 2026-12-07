using LIBERO.Api.Auditing;
using LIBERO.Api.Data;
using LIBERO.Api.Data.Entities;
using LIBERO.Api.Middleware;
using LIBERO.Api.Notifications;
using LIBERO.Api.Persistence;
using LIBERO.Contracts.Common;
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
}

public static class AdminUserRules
{
    public const int MaxPageSize = 100;
    public const int QueryMaxLength = 100;
}

public sealed class AdminUserService(
    LiberoDbContext db,
    IUserCodeGenerator codes,
    TimeProvider time,
    IAuditLogWriter audit,
    IEmailSender email) : IAdminUserService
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
