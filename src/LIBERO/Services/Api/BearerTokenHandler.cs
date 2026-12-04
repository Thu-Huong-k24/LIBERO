using System.Net.Http;
namespace LIBERO.Services.Api;

/// <summary>
/// Gắn <c>Authorization: Bearer</c> vào request tới API. Chỉ gắn khi đích là chính máy chủ API (cùng scheme, host, cổng),
/// để không làm lộ token nếu ai đó truyền URL tuyệt đối tới nơi khác; không ghi đè Authorization đã có sẵn.
/// </summary>
public sealed class BearerTokenHandler(ITokenStore tokens, Uri apiBase, HttpMessageHandler inner) : DelegatingHandler(inner)
{
    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        var token = tokens.Token;
        if (!string.IsNullOrEmpty(token) && request.Headers.Authorization is null && IsApiHost(request.RequestUri))
            request.Headers.Authorization = new("Bearer", token);

        return base.SendAsync(request, cancellationToken);
    }

    private bool IsApiHost(Uri? target)
        => target is { IsAbsoluteUri: true }
           && target.Scheme == apiBase.Scheme
           && string.Equals(target.Host, apiBase.Host, StringComparison.OrdinalIgnoreCase)
           && target.Port == apiBase.Port;
}
