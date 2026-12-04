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
- **Kiểm `UserStatus` mỗi request (BE-003 phần 2, D-27):** hook `OnTokenValidated` (`Auth/AccountStatusGuard.cs`) đọc `users.status` và `users.role` qua `IAccountStatusReader` cho **mọi** request mang token hợp lệ, không cache, nên khóa tài khoản có hiệu lực ở request kế tiếp (BR-28). Tài khoản `Locked` → 403 `ACCOUNT_LOCKED`; tài khoản không còn → 401; lỗi khi đọc DB → 500 (đóng, không cho qua khi không kiểm chứng được). Endpoint `[AllowAnonymous]` không bị ảnh hưởng; token sai chữ ký/hết hạn bị loại trước đó và không chạm DB. Test thay `IAccountStatusReader` bằng `FakeAccountStatusReader` để không cần DB.
- **Vai trò trong token phải khớp `users.role` (BR-34):** cùng hook đó so claim `role` với `users.role` (cùng một truy vấn, lấy thêm cột). Khác nhau (nâng hay hạ quyền đều vậy) → 401, không có mã lỗi riêng; client đăng nhập lại để nhận token đúng vai trò. Khóa tài khoản được xét trước vai trò (403 `ACCOUNT_LOCKED`). Hệ quả: token có claim `role` ngoài enum cũng bị 401 thay vì 403 như trước.

## Cơ sở dữ liệu và EF Core (BE-002)

`LiberoDbContext` (`Data/`) có 15 entity khớp `database/scripts/0001_init_schema.sql` (schema chuẩn). Khóa BIGINT ↔ `long` (Contracts dùng `int`; adapter đổi kiểu có kiểm tràn); enum lưu chuỗi đúng giá trị CHECK của SQL; thời gian là `DateTimeOffset` UTC (`timestamptz`, Npgsql từ chối offset khác 0).

- **Cấu hình:** `Data/Configurations/`, mỗi bảng khai báo tường minh tên ràng buộc, index một phần, thứ tự DESC, CHECK và default giống script. `DefaultSql(...)` giữ default trong DDL nhưng luôn ghi giá trị của entity (tránh lỗi EF coi `false`/enum đầu tiên là "chưa gán" rồi để DB điền `TRUE`). Cột `*_at` để trống (`default`) thì DB gán `CURRENT_TIMESTAMP`; `ReservationCode`/`LoanCode` để trống thì DB sinh `RS-xxxx`/`TX-xxxx`.
- **Phần EF không mô hình hóa được**, có trong migration `InitialSchema` bằng SQL thô: index biểu thức `lower(category_name)`/`lower(title)`, khóa ngoại composite `fk_loans_reservation_match` (tham chiếu cột nullable), hàm và trigger `audit_logs` chỉ-thêm (BR-36). Hai điểm lệch cố ý so với script mà catalog không phân biệt được: các `UNIQUE` là unique index thay vì unique constraint (trừ `uq_book_copies_id_book`), và `Loan.ReservationId` không có navigation property.
- **Khóa hàng** (`Data/RowLockExtensions.cs`): `LockBookCopiesAsync`, `LockCopiesOfBookAsync`, `LockBooksAsync`, `LockReservationAsync`, `LockLoanAsync`. Luôn sắp tăng dần và `ORDER BY` cùng khóa; thứ tự toàn hệ thống **bản sao → đơn/phiếu → đầu sách** (BR-38, BR-39). Phải gọi trong transaction đang mở (ngoài transaction ném `InvalidOperationException`). Thực thể đã được EF theo dõi được nạp lại sau khi khóa, nên khóa **trước** khi sửa.

### Cấu hình và khởi tạo

`ConnectionStrings:Default` lấy từ user-secrets/biến môi trường (xem trên). `Database:Initialization`: `None` (mặc định) hoặc `Migrate` (áp migration lúc khởi động). **DB dev tạo từ `docker compose` đã có sẵn schema từ script SQL** (không có `__EFMigrationsHistory`), nên dùng `None`; `Migrate` chỉ dùng cho DB trống.

### Migration

```powershell
dotnet tool restore                                  # cài dotnet-ef 10.0.15 theo dotnet-tools.json
dotnet dotnet-ef migrations add <Ten> --project src/LIBERO.Api --output-dir Data/Migrations
$env:LIBERO_DESIGN_CONNECTION = "Host=localhost;Port=5433;Database=<db trống>;Username=libero;Password=<mật khẩu dev>"
dotnet dotnet-ef database update --project src/LIBERO.Api
```

