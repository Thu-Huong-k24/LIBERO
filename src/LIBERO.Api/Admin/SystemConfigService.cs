using System.Text.Json;
using LIBERO.Api.Data;
using LIBERO.Api.Domain;
using LIBERO.Contracts.Admin;
using Microsoft.EntityFrameworkCore;

namespace LIBERO.Api.Admin;

public interface ISystemConfigService
{
    /// <summary>CONTRACT_MAPPING #42, FR-CFG-01. Không bao giờ chứa App Password (NFR-05).</summary>
    Task<SystemConfigDto> GetAsync(CancellationToken ct = default);
}

/// <summary>
/// BE-106: đọc cấu hình hệ thống cho Admin. Tham số nghiệp vụ lấy qua <see cref="IBusinessParametersProvider"/> (cùng nguồn với
/// giao dịch mượn/đặt giữ, có mặc định 5 / 14 / 5.000 / 72 khi thiếu dòng). SMTP đọc từ <c>system_configs</c>; khóa thiếu thì dùng
/// mặc định của seed (máy chủ rỗng, cổng 587, SSL bật). Giá trị lưu sai kiểu là lỗi dữ liệu nên ném <see cref="InvalidOperationException"/> (500).
/// </summary>
public sealed class SystemConfigService(LiberoDbContext db, IBusinessParametersProvider parameters) : ISystemConfigService
{
    public const int DefaultSmtpPort = 587;

    public async Task<SystemConfigDto> GetAsync(CancellationToken ct = default)
    {
        var business = await parameters.GetAsync(ct);

        var rows = await db.SystemConfigs
            .AsNoTracking()
            .Where(c => SystemConfigKeys.Smtp.Contains(c.ConfigKey))
            .ToDictionaryAsync(c => c.ConfigKey, c => c.ConfigValue, ct);

        return new SystemConfigDto
        {
            Business = new BusinessParametersDto
            {
                MaxBooks = business.MaxBooks,
                LoanDays = business.LoanDays,
                FineRate = business.FineRate,
                ReserveHours = business.ReserveHours
            },
            Smtp = new SmtpSettingsDto
            {
                Server = ReadString(rows, SystemConfigKeys.SmtpHost) ?? string.Empty,
                Port = ReadPort(rows),
                SenderEmail = ReadString(rows, SystemConfigKeys.SmtpSenderEmail) ?? string.Empty,
                EnableSsl = ReadBool(rows, SystemConfigKeys.SmtpEnableSsl) ?? true,
                // Chỉ cho biết đã lưu hay chưa; giá trị (kể cả bản mã hóa) không rời khỏi server.
                IsAppPasswordSet = !string.IsNullOrWhiteSpace(ReadString(rows, SystemConfigKeys.SmtpPasswordEncrypted))
            }
        };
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
            return DefaultSmtpPort;
        using var doc = JsonDocument.Parse(json);
        return doc.RootElement.ValueKind == JsonValueKind.Number && doc.RootElement.TryGetInt32(out var port) && port is >= 1 and <= 65535
            ? port
            : throw Invalid(SystemConfigKeys.SmtpPort, "số nguyên 1–65535", json);
    }

    private static InvalidOperationException Invalid(string key, string expected, string json)
        => new($"Cấu hình '{key}' phải là {expected} (giá trị hiện tại: {(key == SystemConfigKeys.SmtpPasswordEncrypted ? "***" : json)}).");
}
