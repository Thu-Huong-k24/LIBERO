using LIBERO.Api.Admin;
using LIBERO.Api.Accounts;
using LIBERO.Api.Auditing;
using LIBERO.Api.Catalog;
using LIBERO.Api.Data;
using LIBERO.Api.Jobs;
using LIBERO.Api.Loans;
using LIBERO.Api.Middleware;
using LIBERO.Api.Notifications;
using LIBERO.Api.Reports;
using LIBERO.Api.Reservations;
using LIBERO.Api.Security;
using LIBERO.Contracts.Common;

var builder = WebApplication.CreateBuilder(args);

// TestServer chạy dưới tài khoản không có quyền ghi Windows Event Log. Nếu giữ
// provider này, một lỗi HTTP/validation mong đợi có thể bị che bởi lỗi quyền
// Event Log, làm sai kết quả test. Production/Development không bị ảnh hưởng.
if (builder.Environment.IsEnvironment("Testing"))
    builder.Logging.ClearProviders();

builder.Services.AddLiberoControllers();
builder.Services.AddLiberoSecurity(builder.Configuration);
builder.Services.AddLiberoAccounts();
builder.Services.AddLiberoDatabase(builder.Configuration);
builder.Services.AddLiberoAuditing();
builder.Services.AddLiberoNotifications();
builder.Services.AddLiberoAdmin();
builder.Services.AddLiberoCatalog(builder.Configuration);
builder.Services.AddLiberoReservations();
builder.Services.AddLiberoLoans();
builder.Services.AddLiberoReports();
builder.Services.AddLiberoJobs(builder.Configuration);
builder.Services.AddLiberoForwardedHeaders(builder.Configuration);
builder.Services.AddLiberoRateLimiting(builder.Configuration);

var app = builder.Build();

// Database:Initialization=Migrate áp dụng migration lúc khởi động (mặc định None, xem DatabaseExtensions).
await app.Services.InitializeLiberoDatabaseAsync();

// D-A5: tạo Admin đầu tiên từ LIBERO_BOOTSTRAP_ADMIN_EMAIL/PASSWORD nếu chưa có Admin; không đặt biến thì không làm gì.
await app.Services.BootstrapLiberoAdminAsync();

// Đặt đầu pipeline và trước xác thực: bắt ngoại lệ, đổi 401/403/404… thành ApiError (BE-004).
app.UseLiberoErrorHandling();
// Phục vụ ảnh bìa đã tải lên (/covers/...) không yêu cầu JWT.
app.UseLiberoCoverStorage();
// Thứ tự: IP thật (forwarded headers) → giới hạn tần suất → xác thực, để request bị chặn không tốn truy vấn DB của hook D-27.
app.UseLiberoForwardedHeaders();
app.UseRateLimiter();
app.UseAuthentication();
app.UseAuthorization();

// Điểm kiểm tra sống cho CI/hạ tầng (BE-401 sẽ mở rộng). Không phải endpoint nghiệp vụ nên không nằm trong Contracts.
app.MapGet("/health", () => Results.Ok(new { status = "ok", contractVersion = ContractVersion.Current }))
    .AllowAnonymous();

app.MapControllers();

app.Run();

// Cho phép WebApplicationFactory<Program> trong tests/LIBERO.Api.Tests.
public partial class Program { }
