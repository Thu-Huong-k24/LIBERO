using System.Collections.Concurrent;
using LIBERO.Api.Security;
using LIBERO.Contracts.Users;
using Microsoft.AspNetCore.Http;
using Microsoft.IdentityModel.JsonWebTokens;

namespace LIBERO.Api.Tests.Infrastructure;

/// <summary>
/// Thay <see cref="IAccountStatusReader"/> trong test không cần DB (<see cref="ApiFactory"/>): mặc định mọi tài khoản
/// đang <c>Active</c> và có vai trò <b>đúng như trong token</b> (đọc từ header Authorization của request đang xử lý);
/// đặt <see cref="Set"/> để mô phỏng khóa/xóa, <see cref="SetRole"/> để mô phỏng Admin đổi vai trò,
/// <see cref="FailWith"/> để mô phỏng DB lỗi.
/// </summary>
public sealed class FakeAccountStatusReader : IAccountStatusReader
{
    private readonly ConcurrentDictionary<int, UserStatus?> _statuses = new();
    private readonly ConcurrentDictionary<int, UserRole> _roles = new();
    private IHttpContextAccessor? _accessor;
    private int _calls;

    public int Calls => Volatile.Read(ref _calls);

    /// <summary>Ném ngoại lệ này ở mỗi lần đọc (mô phỏng mất kết nối DB).</summary>
    public Exception? FailWith { get; set; }

    internal void Attach(IHttpContextAccessor accessor) => _accessor = accessor;

    /// <summary>Đặt trạng thái của người dùng; <c>null</c> = tài khoản đã bị xóa.</summary>
    public void Set(int userId, UserStatus? status) => _statuses[userId] = status;

    /// <summary>Đặt vai trò hiện tại trong "DB" của người dùng (khác vai trò trong token đã phát).</summary>
    public void SetRole(int userId, UserRole role) => _roles[userId] = role;

    public Task<AccountState?> GetAccountAsync(int userId, CancellationToken ct = default)
    {
        Interlocked.Increment(ref _calls);
        if (FailWith is not null)
            throw FailWith;

        var status = _statuses.TryGetValue(userId, out var s) ? s : UserStatus.Active;
        if (status is null)
            return Task.FromResult<AccountState?>(null);

        var role = _roles.TryGetValue(userId, out var r) ? r : RoleInRequestToken();
        return Task.FromResult<AccountState?>(new AccountState(status.Value, role));
    }

    private UserRole RoleInRequestToken()
    {
        var header = _accessor?.HttpContext?.Request.Headers.Authorization.ToString();
        var token = header is { Length: > 7 } ? header[7..] : throw new InvalidOperationException("Request không có Bearer token.");
        var claim = new JsonWebToken(token).Claims.First(c => c.Type == LiberoClaims.Role).Value;
        // Role lạ trong token (không thuộc enum): "DB" trả Reader nên chắc chắn lệch với token.
        return Enum.TryParse<UserRole>(claim, out var role) && Enum.IsDefined(role) ? role : UserRole.Reader;
    }
}
