using System.Globalization;
using System.IO;
using System.Text.Json;

namespace LIBERO.Config;

/// <summary>
/// Cấu hình kết nối API (FE-001) và cờ chọn mock/API theo nhóm. Mặc định mọi cờ <b>tắt</b>: giao diện chạy bằng mock
/// như trước. Bật một nhóm khi lát cắt tương ứng đã nối xong (xem <c>docs/BACKEND_PRODUCT_BACKLOG.md</c> §3.0).
/// <para>
/// Nguồn: tệp <c>libero.settings.json</c> cạnh tệp chạy (tùy chọn, không commit) dạng
/// <c>{ "Api": { "BaseUrl": "http://localhost:5080", "UseAuth": true } }</c>, rồi biến môi trường
/// <c>Api__BaseUrl</c>, <c>Api__UseAuth</c>… (biến môi trường thắng). Giá trị sai (cờ không phải true/false, URL không hợp lệ)
/// làm ứng dụng báo lỗi ngay thay vì lặng lẽ chạy mock.
/// </para>
/// </summary>
public sealed class ApiOptions
{
    public const string SettingsFileName = "libero.settings.json";
    public const string DefaultBaseUrl = "http://localhost:5080/";

    private const string Section = "Api";
    private const string EnvPrefix = "Api__";

    public string BaseUrl { get; init; } = DefaultBaseUrl;

    public int TimeoutSeconds { get; init; } = 30;

    public bool UseAuth { get; init; }
    public bool UseCatalog { get; init; }
    public bool UseBooks { get; init; }
    public bool UseReservations { get; init; }
    public bool UseLoans { get; init; }
    public bool UseUsers { get; init; }
    public bool UseConfig { get; init; }
    public bool UseReports { get; init; }
    public bool UseNotifications { get; init; }

    public bool AnyEnabled => UseAuth || UseCatalog || UseBooks || UseReservations || UseLoans || UseUsers || UseConfig || UseReports || UseNotifications;

    public Uri BaseUri => new(BaseUrl, UriKind.Absolute);

    /// <param name="settingsPath">Đường dẫn tệp JSON; null hoặc không tồn tại thì bỏ qua.</param>
    /// <param name="getEnvironmentVariable">Thường là <c>Environment.GetEnvironmentVariable</c>; truyền giả trong test.</param>
    public static ApiOptions Load(string? settingsPath, Func<string, string?>? getEnvironmentVariable = null)
    {
        var values = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        ReadFile(settingsPath, values);

        var env = getEnvironmentVariable ?? (_ => null);
        foreach (var key in Keys)
        {
            var fromEnv = env(EnvPrefix + key);
            if (!string.IsNullOrWhiteSpace(fromEnv))
                values[key] = fromEnv.Trim();
        }

        return new ApiOptions
        {
            BaseUrl = NormalizeBaseUrl(values.GetValueOrDefault(nameof(BaseUrl), DefaultBaseUrl)),
            TimeoutSeconds = ParseTimeout(values.GetValueOrDefault(nameof(TimeoutSeconds))),
            UseAuth = ParseFlag(values, nameof(UseAuth)),
            UseCatalog = ParseFlag(values, nameof(UseCatalog)),
            UseBooks = ParseFlag(values, nameof(UseBooks)),
            UseReservations = ParseFlag(values, nameof(UseReservations)),
            UseLoans = ParseFlag(values, nameof(UseLoans)),
            UseUsers = ParseFlag(values, nameof(UseUsers)),
            UseConfig = ParseFlag(values, nameof(UseConfig)),
            UseReports = ParseFlag(values, nameof(UseReports)),
            UseNotifications = ParseFlag(values, nameof(UseNotifications))
        };
    }

    private static readonly string[] Keys =
    [
        nameof(BaseUrl), nameof(TimeoutSeconds), nameof(UseAuth), nameof(UseCatalog), nameof(UseBooks),
        nameof(UseReservations), nameof(UseLoans), nameof(UseUsers), nameof(UseConfig), nameof(UseReports),
        nameof(UseNotifications)
    ];

    private static void ReadFile(string? path, Dictionary<string, string> values)
    {
        if (string.IsNullOrWhiteSpace(path) || !File.Exists(path))
            return;

        try
        {
            using var document = JsonDocument.Parse(File.ReadAllText(path));
            if (!document.RootElement.TryGetProperty(Section, out var api) || api.ValueKind != JsonValueKind.Object)
                return;

            foreach (var property in api.EnumerateObject())
            {
                values[property.Name] = property.Value.ValueKind switch
                {
                    JsonValueKind.True => "true",
                    JsonValueKind.False => "false",
                    JsonValueKind.String => property.Value.GetString() ?? string.Empty,
                    JsonValueKind.Number => property.Value.GetRawText(),
                    _ => throw new FormatException($"Giá trị của '{Section}:{property.Name}' phải là chuỗi, số hoặc true/false.")
                };
            }
        }
        catch (JsonException ex)
        {
            throw new InvalidOperationException($"Tệp cấu hình '{path}' không phải JSON hợp lệ: {ex.Message}", ex);
        }
    }

    private static bool ParseFlag(Dictionary<string, string> values, string key)
    {
        if (!values.TryGetValue(key, out var raw) || string.IsNullOrWhiteSpace(raw))
            return false;
        return raw.Trim().ToLowerInvariant() switch
        {
            "true" or "1" => true,
            "false" or "0" => false,
            _ => throw new FormatException($"Cờ '{Section}:{key}' phải là true hoặc false, không phải '{raw}'.")
        };
    }

    private static int ParseTimeout(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw))
            return 30;
        if (int.TryParse(raw, NumberStyles.None, CultureInfo.InvariantCulture, out var seconds) && seconds is >= 1 and <= 600)
            return seconds;
        throw new FormatException($"'{Section}:{nameof(TimeoutSeconds)}' phải là số giây từ 1 đến 600, không phải '{raw}'.");
    }

    private static string NormalizeBaseUrl(string raw)
    {
        if (!Uri.TryCreate(raw.Trim(), UriKind.Absolute, out var uri) || uri.Scheme is not ("http" or "https"))
            throw new FormatException($"'{Section}:{nameof(BaseUrl)}' phải là URL http/https tuyệt đối, không phải '{raw}'.");

        // Đường dẫn tương đối của ApiClient ("api/...") chỉ ghép đúng khi BaseAddress kết thúc bằng "/".
        var text = uri.AbsoluteUri;
        return text.EndsWith('/') ? text : text + "/";
    }
}
