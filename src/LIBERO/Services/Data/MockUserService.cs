using LIBERO.Data.Mock;
using LIBERO.Helpers;
using LIBERO.Models;

namespace LIBERO.Services.Data;

public sealed class MockUserService : IUserService
{
    private static readonly TimeSpan Latency = TimeSpan.FromMilliseconds(150);

    public async Task<ServiceResult<PagedResult<LibraryUser>>> GetUsersAsync(UserQuery query, CancellationToken cancellationToken = default)
    {
        await Task.Delay(Latency, cancellationToken);

        var filtered = MockDataSeed.Users
            .Where(u => TextSearch.MatchesAny(query.Keyword, u.Id, u.FullName, u.Email))
            .Where(u => query.Role == null || u.Role == query.Role)
            .Where(u => query.Status == null || u.Status == query.Status)
            .ToList();

        var pageSize = Math.Max(1, query.PageSize);
        var pageCount = Math.Max(1, (int)Math.Ceiling(filtered.Count / (double)pageSize));
        var page = Math.Clamp(query.Page, 1, pageCount);
        var items = filtered.Skip((page - 1) * pageSize).Take(pageSize).ToList();

        return ServiceResult<PagedResult<LibraryUser>>.Ok(new PagedResult<LibraryUser>(items, filtered.Count, page, pageSize));
    }

    public async Task<ServiceResult<UserSummary>> GetSummaryAsync(CancellationToken cancellationToken = default)
    {
        await Task.Delay(Latency, cancellationToken);
        var users = MockDataSeed.Users;
        return ServiceResult<UserSummary>.Ok(new UserSummary(users.Count, users.Count(u => !u.IsActive)));
    }

    public async Task<ServiceResult<LibraryUser?>> GetUserAsync(string id, CancellationToken cancellationToken = default)
    {
        await Task.Delay(Latency, cancellationToken);
        return ServiceResult<LibraryUser?>.Ok(Find(id));
    }

    private static LibraryUser? Find(string? id) => MockDataSeed.Users.FirstOrDefault(u => string.Equals(u.Id, id?.Trim(), StringComparison.OrdinalIgnoreCase));

    private static string? ValidateProfile(UserDraft draft, string? editingId)
    {
        if (string.IsNullOrWhiteSpace(draft.FullName)) return "Nhập họ tên.";
        if (!FormValidation.IsValidEmail(draft.Email.Trim())) return "Email không hợp lệ.";
        var email = draft.Email.Trim();
        if (MockDataSeed.Users.Any(u => u.Id != editingId && string.Equals(u.Email, email, StringComparison.OrdinalIgnoreCase)))
        {
            return "Email đã tồn tại.";
        }

        return null;
    }

    /// <summary>BR-33: Reader "22" + 6 chữ số, Librarian "NV" + 4 chữ số, Admin "AD" + 4 chữ số; số kế tiếp lớn nhất đang có.</summary>
    private static string NextId(UserRole role)
    {
        var (prefix, digits) = role switch { UserRole.Reader => ("22", 6), UserRole.Librarian => ("NV", 4), _ => ("AD", 4) };
        var max = MockDataSeed.Users
            .Where(u => u.Role == role && u.Id.StartsWith(prefix, StringComparison.Ordinal) && u.Id.Length == prefix.Length + digits)
            .Select(u => long.TryParse(u.Id.AsSpan(prefix.Length), out var n) ? n : 0)
            .DefaultIfEmpty(0)
            .Max();
        return prefix + (max + 1).ToString(new string('0', digits));
    }

