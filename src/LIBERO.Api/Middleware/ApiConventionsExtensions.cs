using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Mvc;

namespace LIBERO.Api.Middleware;

public static class ApiConventionsExtensions
{
    /// <summary>
    /// Controller + quy ước JSON + 400 → <c>FieldErrors</c> + thông báo tiếng Việt cho lỗi nhập liệu (BE-004).
    /// </summary>
    public static IMvcBuilder AddLiberoControllers(this IServiceCollection services)
    {
        // Minimal API (WriteAsJsonAsync trong middleware lỗi) và MVC dùng hai bộ JsonOptions riêng: cấu hình cả hai.
        services.ConfigureHttpJsonOptions(o => ApiJson.Apply(o.SerializerOptions));

        return services
            .AddControllers(o =>
            {
                o.ModelMetadataDetailsProviders.Add(new VietnameseValidationMetadataProvider());
                VietnameseValidationMetadataProvider.ConfigureBindingMessages(o.ModelBindingMessageProvider);
            })
            .AddJsonOptions(o => ApiJson.Apply(o.JsonSerializerOptions))
            .ConfigureApiBehaviorOptions(o =>
            {
                o.InvalidModelStateResponseFactory = ModelStateErrorFactory.Create;
                // Không để [ApiController] tự sinh ProblemDetails cho 4xx rỗng: UseStatusCodePages sẽ ghi ApiError.
                o.SuppressMapClientErrors = true;
            });
    }

    /// <summary>
    /// Đặt đầu pipeline: bắt ngoại lệ, và biến mọi phản hồi lỗi không có thân (401/403/404/405…) thành
    /// <c>ApiError</c>. Phải đứng trước UseAuthentication/UseAuthorization.
    /// </summary>
    public static IApplicationBuilder UseLiberoErrorHandling(this IApplicationBuilder app)
    {
        app.UseMiddleware<ExceptionHandlingMiddleware>();
        app.UseStatusCodePages(context => ApiErrorWriter.WriteForStatusAsync(context.HttpContext));
        return app;
    }
}
