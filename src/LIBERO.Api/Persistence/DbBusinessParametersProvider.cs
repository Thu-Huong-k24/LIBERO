using System.Text.Json;
using LIBERO.Api.Data;
using LIBERO.Api.Domain;
using Microsoft.EntityFrameworkCore;

namespace LIBERO.Api.Persistence;

/// <summary>
/// Đọc tham số nghiệp vụ từ bảng <c>system_configs</c> (BR-35, D-32). Đọc trực tiếp mỗi lần gọi
/// (không cache) để cấu hình mới có hiệu lực ngay cho các giao dịch sau.
/// </summary>
public sealed class DbBusinessParametersProvider(LiberoDbContext db) : IBusinessParametersProvider
{
    private const string MaxBooksKey = SystemConfigKeys.MaxBooks;
    private const string LoanDaysKey = SystemConfigKeys.LoanDays;
    private const string FineRateKey = SystemConfigKeys.FineRate;
    private const string ReserveHoursKey = SystemConfigKeys.ReserveHours;

    private static readonly string[] Keys = [MaxBooksKey, LoanDaysKey, FineRateKey, ReserveHoursKey];

    public async Task<BusinessParameters> GetAsync(CancellationToken ct = default)
    {
        var rows = await db.SystemConfigs
            .AsNoTracking()
            .Where(c => Keys.Contains(c.ConfigKey))
            .Select(c => new { c.ConfigKey, c.ConfigValue })
            .ToListAsync(ct);

        var defaults = BusinessParameters.Default;
        var maxBooks = defaults.MaxBooks;
        var loanDays = defaults.LoanDays;
        var fineRate = defaults.FineRate;
        var reserveHours = defaults.ReserveHours;

        foreach (var row in rows)
        {
            switch (row.ConfigKey)
            {
                case MaxBooksKey:
                    maxBooks = ParsePositiveInt(row.ConfigKey, row.ConfigValue);
                    break;
                case LoanDaysKey:
                    loanDays = ParsePositiveInt(row.ConfigKey, row.ConfigValue);
                    break;
                case FineRateKey:
                    fineRate = ParsePositiveDecimal(row.ConfigKey, row.ConfigValue);
                    break;
                case ReserveHoursKey:
                    reserveHours = ParsePositiveInt(row.ConfigKey, row.ConfigValue);
                    break;
            }
        }

        return new BusinessParameters
        {
            MaxBooks = maxBooks,
            LoanDays = loanDays,
            FineRate = fineRate,
            ReserveHours = reserveHours
        };
    }

    public static int ParsePositiveInt(string key, string json)
    {
        using var doc = JsonDocument.Parse(json);
        if (doc.RootElement.ValueKind != JsonValueKind.Number
            || !doc.RootElement.TryGetDecimal(out var dec)
            || dec <= 0m
            || dec != decimal.Truncate(dec)
            || dec > int.MaxValue)
        {
            throw new InvalidOperationException($"Tham số cấu hình '{key}' phải là số nguyên dương (giá trị hiện tại: {json}).");
        }
        return (int)dec;
    }

    public static decimal ParsePositiveDecimal(string key, string json)
    {
        using var doc = JsonDocument.Parse(json);
        if (doc.RootElement.ValueKind != JsonValueKind.Number || !doc.RootElement.TryGetDecimal(out var value) || value <= 0m)
            throw new InvalidOperationException($"Tham số cấu hình '{key}' phải là số dương (giá trị hiện tại: {json}).");
        return value;
    }
}