    public async Task<ServiceResult<LibraryUser>> CreateAsync(UserDraft draft, CancellationToken cancellationToken = default)
    {
        await Task.Delay(Latency, cancellationToken);

        var error = ValidateProfile(draft, null);
        if (error == null && (draft.TempPassword ?? string.Empty).Length < 8)
        {
            error = "Mật khẩu tạm thời tối thiểu 8 ký tự.";
        }

        if (error != null)
        {
            return ServiceResult<LibraryUser>.Fail(error);
        }

        var user = new LibraryUser
        {
            Id = NextId(draft.Role),
            FullName = draft.FullName.Trim(),
            Email = draft.Email.Trim(),
            Role = draft.Role,
            Phone = draft.Phone.Trim(),
            CreatedAt = MockDataSeed.Now.Date
        };

        MockDataSeed.Users.Add(user);
        MockDataSeed.Audit(AuditCategory.Account, "Tạo tài khoản", user.Id, $"{user.FullName} · {user.RoleName}{(draft.SendActivationEmail ? " · đã gửi email kích hoạt" : string.Empty)}.");
        return ServiceResult<LibraryUser>.Ok(user, $"Đã tạo tài khoản {user.Id} cho {user.FullName}.");
    }

    public async Task<ServiceResult<LibraryUser>> UpdateAsync(string id, UserDraft draft, CancellationToken cancellationToken = default)
    {
        await Task.Delay(Latency, cancellationToken);

        var user = Find(id);
        if (user == null)
        {
            return ServiceResult<LibraryUser>.Fail("Không tìm thấy người dùng.");
        }

        var error = ValidateProfile(draft, user.Id);
        if (error != null)
        {
            return ServiceResult<LibraryUser>.Fail(error);
        }

        var roleChanged = draft.Role != user.Role;
        if (roleChanged)
        {
            if (string.Equals(user.Id, MockDataSeed.CurrentUserId, StringComparison.OrdinalIgnoreCase))
            {
                return ServiceResult<LibraryUser>.Fail("Không thể tự đổi vai trò của tài khoản đang đăng nhập.");
            }

            if (user.Role == UserRole.Reader)
            {
                var hasLoan = MockDataSeed.Loans.Any(l => l.BorrowerId == user.Id && (l.Status != LoanStatus.Returned || l.HasUnpaidRecordedFine));
                var hasReservation = MockDataSeed.Reservations.Any(r => r.UserId == user.Id && r.IsActive);
                if (hasLoan || hasReservation)
                {
                    return ServiceResult<LibraryUser>.Fail("Độc giả còn sách đang mượn, đơn đặt giữ hoặc nợ phạt nên chưa thể đổi vai trò.");
                }
            }
        }

        var oldRole = user.RoleName;
        user.FullName = draft.FullName.Trim();
        user.Email = draft.Email.Trim();
        user.Phone = draft.Phone.Trim();
        user.Role = draft.Role;

        if (roleChanged)
        {
            MockDataSeed.Audit(AuditCategory.Account, "Đổi vai trò", user.Id, $"{oldRole} → {user.RoleName}. Có hiệu lực từ lần xác thực tiếp theo (BR-34).");
        }
        else
        {
            MockDataSeed.Audit(AuditCategory.Account, "Sửa tài khoản", user.Id, $"Cập nhật thông tin của {user.FullName}.");
        }

        return ServiceResult<LibraryUser>.Ok(user, roleChanged ? $"Đã cập nhật {user.FullName} và đổi vai trò thành {user.RoleName}." : $"Đã cập nhật {user.FullName}.");
    }

    public async Task<ServiceResult<LibraryUser>> LockAsync(string id, string reason, CancellationToken cancellationToken = default)
    {
        await Task.Delay(Latency, cancellationToken);

        var user = Find(id);
        if (user == null)
        {
            return ServiceResult<LibraryUser>.Fail("Không tìm thấy người dùng.");
        }

        if (string.Equals(user.Id, MockDataSeed.CurrentUserId, StringComparison.OrdinalIgnoreCase))
        {
            return ServiceResult<LibraryUser>.Fail("Không thể tự khóa tài khoản Admin đang đăng nhập.");
        }

        if (string.IsNullOrWhiteSpace(reason))
        {
            return ServiceResult<LibraryUser>.Fail("Nhập lý do khóa tài khoản.");
        }

        if (!user.IsActive)
        {
            return ServiceResult<LibraryUser>.Fail("Tài khoản này đã bị khóa.");
        }

        user.IsActive = false;
        user.LockReason = reason.Trim();
        user.LockedAt = MockDataSeed.Now;
        MockDataSeed.Audit(AuditCategory.Account, "Khóa tài khoản", user.Id, user.LockReason);
        return ServiceResult<LibraryUser>.Ok(user, $"Đã khóa tài khoản {user.FullName}.");
    }

