# LIBERO.Api

ASP.NET Core API (`net10.0`) cho LIBERO. Hợp đồng FE↔BE là `src/LIBERO.Contracts` (không tự đổi DTO/route/mã lỗi).

## Chạy cục bộ

```powershell
docker compose up -d          # PostgreSQL dev, cổng 5433
dotnet run --project src/LIBERO.Api
```

## Secret (không commit)

Dùng user-secrets (hoặc biến môi trường `Jwt__Key`, `ConnectionStrings__Default`):

```powershell
cd src/LIBERO.Api
dotnet user-secrets set "ConnectionStrings:Default" "Host=localhost;Port=5433;Database=libero;Username=libero;Password=libero_dev"
dotnet user-secrets set "Jwt:Key" "<chuỗi ngẫu nhiên >= 32 ký tự>"
```

## Gói đã kiểm tra trên net10.0 (D-A2)

EF Core 10.0.15, Npgsql.EntityFrameworkCore.PostgreSQL 10.0.4, JwtBearer 10.0.15, BCrypt.Net-Next 4.2.0.
Gói 11.x chỉ hỗ trợ net11.0, **ghim 10.x**, đừng nâng lên 11.x khi chưa đổi TFM.
