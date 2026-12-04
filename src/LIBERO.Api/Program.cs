using LIBERO.Contracts.Common;

var builder = WebApplication.CreateBuilder(args);

var app = builder.Build();

// Điểm kiểm tra sống cho CI/hạ tầng (BE-401 sẽ mở rộng). Không phải endpoint nghiệp vụ nên không nằm trong Contracts.
app.MapGet("/health", () => Results.Ok(new { status = "ok", contractVersion = ContractVersion.Current }));

app.Run();

// Cho phép WebApplicationFactory<Program> trong tests/LIBERO.Api.Tests.
public partial class Program { }
