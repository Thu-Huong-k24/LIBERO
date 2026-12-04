using System.Globalization;
using System.Threading.RateLimiting;
using LIBERO.Contracts.Common;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Extensions.Options;

namespace LIBERO.Api.Middleware;

/// <summary>Tên policy giới hạn tần suất. Gắn bằng <c>[EnableRateLimiting(RateLimitPolicies.PublicAuth)]</c>.</summary>
public static class RateLimitPolicies
{
    /// <summary>Endpoint công khai dễ bị dò mật khẩu/OTP: đăng nhập, yêu cầu OTP, đặt lại mật khẩu, đăng ký.</summary>
    public const string PublicAuth = "public-auth";
}

/// <summary>Cấu hình mục <c>RateLimiting:PublicAuth</c>: tối đa <see cref="PermitLimit"/> request mỗi <see cref="WindowSeconds"/> giây cho mỗi địa chỉ IP.</summary>
public sealed class PublicAuthRateLimitOptions
{
    public const string Section = "RateLimiting:PublicAuth";

    public int PermitLimit { get; set; } = 10;
    public int WindowSeconds { get; set; } = 60;
}

public static class RateLimitingExtensions
{
    /// <summary>
    /// Giới hạn tần suất cho endpoint công khai (BR-28/BR-31: chống dò mật khẩu và OTP). Vượt giới hạn → 429 <see cref="ApiError"/>
    /// kèm <c>Retry-After</c> (giây). Chỉ endpoint gắn policy mới bị giới hạn; endpoint cần đăng nhập không bị ảnh hưởng.
    /// Khóa theo IP kết nối; sau reverse proxy phải bật <c>ForwardedHeaders</c> (xem <see cref="ForwardedHeadersExtensions"/>)
    /// nếu không mọi người dùng dùng chung một bộ đếm của proxy.
    /// </summary>
    public static IServiceCollection AddLiberoRateLimiting(this IServiceCollection services, IConfiguration configuration)
    {
        // Đọc cấu hình qua IOptions (lười) thay vì GetSection ngay lúc đăng ký, để cấu hình ghi đè của host (test, môi trường) có hiệu lực.
        services.AddOptions<PublicAuthRateLimitOptions>()
            .Bind(configuration.GetSection(PublicAuthRateLimitOptions.Section))
            .Validate(o => o.PermitLimit >= 1 && o.WindowSeconds >= 1,
                $"{PublicAuthRateLimitOptions.Section}: PermitLimit và WindowSeconds phải lớn hơn 0.")
            .ValidateOnStart();

        services.AddRateLimiter(limiter =>
        {
            limiter.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
            limiter.AddPolicy(RateLimitPolicies.PublicAuth, context =>
            {
                var options = context.RequestServices.GetRequiredService<IOptions<PublicAuthRateLimitOptions>>().Value;
                return RateLimitPartition.GetFixedWindowLimiter(
                    context.Connection.RemoteIpAddress?.ToString() ?? "unknown",
                    _ => new FixedWindowRateLimiterOptions
                    {
                        PermitLimit = options.PermitLimit,
                        Window = TimeSpan.FromSeconds(options.WindowSeconds),
                        QueueLimit = 0,
                        AutoReplenishment = true
                    });
            });

            limiter.OnRejected = async (rejected, ct) =>
            {
                var http = rejected.HttpContext;
                if (rejected.Lease.TryGetMetadata(MetadataName.RetryAfter, out var retryAfter))
                    http.Response.Headers.RetryAfter = Math.Ceiling(retryAfter.TotalSeconds)
                        .ToString(CultureInfo.InvariantCulture);

                await ApiErrorWriter.WriteAsync(http, new ApiError
                {
                    Status = StatusCodes.Status429TooManyRequests,
                    Message = ApiMessages.TooManyRequests
                });
            };
        });

        return services;
    }
}
