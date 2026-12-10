using System.Text.Json;
using LIBERO.Api.Data;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using NpgsqlTypes;

namespace LIBERO.Api.Persistence;

/// <summary>Cấu hình SMTP như đang lưu. <see cref="EncryptedPassword"/> là bản mã, không bao giờ trả ra ngoài API.</summary>
public sealed record StoredSmtpConfig(string Host, int Port, string SenderEmail, bool EnableSsl, string? EncryptedPassword)
{
    public const int DefaultPort = 587;

    public bool IsPasswordSet => !string.IsNullOrWhiteSpace(EncryptedPassword);
}

/// <summary>
/// Đọc/ghi các dòng của <c>system_configs</c> (BE-106, BE-107, BE-009). Khóa SMTP thiếu thì dùng mặc định của seed
/// (máy chủ rỗng, cổng 587, SSL bật). Giá trị lưu sai kiểu là lỗi dữ liệu: ném <see cref="InvalidOperationException"/> (500) và thông báo
/// không chứa giá trị của khóa bí mật.
/// </summary>
public sealed class SystemConfigStore(LiberoDbContext db, TimeProvider clock)
{
    // Khóa tư vấn cố định để các lần ghi cấu hình xếp hàng: audit "trước/sau" luôn đúng dù hai Admin lưu cùng lúc.
    private const long WriteLockKey = 0x4C49424552_4346; // "LIBER" "CF"

    private const string UpsertSql = """
        INSERT INTO system_configs (config_key, config_value, is_secret, updated_by, updated_at)
        VALUES (@key, @value, @is_secret, @updated_by, @updated_at)
        ON CONFLICT (config_key) DO UPDATE
        SET config_value = EXCLUDED.config_value,
            is_secret = EXCLUDED.is_secret,
            updated_by = EXCLUDED.updated_by,
            updated_at = EXCLUDED.updated_at
        """;

    public async Task<StoredSmtpConfig> ReadSmtpAsync(CancellationToken ct = default)
    {
        var rows = await db.SystemConfigs
            .AsNoTracking()
            .Where(c => SystemConfigKeys.Smtp.Contains(c.ConfigKey))
            .ToDictionaryAsync(c => c.ConfigKey, c => c.ConfigValue, ct);

        var password = ReadString(rows, SystemConfigKeys.SmtpPasswordEncrypted);
        return new StoredSmtpConfig(
            ReadString(rows, SystemConfigKeys.SmtpHost) ?? string.Empty,
            ReadPort(rows),
            ReadString(rows, SystemConfigKeys.SmtpSenderEmail) ?? string.Empty,
            ReadBool(rows, SystemConfigKeys.SmtpEnableSsl) ?? true,
            string.IsNullOrWhiteSpace(password) ? null : password);
    }

    /// <summary>Chặn các lần ghi cấu hình khác tới hết transaction hiện tại. Phải gọi trong transaction.</summary>
    public async Task LockForWriteAsync(CancellationToken ct = default)
    {
        EnsureTransaction();
        await db.Database.ExecuteSqlRawAsync("SELECT pg_advisory_xact_lock({0})", [WriteLockKey], ct);
    }

    /// <summary>Ghi (thêm hoặc thay) từng khóa. <paramref name="values"/> là giá trị .NET, được tuần tự hóa thành JSON. Phải gọi trong transaction.</summary>
    public async Task UpsertAsync(IReadOnlyDictionary<string, object> values, long? updatedBy, CancellationToken ct = default)
    {
        EnsureTransaction();
        var now = clock.GetUtcNow();
        foreach (var (key, value) in values)
        {
            await db.Database.ExecuteSqlRawAsync(UpsertSql,
            [
                new NpgsqlParameter("key", NpgsqlDbType.Varchar) { Value = key },
                new NpgsqlParameter("value", NpgsqlDbType.Jsonb) { Value = JsonSerializer.Serialize(value) },
                new NpgsqlParameter("is_secret", NpgsqlDbType.Boolean) { Value = key == SystemConfigKeys.SmtpPasswordEncrypted },
                new NpgsqlParameter("updated_by", NpgsqlDbType.Bigint) { Value = updatedBy is { } id ? id : DBNull.Value },
                new NpgsqlParameter("updated_at", NpgsqlDbType.TimestampTz) { Value = now }
            ], ct);
        }
    }

    private void EnsureTransaction()
    {
        if (db.Database.CurrentTransaction is null)
            throw new InvalidOperationException("Ghi system_configs phải nằm trong transaction.");
    }

    private static string? ReadString(Dictionary<string, string> rows, string key)
    {
        if (!rows.TryGetValue(key, out var json))
            return null;
        using var doc = JsonDocument.Parse(json);
        return doc.RootElement.ValueKind == JsonValueKind.String
            ? doc.RootElement.GetString()!.Trim()
            : throw Invalid(key, "chuỗi", json);
    }

    private static bool? ReadBool(Dictionary<string, string> rows, string key)
    {
        if (!rows.TryGetValue(key, out var json))
            return null;
        using var doc = JsonDocument.Parse(json);
        return doc.RootElement.ValueKind switch
        {
            JsonValueKind.True => true,
            JsonValueKind.False => false,
            _ => throw Invalid(key, "true/false", json)
        };
    }

    private static int ReadPort(Dictionary<string, string> rows)
    {
        if (!rows.TryGetValue(SystemConfigKeys.SmtpPort, out var json))
            return StoredSmtpConfig.DefaultPort;
        using var doc = JsonDocument.Parse(json);
        return doc.RootElement.ValueKind == JsonValueKind.Number && doc.RootElement.TryGetInt32(out var port) && port is >= 1 and <= 65535
            ? port
            : throw Invalid(SystemConfigKeys.SmtpPort, "số nguyên 1–65535", json);
    }

    private static InvalidOperationException Invalid(string key, string expected, string json)
        => new($"Cấu hình '{key}' phải là {expected} (giá trị hiện tại: {(key == SystemConfigKeys.SmtpPasswordEncrypted ? "***" : json)}).");
}