    public async Task<ServiceResult<LibraryUser>> UnlockAsync(string id, CancellationToken cancellationToken = default)
    {
        await Task.Delay(Latency, cancellationToken);

        var user = Find(id);
        if (user == null)
        {
            return ServiceResult<LibraryUser>.Fail("Không tìm thấy người dùng.");
        }

        if (user.IsActive)
        {
            return ServiceResult<LibraryUser>.Fail("Tài khoản này đang hoạt động.");
        }

        user.IsActive = true;
        user.LockReason = string.Empty;
        user.LockedAt = null;
        MockDataSeed.Audit(AuditCategory.Account, "Mở khóa tài khoản", user.Id, $"Mở khóa cho {user.FullName}.");
        return ServiceResult<LibraryUser>.Ok(user, $"Đã mở khóa tài khoản {user.FullName}.");
    }

    public async Task<ServiceResult<LibraryUser>> UpdateProfileAsync(string id, string fullName, string phone, CancellationToken cancellationToken = default)
    {
        await Task.Delay(Latency, cancellationToken);
        var user = MockDataSeed.Users.FirstOrDefault(u => string.Equals(u.Id, id, StringComparison.OrdinalIgnoreCase));
        if (user == null)
        {
            return ServiceResult<LibraryUser>.Fail("Không tìm thấy tài khoản.");
        }

        if (string.IsNullOrWhiteSpace(fullName))
        {
            return ServiceResult<LibraryUser>.Fail("Nhập họ tên.");
        }

        if (!string.IsNullOrWhiteSpace(phone) && !FormValidation.IsValidPhone(phone))
        {
            return ServiceResult<LibraryUser>.Fail("Số điện thoại gồm 9 đến 12 chữ số.");
        }

        user.FullName = fullName.Trim();
        user.Phone = (phone ?? string.Empty).Replace(" ", string.Empty);
        MockDataSeed.Audit(AuditCategory.Account, "Cập nhật hồ sơ", user.Id, "Người dùng tự cập nhật họ tên / số điện thoại.");
        return ServiceResult<LibraryUser>.Ok(user, "Đã cập nhật hồ sơ.");
    }

    public async Task<ServiceResult> ChangePasswordAsync(string id, string currentPassword, string newPassword, CancellationToken cancellationToken = default)
    {
        await Task.Delay(Latency, cancellationToken);
        if (MockDataSeed.Users.All(u => !string.Equals(u.Id, id, StringComparison.OrdinalIgnoreCase)))
        {
            return ServiceResult.Fail("Không tìm thấy tài khoản.");
        }

        var stored = MockDataSeed.Passwords.TryGetValue(id, out var current) ? current : MockDataSeed.DefaultPassword;
        if (currentPassword != stored)
        {
            MockDataSeed.Audit(AuditCategory.Security, "Đổi mật khẩu thất bại", id, "Mật khẩu hiện tại không đúng.", success: false);
            return ServiceResult.Fail("Mật khẩu hiện tại không đúng.");
        }

        if ((newPassword ?? string.Empty).Length < FormValidation.MinPasswordLength)
        {
            return ServiceResult.Fail($"Mật khẩu mới tối thiểu {FormValidation.MinPasswordLength} ký tự.");
        }

        if (newPassword == stored)
        {
            return ServiceResult.Fail("Mật khẩu mới phải khác mật khẩu hiện tại.");
        }

        MockDataSeed.Passwords[id] = newPassword!;
        MockDataSeed.Audit(AuditCategory.Security, "Đổi mật khẩu", id, "Người dùng tự đổi mật khẩu.");
        return ServiceResult.Ok("Đã đổi mật khẩu.");
    }
}
