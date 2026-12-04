namespace LIBERO.Services.Api;

/// <summary>Nơi giữ access token của phiên hiện tại. <see cref="BearerTokenHandler"/> đọc từ đây ở mỗi request.</summary>
public interface ITokenStore
{
    string? Token { get; }

    void Set(string token);

    void Clear();
}

/// <summary>Token chỉ giữ trong bộ nhớ (tắt "ghi nhớ đăng nhập"). Lưu bằng DPAPI khi bật ghi nhớ là việc của FE-101 (D-12).</summary>
public sealed class InMemoryTokenStore : ITokenStore
{
    private volatile string? _token;

    public string? Token => _token;

    public void Set(string token)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(token);
        _token = token;
    }

    public void Clear() => _token = null;
}
