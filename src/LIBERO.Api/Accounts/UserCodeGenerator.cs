using LIBERO.Api.Data;
using LIBERO.Contracts.Users;
using Microsoft.EntityFrameworkCore;

namespace LIBERO.Api.Accounts;

/// <summary>
/// Sinh mã người dùng (BR-26, BR-33, D-15): Độc giả "22" + 6 chữ số, Thủ thư "NV" + 4 chữ số, Admin "AD" + 4 chữ số.
/// Mã mới = số lớn nhất hiện có của tiền tố đó + 1 (chỉ tính các mã đúng khuôn, nên mã nhập tay kiểu khác không làm lệch dãy).
/// </summary>
public static class UserCodeRules
{
    public static (string Prefix, int Digits) For(UserRole role) => role switch
    {
        UserRole.Reader => ("22", 6),
        UserRole.Librarian => ("NV", 4),
        UserRole.Admin => ("AD", 4),
        _ => throw new ArgumentOutOfRangeException(nameof(role), role, "Vai trò không hợp lệ.")
    };

    public static string Format(UserRole role, long number)
    {
        var (prefix, digits) = For(role);
        return prefix + number.ToString().PadLeft(digits, '0');
    }

    public static long MaxNumber(int digits) => (long)Math.Pow(10, digits) - 1;
}

public interface IUserCodeGenerator
{
    /// <summary>
    /// Trả mã kế tiếp cho <paramref name="role"/>. Phải gọi trong transaction đang mở: hàm lấy khóa tư vấn theo tiền tố
    /// (<c>pg_advisory_xact_lock</c>, nhả khi commit/rollback) nên hai request sinh mã cùng lúc được xếp hàng và không bao giờ nhận cùng một mã.
    /// </summary>
    Task<string> NextAsync(UserRole role, CancellationToken ct = default);
}

public sealed class UserCodeGenerator(LiberoDbContext db) : IUserCodeGenerator
{
    public async Task<string> NextAsync(UserRole role, CancellationToken ct = default)
    {
        if (db.Database.CurrentTransaction is null)
            throw new InvalidOperationException("Sinh mã người dùng phải chạy trong transaction để khóa tư vấn có tác dụng.");

        var (prefix, digits) = UserCodeRules.For(role);
        var lockName = "user_code:" + prefix;
        await db.Database.ExecuteSqlAsync($"SELECT pg_advisory_xact_lock(hashtextextended({lockName}, 0))", ct);

        var pattern = $"^{prefix}[0-9]{{{digits}}}$";
        var start = prefix.Length + 1;
        var max = await db.Database
            .SqlQuery<long>($"SELECT COALESCE(MAX(substr(user_code, {start})::bigint), 0) AS \"Value\" FROM users WHERE user_code ~ {pattern}")
            .SingleAsync(ct);

        var next = max + 1;
        if (next > UserCodeRules.MaxNumber(digits))
            throw new InvalidOperationException($"Đã hết dãy mã người dùng với tiền tố {prefix}.");

        return UserCodeRules.Format(role, next);
    }
}
