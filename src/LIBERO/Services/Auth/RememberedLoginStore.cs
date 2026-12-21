using System.IO;
using System.Text.Json;

namespace LIBERO.Services.Auth;

/// <summary>
/// Nơi lưu tên đăng nhập cho "Ghi nhớ đăng nhập" (FR-AUTH-04). Chỉ lưu tên đăng nhập (mã người dùng hoặc email đã nhập),
/// không bao giờ lưu mật khẩu hay token.
/// </summary>
public interface IRememberedLoginStore
{
    /// <summary>Tên đăng nhập đã ghi nhớ, hoặc null nếu chưa có.</summary>
    string? Load();

    void Save(string userName);

    void Clear();
}

/// <summary>Lưu vào <c>%LOCALAPPDATA%\LIBERO\remembered-login.json</c> của tài khoản Windows đang dùng.</summary>
public sealed class FileRememberedLoginStore : IRememberedLoginStore
{
    private readonly string _path;

    public FileRememberedLoginStore(string? path = null)
    {
        _path = path ?? Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "LIBERO", "remembered-login.json");
    }

    public string? Load()
    {
        try
        {
            if (!File.Exists(_path))
            {
                return null;
            }

            var data = JsonSerializer.Deserialize<Data>(File.ReadAllText(_path));
            return string.IsNullOrWhiteSpace(data?.UserName) ? null : data.UserName.Trim();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException)
        {
            // File hỏng hoặc không đọc được: coi như chưa ghi nhớ, không chặn đăng nhập.
            return null;
        }
    }

    public void Save(string userName)
    {
        if (string.IsNullOrWhiteSpace(userName))
        {
            Clear();
            return;
        }

        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(_path)!);
            File.WriteAllText(_path, JsonSerializer.Serialize(new Data(userName.Trim())));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // Không ghi được thì bỏ qua: ghi nhớ đăng nhập chỉ là tiện ích.
        }
    }

    public void Clear()
    {
        try
        {
            if (File.Exists(_path))
            {
                File.Delete(_path);
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
        }
    }

    private sealed record Data(string UserName);
}
