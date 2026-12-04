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

## Quy ước lỗi và JSON (BE-004)

- Service ném `ApiException` (`NotFound`, `Conflict(code, message)`, `Validation`, `Forbidden`, `BadGateway`…); `ExceptionHandlingMiddleware` đổi thành `ApiError` đúng mã HTTP. `Code` luôn là hằng trong `ApiErrorCodes`, không dùng chuỗi tự do.
- 401/403/404/405/415 do framework sinh ra (thân rỗng) cũng được `UseStatusCodePages` đổi thành `ApiError`. `[ApiController]` **không** tự sinh `ProblemDetails` (`SuppressMapClientErrors = true`).
- 400: `FieldErrors` có khóa là tên trường **PascalCase như DTO** (`Email`, `Items[0].BookCopyId`). DTO dùng `required` nên thiếu trường được tách thành lỗi theo từng trường. Lỗi không gắn được với trường nào (thân rỗng, JSON hỏng) dùng khóa `Body`.
- Thông báo DataAnnotations/binding mặc định tiếng Anh được thay bằng tiếng Việt ở tầng API (`VietnameseValidationMetadataProvider`); Contracts không đổi.
- 500: chỉ trả thông báo chung, chi tiết ngoại lệ chỉ ghi log.
- JSON: camelCase; enum là chuỗi PascalCase nhờ `JsonStringEnumConverter` trên từng enum trong Contracts (có test bảo vệ); khóa dictionary không bị đổi kiểu chữ.

## JWT và phân quyền (BE-003 phần 1)

- HS256, claim `sub` (UserId), `role` (`Reader|Librarian|Admin`), `jti`; thời hạn `Jwt:AccessTokenMinutes` (mặc định 480), `Jwt:ClockSkewSeconds` mặc định 5. Chỉ chấp nhận HS256; kiểm issuer, audience, hạn, chữ ký.
- `Jwt:Key` bắt buộc, tối thiểu 32 byte; thiếu hoặc quá ngắn thì ứng dụng **không khởi động** (có thông báo hướng dẫn user-secrets).
- Mặc định mọi endpoint cần JWT (fallback policy): endpoint công khai phải ghi `[AllowAnonymous]`. Hệ quả: route không tồn tại mà **không có token** trả 401 (không lộ danh sách route), có token trả 404.
- Policy: `ReaderOnly`, `LibrarianOnly`, `AdminOnly`, `ReaderOrLibrarian`, `LibrarianOrAdmin`, `AnyRole` (`Auth/Policies.cs`). Danh tính lấy qua `ICurrentUser`, request không nhận `UserId`.
- **Chưa làm (BE-003 phần 2):** hook `OnTokenValidated` kiểm `UserStatus == Active` (D-27, 403 `ACCOUNT_LOCKED`), cần `DbContext` của BE-002.
