using System.Net;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.Extensions.Options;

namespace LIBERO.Api.Middleware;

/// <summary>Cấu hình mục <c>ForwardedHeaders</c>. Mặc định tắt: tin <c>X-Forwarded-*</c> từ nguồn không rõ cho phép giả mạo IP và né giới hạn tần suất.</summary>
public sealed class ForwardedHeadersSettings
{
    public const string Section = "ForwardedHeaders";

    /// <summary>Bật khi API chạy sau reverse proxy (nginx, load balancer).</summary>
    public bool Enabled { get; set; }

    /// <summary>IP của proxy được tin, ví dụ <c>["10.0.0.5"]</c>.</summary>
    public string[] KnownProxies { get; set; } = [];

    /// <summary>Dải mạng của proxy được tin, dạng CIDR, ví dụ <c>["10.0.0.0/8"]</c>.</summary>
    public string[] KnownNetworks { get; set; } = [];
}

public static class ForwardedHeadersExtensions
{
    /// <summary>
    /// Đọc <c>X-Forwarded-For</c> và <c>X-Forwarded-Proto</c> chỉ từ proxy khai báo trong cấu hình. Bật mà không khai báo proxy nào
    /// thì chỉ tin loopback (mặc định của ASP.NET Core), tức là header từ máy khác vẫn bị bỏ qua.
    /// </summary>
    public static IServiceCollection AddLiberoForwardedHeaders(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddOptions<ForwardedHeadersSettings>().Bind(configuration.GetSection(ForwardedHeadersSettings.Section));
        services.AddOptions<ForwardedHeadersOptions>().Configure<IOptions<ForwardedHeadersSettings>>((o, accessor) =>
        {
            var settings = accessor.Value;
            if (!settings.Enabled)
            {
                o.ForwardedHeaders = ForwardedHeaders.None; // middleware thành no-op
                return;
            }

            o.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;
            if (settings.KnownProxies.Length == 0 && settings.KnownNetworks.Length == 0)
                return;

            o.KnownProxies.Clear();
            o.KnownIPNetworks.Clear();
            foreach (var proxy in settings.KnownProxies)
                o.KnownProxies.Add(IPAddress.Parse(proxy));
            foreach (var network in settings.KnownNetworks)
                o.KnownIPNetworks.Add(System.Net.IPNetwork.Parse(network));
        });
        return services;
    }

    /// <summary>Phải đứng trước <c>UseRateLimiter</c> và trước xác thực để các bước sau thấy IP/scheme thật. Khi tắt cấu hình thì middleware không làm gì.</summary>
    public static IApplicationBuilder UseLiberoForwardedHeaders(this IApplicationBuilder app)
        => app.UseForwardedHeaders();
}
