using LIBERO.Api.Auth;
using LIBERO.Api.Data;
using LIBERO.Api.Middleware;
using LIBERO.Contracts.Common;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddLiberoControllers();
builder.Services.AddLiberoAuth(builder.Configuration);
builder.Services.AddLiberoDatabase(builder.Configuration);

var app = builder.Build();

// Database:Initialization=Migrate áp dụng migration lúc khởi động (mặc định None, xem DatabaseExtensions).
await app.Services.InitializeLiberoDatabaseAsync();

// Đặt đầu pipeline và trước xác thực: bắt ngoại lệ, đổi 401/403/404… thành ApiError (BE-004).
app.UseLiberoErrorHandling();
app.UseAuthentication();
app.UseAuthorization();

// Điểm kiểm tra sống cho CI/hạ tầng (BE-401 sẽ mở rộng). Không phải endpoint nghiệp vụ nên không nằm trong Contracts.
app.MapGet("/health", () => Results.Ok(new { status = "ok", contractVersion = ContractVersion.Current }))
    .AllowAnonymous();

app.MapControllers();

app.Run();

// Cho phép WebApplicationFactory<Program> trong tests/LIBERO.Api.Tests.
public partial class Program { }
