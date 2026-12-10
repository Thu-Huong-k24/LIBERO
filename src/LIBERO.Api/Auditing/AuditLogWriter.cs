using System.Text.Json;
using LIBERO.Api.Security;
using LIBERO.Api.Data;
using LIBERO.Api.Data.Entities;

namespace LIBERO.Api.Auditing;

public sealed class AuditLogWriter(LiberoDbContext db, ICurrentUser currentUser, IHttpContextAccessor accessor) : IAuditLogWriter
{
    private const int MaxText = 100;
    private const int MaxUserAgent = 500;
    private const int MaxDetailsBytes = 16 * 1024;

    // Khóa JSON chứa các từ này bị từ chối (so khớp không phân biệt hoa thường, theo chuỗi con).
    private static readonly string[] SensitiveKeyParts = ["password", "passwd", "otp", "token", "secret", "hash"];

    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    public void Add(AuditEntry entry)
    {
        ArgumentNullException.ThrowIfNull(entry);
        Require(entry.Action, nameof(entry.Action), required: true);
        Require(entry.EntityType, nameof(entry.EntityType), required: false);
        Require(entry.EntityId, nameof(entry.EntityId), required: false);
        if (entry.ActorUserId is <= 0)
            throw new ArgumentException("ActorUserId phải là số dương.", nameof(entry));

        var http = accessor.HttpContext;
        var userAgent = http?.Request.Headers.UserAgent.ToString();

        // Dựng và kiểm tra toàn bộ dòng log trước khi chạm DbContext: entry sai không để lại gì trong change tracker.
        var row = new AuditLog
        {
            UserId = entry.ActorUserId ?? (currentUser.IsAuthenticated ? currentUser.UserId : null),
            Action = entry.Action,
            EntityType = entry.EntityType,
            EntityId = entry.EntityId,
            Details = SerializeDetails(entry.Details),
            IpAddress = http?.Connection.RemoteIpAddress,
            UserAgent = string.IsNullOrEmpty(userAgent) ? null : userAgent[..Math.Min(userAgent.Length, MaxUserAgent)]
        };
        db.AuditLogs.Add(row);
    }

    private static void Require(string? value, string name, bool required)
    {
        if (required && string.IsNullOrWhiteSpace(value))
            throw new ArgumentException($"{name} là bắt buộc.", name);
        if (value is { Length: > MaxText })
            throw new ArgumentException($"{name} dài quá {MaxText} ký tự.", name);
    }

    internal static string SerializeDetails(object? details)
    {
        if (details is null)
            return "{}";

        var json = JsonSerializer.Serialize(details, Json);
        if (System.Text.Encoding.UTF8.GetByteCount(json) > MaxDetailsBytes)
            throw new ArgumentException($"Details quá {MaxDetailsBytes} byte.", nameof(details));

        using var doc = JsonDocument.Parse(json);
        if (doc.RootElement.ValueKind != JsonValueKind.Object)
            throw new ArgumentException("Details phải là một đối tượng JSON (ví dụ { before, after, note }).", nameof(details));

        var bad = FindSensitiveKey(doc.RootElement);
        if (bad is not null)
            throw new ArgumentException($"Details chứa khóa nhạy cảm '{bad}': không được ghi mật khẩu, OTP, token hay secret vào Audit Log.", nameof(details));

        return json;
    }

    private static string? FindSensitiveKey(JsonElement element)
    {
        switch (element.ValueKind)
        {
            case JsonValueKind.Object:
                foreach (var property in element.EnumerateObject())
                {
                    if (SensitiveKeyParts.Any(p => property.Name.Contains(p, StringComparison.OrdinalIgnoreCase)))
                        return property.Name;
                    var nested = FindSensitiveKey(property.Value);
                    if (nested is not null)
                        return nested;
                }

                break;
            case JsonValueKind.Array:
                foreach (var item in element.EnumerateArray())
                {
                    var nested = FindSensitiveKey(item);
                    if (nested is not null)
                        return nested;
                }

                break;
        }

        return null;
    }
}