Sửa schema = sửa script SQL **và** entity/cấu hình **và** thêm migration. Test `SchemaParityTests` tạo hai DB trống (một từ script, một từ migration) rồi so catalog PostgreSQL (cột, khóa chính/ngoại, CHECK, index, sequence, trigger, hàm); lệch là fail. `HasNoPendingChanges` fail nếu mô hình khác snapshot.

### Test cần Docker

`dotnet test tests/LIBERO.Api.Tests` dùng Testcontainers (`postgres:16-alpine`, cùng bản với `docker-compose.yml`): cần Docker Desktop đang chạy. Fixture dùng chung ở `tests/LIBERO.Api.Tests/Infrastructure/PostgresFixture.cs` (`CreateMigratedDatabaseAsync`, `CreateScriptDatabaseAsync`), dữ liệu mẫu ở `Seed.cs`.

### Test harness (BE-005)

Trong `tests/LIBERO.Api.Tests/Infrastructure/`:

| Thành phần | Dùng để |
|---|---|
| `PostgresFixture` | Container PostgreSQL thật (Testcontainers), tạo DB riêng cho mỗi nhóm test, từ migration hoặc từ script SQL |
| `ApiFactory` | Host API không cần DB; `AccountStatus` (reader giả) điều khiển trạng thái tài khoản |
| `PostgresApiFactory` | Host API nối PostgreSQL thật, hook D-27 đọc DB thật; dùng cho test end-to-end, kiểm quyền theo chủ sở hữu, tranh chấp |
| `HttpClient.AsRole(role, userId)` / `Anonymous()` | Token thật theo vai trò và người dùng |
| `Seed` | Dữ liệu mẫu (người dùng, sách + bản sao, đơn, phiếu) với khóa duy nhất ngẫu nhiên |
| `Concurrent.RunTogetherAsync` / `SendTogetherAsync` | Chạy N thao tác **cùng lúc** (cổng mở một lần cho tất cả) cho test "hai request → đúng một thành công, một nhận 409" |

Mẫu test tranh chấp:

```csharp
var responses = await Concurrent.SendTogetherAsync(
    () => readerA.PostAsJsonAsync("/api/reservations", request),
    () => readerB.PostAsJsonAsync("/api/reservations", request));
Assert.Single(responses, r => r.StatusCode == HttpStatusCode.Created);
Assert.Single(responses, r => r.StatusCode == HttpStatusCode.Conflict);
```

## Mượn sách (BE-302 phần logic)

- `Loans/LoanService`: `CheckEligibilityAsync` ("Kiểm tra thẻ", D-04, 409 kèm mã) và `CreateAsync` (lập phiếu cho cả giỏ trong **một** transaction, UC-10). Trên `ILoanRepository` (chưa có bản DB; test dùng `InMemoryReservationRepository` cài cả hai interface trên cùng dữ liệu).
- **Thứ tự khóa:** độc giả → bản sao (BookCopyId tăng dần) → đơn đặt giữ → đầu sách (BookId tăng dần). Khóa độc giả (`FOR NO KEY UPDATE`) là bổ sung của BE-302: khóa bản sao không chặn được hai phiếu mượn các bản *khác nhau* của cùng một độc giả cùng vượt hạn mức BR-01.
- Mượn từ đơn đặt giữ (BR-13, D-03): bản `Reserved` chỉ mượn được khi đơn đang mở là `Confirmed`, đúng độc giả, chưa quá `ExpiresAt` (đúng `ExpiresAt` vẫn được); khi đó đơn → `Completed`, bản sao `Reserved → Borrowed`, **không** trừ tồn lần hai (BR-09). Mọi trường hợp khác là 409 `COPY_NOT_AVAILABLE`.
- Phiếu `Borrowed` đã quá `DueDate` theo ngày lịch Việt Nam được tính là quá hạn dù job chưa đánh dấu (BR-17), nên không mượn tiếp được.
- Giỏ rỗng, trùng bản sao hoặc mã thẻ trống là lỗi dữ liệu vào (`ArgumentException`): endpoint phải trả 400 kèm `FieldErrors` trước khi gọi service.
- Chưa có: endpoint, bản repository EF, Audit Log (BR-36), test đồng thời trên PostgreSQL (BE-311).

