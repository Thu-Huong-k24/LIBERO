using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace LIBERO.Api.Data;

/// <summary>
/// Dùng cho <c>dotnet ef</c> (tạo migration không cần chạy ứng dụng, không cần Jwt:Key). Tạo migration không kết nối DB;
/// lệnh cần DB (<c>database update</c>) đọc <c>LIBERO_DESIGN_CONNECTION</c>. Không chứa secret thật.
/// </summary>
internal sealed class DesignTimeDbContextFactory : IDesignTimeDbContextFactory<LiberoDbContext>
{
    public LiberoDbContext CreateDbContext(string[] args)
    {
        var connectionString = Environment.GetEnvironmentVariable("LIBERO_DESIGN_CONNECTION")
            ?? "Host=localhost;Port=5433;Database=libero_design;Username=libero";
        var options = new DbContextOptionsBuilder<LiberoDbContext>().UseNpgsql(connectionString).Options;
        return new LiberoDbContext(options);
    }
}
