# Audit SE104 Backend/API để tái sử dụng cho LIBERO

> Ngày: 24/10/2026. **Chỉ khảo sát — không sao chép, sửa, xóa hay tạo code BE trong LIBERO.**
> Chưa build/test source SE104 (môi trường không có `dotnet`), nên mọi nhận định "tương thích" dưới đây là **suy luận từ đọc source**, chưa được xác minh bằng build. Giá trị secret không được ghi lại trong báo cáo.

## 0. Kết luận nhanh

1. **SE104 là hệ quản lý kho nhiều kho (multi-tenant), không phải thư viện.** Phần nghiệp vụ (Warehouse, Product, Note, Supplier, Shift, Infraction, Invitation) **không dùng lại được**; đổi tên `Product → Book` không đủ (xem §5).
2. **Phần hạ tầng có thể mượn rất ít**, chủ yếu là *mẫu* chứ không phải *code nguyên khối*: cấu hình JWT Bearer, BCrypt, sinh token ngẫu nhiên, gửi mail bằng MailKit, mẫu `IEntityTypeConfiguration`, phong cách controller. Mọi thứ khác cần viết lại theo LIBERO.
3. **Nhiều thành phần của SE104 không nên mang sang** vì lỗi bảo mật hoặc không có trong yêu cầu LIBERO: SMTP credential nằm cứng trong source, refresh token không kiểm tra hạn, không có role claim, repository `SaveChanges` từng lệnh (không transaction), Redis/Hangfire/Autofac không được LIBERO yêu cầu, seed user mật khẩu yếu.
4. **Ba quyết định chặn trước khi code:** (a) CSDL (PostgreSQL theo SRS/SDD/Vision, hay SQL Server theo Test Plan và SE104); (b) target framework của API — **.NET 8 và .NET 9 cùng hết hỗ trợ ngày 10/11/2026** (nguồn: Microsoft .NET Blog 29/06/2026), tức 17 ngày nữa; (c) có dùng refresh token hay không (SE104 có, Contracts v2 của LIBERO chưa có).
5. **Khuyến nghị:** tạo `LIBERO.Api` mới (một project, thư mục Controllers/Services/Repositories/Middleware đúng cây mục tiêu), tham chiếu `LIBERO.Contracts`, mượn lại ~8 mẫu nhỏ trong §3, còn lại viết mới theo Phase 1→3.

## 1. Phạm vi và phương pháp

| Mục | Nội dung |
|---|---|
| Đã đọc | `BackendAPI.csproj`, `Program.cs`, `appsettings*.json` (ẩn secret), `launchSettings.json`, toàn bộ `BE.DAL` (entities, DbContext, factory, configurations, repositories, constants), `BE.BLL/Services` (Auth, Token, Email, Cache, Product, Note…), `BE.API/Controllers`, DTO, `Infrastructure/*` (Authorization, Security, RedisCacheDecoration), `Migrations/` (3 file + snapshot), `docs/srs.md` |
| Tìm kiếm có chủ đích | transaction/lock/concurrency token, logging, exception handler, validation, test, HTTPS/HSTS, rate limit |
| LIBERO | Workspace mới nhất (`LIBERO_Workspace_2ea413.zip`): `LIBERO.sln` có 2 project; Contracts **84 file `.cs`** giống bản v2 tôi đã giao (diff rỗng); `src/LIBERO.Contracts/bin/Debug/net8.0/LIBERO.Contracts.dll` chứa kiểu `ReportSummaryDto` và `SystemConfigDto` → v2 **đã build được trên máy bạn** (bằng chứng gián tiếp, tôi không chạy lại) |
| Tài liệu LIBERO | Vision, SRS, BR, UC, SDD, List of Requirements, Test Plan, Test Spec (đã đọc ở các lượt trước) |
| Chưa làm | Không build/chạy SE104; không quét CVE; không đọc sâu `Frontend/` (React/Vite, ngoài phạm vi) |

Quy ước: **[E]** = có bằng chứng trong source (kèm file:dòng); **[R]** = rủi ro suy ra, cần kiểm tra thêm.

## 2. Kiến trúc SE104 thực tế

### 2.1 Cấu trúc và công nghệ

| Hạng mục | Thực tế trong source |
|---|---|
| Số project | **Một** `BackendAPI.csproj` (`Microsoft.NET.Sdk.Web`), không phải 3 project. `BE.API`, `BE.BLL`, `BE.DAL` chỉ là **thư mục + namespace** [E] |
| Target framework | `net9.0` |
| Gói chính | EF Core 9.0.0 (+ SqlServer, Design), JwtBearer 9.0.0, `System.IdentityModel.Tokens.Jwt` 8.16.0, BCrypt.Net-Next 4.1.0, MailKit 4.15.1, AutoMapper 12.0.1, Hangfire 1.8.23 (+ SqlServer), Autofac.Extensions.DependencyInjection 11.0.0, Scrutor 7.0.0, Microsoft.Extensions.Caching.StackExchangeRedis 10.0.5, Microsoft.AspNetCore.OpenApi 9.0.12 |
| CSDL | SQL Server (`UseSqlServer` ở `Program.cs:66`, `AppDbContextFactory.cs:23`; Hangfire storage cũng SQL Server `Program.cs:63`). Connection string trong `appsettings.json`, kiểu Windows/Integrated (không có Password) — không lặp lại giá trị |
| Migrations | 3 file: `initCreate`, `Init`, `AddSampleSeedData`; snapshot dùng `datetime2`, `nvarchar(max)` (đặc thù SQL Server) |
| Phân tầng | Controller → Service (BLL) → `IRepository<T>` (DAL) → `AppDbContext`. **Rò tầng:** entity DAL implement `IEntity` đặt ở namespace BLL; service BLL dùng DTO của `BE.API.DTO` [E] |
| DI | MS DI + Autofac (`RegisterGeneric(Repository<>)` và `RegisterGenericDecorator(GenericCacheDecorator<>)`); Scrutor có trong csproj nhưng **không dùng** [E] |
| Cache | Redis `localhost:6379` cố định trong code (`Program.cs:70–72`); decorator cache theo `GetByIdAsync` mười phút |
| Job nền | Hangfire (`BackgroundJob.Enqueue` gửi mail đăng ký) + `UseHangfireDashboard()` (`Program.cs:137`); cờ `Hangfire:Enabled` trong `appsettings.Development.json` **không được đọc ở đâu** [E] |
| Auth | JwtBearer (issuer/audience/lifetime/signing key đều validate, `ClockSkew = 0`); refresh token lưu DB; BCrypt; OTP + reset token + verify-email token trong DB |
| Phân quyền | Policy động theo `PermissionCode` (`PermissionPolicyProvider`) + `PermissionHandler` truy vấn `WarehouseStaffs/RolePermissions/Permissions` theo `{warehouseId}` trên route |
| Middleware | `JwtMiddleware.cs` **rỗng**; `JwtUtils` **không được gọi**; không có exception handler, không HTTPS redirect/HSTS, không rate limit [E] |
| Validation | Không có DataAnnotations/FluentValidation trong `BE.API/DTO`; `ModelState` không được dùng [E] |
| Logging | Không dùng `ILogger`; 2 chỗ `Console.WriteLine`; `catch` rỗng ở `Program.cs:125` và `ProductService.AddProductAsync` [E] |
| Test | Không có project/file test thật; chỉ scaffold `TestItem*` [E] |
| Controllers | 11 file; route kiểu `api/warehouses/{warehouseId}/...`; 20 dòng `AddScoped` |

### 2.2 Luồng đăng nhập (đọc từ `AuthService`, `TokenService`)

- `LoginAsync`: tìm theo **Email**, `BCrypt.Verify`, tạo access token + refresh token ngẫu nhiên (32 byte, URL-safe), lưu refresh token **dạng thô** vào DB. Không kiểm tra khóa tài khoản/`IsVerified`, không đếm đăng nhập sai [E].
- Access token: claim chỉ có `NameIdentifier` và `sub`; **dòng role bị comment** (`TokenService.cs:29`); hết hạn **3 phút** dùng `DateTime.Now` (giờ máy, không phải UTC) và comment ghi "1 ngày" (`TokenService.cs:41`) [E].
- Refresh: lấy principal từ access token hết hạn, so refresh token trong DB, **cập nhật dòng cũ thay vì thu hồi**, không kiểm tra `ExpiresAt` của refresh token (chỉ gán hạn mới ở `AuthService.cs:206`); không có endpoint logout/thu hồi [E].
- OTP: `RandomNumberGenerator.GetInt32(100000, 999999)`, hiệu lực **15 phút** (`EmailService.cs:40`), lưu **plaintext**; `OTPRepository.GetByEmailAsync` trả `FirstOrDefault` của OTP chưa dùng (không `OrderBy` mới nhất) nên OTP cũ có thể che OTP mới; không giới hạn số lần thử [E].
- Reset: sau OTP trả `ResetToken` ngẫu nhiên (1 giờ, lưu thô) rồi `change-password` bằng token đó — **thiết kế 2 bước khác** `reset-password {email, otp, newPassword}` của LIBERO.

## 3. Kiến trúc LIBERO hiện tại (đối chiếu)

| Hạng mục | LIBERO |
|---|---|
| Solution | `LIBERO.sln` — `src/LIBERO` (WPF, `net8.0-windows`, MaterialDesignThemes 5.1.0), `src/LIBERO.Contracts` (`net8.0`, không package) |
| WPF services | `Dialogs`, `Navigation`, `Notifications` (Mock), `Session` (`DemoSessionContext`), `Theming`, `Toasts`. **Chưa có HttpClient/lớp API** (tìm `HttpClient` trong `src/LIBERO` không có kết quả) |
| Contracts | 84 kiểu (Common, Auth, Users, Books, Loans, Reservations, Reviews, Notifications, Dashboard, Reports, Admin); `ApiError`, `ApiErrorCodes`, `PagedResult<T>`, enum chuỗi, `DateTimeOffset` |
| BE dự kiến | Cây mục tiêu: `src/LIBERO.Api/{Controllers,Services,Repositories,Middleware}`, `database/`, `tests/LIBERO.UnitTests`, `tests/LIBERO.ApiTests` |
| Yêu cầu BE (tài liệu) | SDD/SRS: ASP.NET Core **8**, EF Core **8**, **PostgreSQL**, JWT + RBAC 3 vai trò, `SELECT … FOR UPDATE` (BR-39), BCrypt, SMTP cấu hình động (BR-11), 3 job nền (UC-20), Audit Log (BR-36) |

## 4. Khác biệt framework và CSDL

| Chủ đề | SE104 | LIBERO (tài liệu) | Nhận xét |
|---|---|---|---|
| TFM | net9.0, EF 9, JwtBearer 9.0.0 | SDD/SRS: ASP.NET Core 8 / EF Core 8; WPF `net8.0-windows`; Contracts `net8.0` | Gói 9.x **không** dùng được trên project net8 (phải hạ về 8.x). WPF và API chạy khác tiến trình, chỉ chung Contracts → **API không bắt buộc cùng TFM với WPF** |
| Vòng đời hỗ trợ | .NET 9 (STS) | .NET 8 (LTS) | **Cả hai hết hỗ trợ 10/11/2026**; .NET 10 (LTS) hỗ trợ đến 11/2028 (Microsoft .NET Blog, 29/06/2026) |
| CSDL | SQL Server | Vision, SRS (×5), SDD (×4): **PostgreSQL**; Test Plan (×2): **SQL Server**; Midterm Report (×1): SQL Server | **Tài liệu mâu thuẫn** → cần quyết định D-A1 |
| Khóa hàng | Không có | BR-39: pessimistic lock `SELECT FOR UPDATE` | PostgreSQL: `FOR UPDATE`; SQL Server: `UPDLOCK, ROWLOCK`. EF Core không có API gốc → dùng SQL thô hoặc `IsolationLevel` + transaction |
| Thời gian | `DateTime` (lẫn `Now` và `Utc`) | `DateTimeOffset`, đề xuất UTC | Npgsql chỉ nhận `DateTimeOffset/DateTime` UTC cho `timestamptz` |
| Ngôn ngữ lỗi | `{ Success, Message }` ẩn danh, tiếng Anh | `ApiError` + `ApiErrorCodes`, tiếng Việt | Phải viết lại toàn bộ tầng phản hồi |
| Định danh đăng nhập | Email | `LoginRequest.Identifier` (Email hoặc mã người dùng) | Cần sửa |
| Mô hình quyền | Quyền theo kho (`WarehouseStaff × Role × Permission`) | 3 vai trò toàn cục, ma trận cố định (BR-32) | Không tương thích |
| Phía client | React/Vite (SE104) | WPF desktop | WPF không cần CORS; cần `HttpClient` + `DelegatingHandler` gắn Bearer |

## 5. Ma trận reuse / adapt / rewrite

Mức: **Reuse** (dùng gần nguyên), **Adapt** (giữ ý tưởng/phần code nhỏ, sửa), **Rewrite** (viết lại theo LIBERO), **Do not reuse** (không mang sang). Phase: đề xuất ở §8.

### 5.1 Hạ tầng và mẫu có thể kế thừa/điều chỉnh

| # | Thành phần SE104 | Chức năng thực tế | Mức | Lý do và rủi ro | Thay đổi để dùng cho LIBERO | Contract liên quan | Phase | Cách kiểm chứng |
|---|---|---|---|---|---|---|---|---|
| 1 | Tổ chức project (`BackendAPI.csproj`, thư mục BE.*) | 1 project, 3 tầng bằng thư mục | **Adapt** | Cách này khớp tinh thần "không over-engineer" và cây `LIBERO.Api/{Controllers,Services,Repositories,Middleware}`. Nhưng có rò tầng (DAL→BLL `IEntity`, BLL→API DTO) [E] | Tạo `LIBERO.Api` mới; DTO lấy từ Contracts; không có `IEntity`; entity chỉ ở `Data/Entities` | toàn bộ | 1 | Build; kiểm tra không có `using` ngược tầng |
| 2 | JWT Bearer trong `Program.cs:31–46` | Validate issuer/audience/lifetime/key, `ClockSkew=0` | **Reuse** (mẫu) | Cấu hình đúng chuẩn; key lấy từ config bắt buộc `!` | Đọc `Jwt:*` từ user-secrets/env; kiểm tra độ dài key; thêm `RoleClaimType`; bỏ `DefaultInboundClaimTypeMap.Clear()` nếu dùng `ClaimTypes.Role` hoặc map rõ | `LoginResponse`, `ApiError` 401/403 | 1 | Test 401 khi token sai/hết hạn; 403 sai role |
| 3 | `TokenService.CreateAccessToken` | Tạo JWT HS256 | **Adapt** | Không có role; dùng `DateTime.Now`; hạn 3 phút cứng; dùng đồng thời `NameIdentifier` + `sub` [E] | Thêm claim `Role` (từ `UserRole`) + `UserId`; `DateTime.UtcNow`; hạn đọc từ config | `LoginResponse.AccessToken/Role` | 1 | Unit test giải mã token; kiểm tra `exp` UTC |
| 4 | `TokenService.GenerateRandomStringToken` | 32 byte ngẫu nhiên, URL-safe | **Reuse** | Dùng `RandomNumberGenerator` đúng cách | Giữ nguyên; lưu **hash** khi lưu DB | (nội bộ) | 1 | Unit test độ dài/ký tự |
| 5 | BCrypt.Net-Next 4.1.0 (`AuthService`) | Băm/kiểm tra mật khẩu | **Reuse** | Đúng NFR-05/BR-27; work factor mặc định | Giữ; chốt work factor trong config | `LoginRequest`, `RegisterRequest` | 1 | Unit test: hash khác nhau mỗi lần, verify đúng/sai |
| 6 | `AuthService.LoginAsync` | Đăng nhập, phát token | **Adapt** | Thiếu: khóa tài khoản (BR-28/29), `FailedLoginCount`, định danh Email-hoặc-Mã, Audit; trả `null` không phân biệt sai mật khẩu/khóa | Thêm kiểm tra `UserStatus`, đếm sai 5 lần (BR-28), 401 `INVALID_CREDENTIALS` / 403 `ACCOUNT_LOCKED` | `LoginRequest`, `LoginResponse`, `ApiErrorCodes` | 1 | Test BR-28; TC-AUTH |
| 7 | Refresh token (`RefreshTokenAsync`, entity, config) | Làm mới access token | **Rewrite** (nếu giữ) | Không kiểm tra `ExpiresAt` (`AuthService.cs:206`); không thu hồi/rotate đúng; thô trong DB; không logout; `existingToken` có thể `null` (NRE) [E]. Seed 2 refresh token cố định trong migration [E] | Chỉ làm khi quyết định D-A3: lưu hash, rotate-on-use, thu hồi khi logout/đổi mật khẩu, kiểm tra hạn | *chưa có trong Contracts v2* | 1 hoặc Hoãn | Test: token hết hạn/đã dùng bị từ chối |
| 8 | OTP + reset password (`EmailService`, `OTPRepository`, `AuthService`) | OTP 6 số, reset token | **Adapt** | OTP 15 phút (LIBERO 5 phút, BR-31), plaintext, chọn OTP không theo mới nhất, không giới hạn thử; reset 2 token khác contract [E] | Hash OTP; lấy OTP mới nhất; giới hạn số lần thử; hiệu lực 5 phút; đổi sang `verify-otp` + `reset-password {email, otp, newPassword}` | `ForgotPassword/VerifyOtp/ResetPasswordRequest` | 1 | Test OTP hết hạn/sai/đã dùng/OTP cũ |
| 9 | `EmailService` + MailKit | Gửi mail qua SMTP | **Adapt** | **Host, tài khoản và mật khẩu SMTP nằm cứng trong source** (`EmailService.cs:138–139`) [E]; URL frontend `localhost:5173` cứng; mẫu mail của SE104 | Giữ MailKit; đọc SMTP từ `SystemConfigs` (BR-11, mật khẩu mã hóa); mẫu mail tiếng Việt; **SE104 phải thu hồi credential đã lộ** | `SmtpSettingsDto`, `UpdateSmtpSettingsRequest` | 1 (đọc) / 3 (ghi) | Gửi mail thử với SMTP test; kiểm tra không còn secret trong repo |
| 10 | Phân quyền động (`PermissionPolicyProvider`, `PermissionHandler`, `HasPermissionAttribute`) | RBAC theo quyền và kho | **Do not reuse** (mô hình); mẫu policy provider chỉ tham khảo | Mô hình theo `{warehouseId}`; truy vấn DB mỗi request [E]. LIBERO chỉ 3 vai trò toàn cục (BR-32) | Dùng `[Authorize(Roles = "Librarian,Admin")]` hoặc policy tĩnh theo ma trận BR-32; kiểm quyền sở hữu ở service (độc giả chỉ xem dữ liệu của mình) | cột *Quyền* trong ma trận | 1 | Test từng role × endpoint; test độc giả A không đọc dữ liệu B |
| 11 | `AppDbContext` + `ApplyConfigurationsFromAssembly` + `IEntityTypeConfiguration` | Cấu hình EF theo file riêng | **Reuse** (mẫu) | Mẫu tốt, dễ bảo trì | Entity LIBERO mới; chỉ tái dùng cấu trúc | — | 1 | Migration tạo đúng schema |
| 12 | `AppDbContextFactory` (design-time) | Cho `dotnet ef` | **Adapt** | Mặc định `Data Source=app.db` nhưng gọi `UseSqlServer` — mâu thuẫn; chỉ đọc `appsettings.json` ở thư mục hiện tại [E] | Đọc connection string từ env/user-secrets; đúng provider đã chốt | — | 1 | `dotnet ef migrations list` chạy được |
| 13 | Migrations + `HasData` seed | Schema + dữ liệu mẫu | **Do not reuse** | Đặc thù SQL Server (`datetime2`, `nvarchar(max)`) [E]; seed 3 user mật khẩu `"1"` salt cố định, seed refresh token cố định [E] | Sinh migration mới theo CSDL đã chốt; không seed user trong migration — dùng seed Admin từ env/CLI | — | 1 | Tạo DB sạch từ migration; không có tài khoản mặc định |
| 14 | Chạy `Migrate()` khi khởi động | Tự migrate | **Do not reuse** | `GetRequiredService<DbContext>()` (`Program.cs:122`) trong khi chỉ `AppDbContext` được đăng ký → có khả năng ném lỗi và bị `catch` rỗng nuốt (`:125`), tức migration **không chạy** — **[R] cần chạy để xác nhận** | Migrate bằng lệnh/CI (hoặc `GetRequiredService<AppDbContext>` + log lỗi); không nuốt exception | — | 1 | Khởi động với DB rỗng, kiểm tra bảng được tạo |
| 15 | Phong cách controller (`[ApiController]`, `CancellationToken`, `CreatedAtAction`) | Route theo tài nguyên | **Adapt** | Tốt, nhưng trả entity/anonymous object và `{Success,Message}` [E] | Trả DTO từ Contracts; lỗi trả `ApiError`; `[ProducesResponseType]` | mọi DTO | 1 | Test tích hợp theo ma trận endpoint |
| 16 | Kết quả nghiệp vụ dạng enum (`NoteDecisionResult` trong `NoteService`) | Service báo kết quả cho controller | **Adapt** (ý tưởng) | Tránh dùng exception cho luồng thường | Dùng kết quả/`ApiErrorCodes` thay vì `bool`/`null` | `ApiErrorCodes` | 1 | Unit test service |
| 17 | `GenericRepository<T>` + `IRepository<T>` | CRUD chung | **Rewrite** | `SaveChangesAsync` ở **từng** lệnh (`GenericRepository.cs:19,33,52`) → không gom được transaction mượn/trả; `GetAllAsync` tải cả bảng; `UpdateAsync` copy toàn bộ giá trị (overposting) [E] | Dùng `DbContext` trực tiếp trong service hoặc repository theo use case + `IDbContextTransaction`/unit of work | — | 1 | Test rollback khi lỗi giữa giao dịch |
| 18 | Redis decorator, `CacheService`, Redis `localhost:6379` | Cache `GetById` | **Do not reuse** | Không có trong yêu cầu/NFR LIBERO; địa chỉ cứng; mọi `IRepository` đều phụ thuộc Redis; cache không vô hiệu hóa theo entity liên quan [E/R] | Bỏ; nếu cần hiệu năng thì đo trước | — | — | — |
| 19 | Hangfire (+ SqlServer) + dashboard | Job nền | **Do not reuse** (hiện trạng) | Gắn với SQL Server; dashboard bật trong pipeline không có xác thực tùy chỉnh [E]; chỉ 1 job gửi mail | UC-20 có 3 job (hết hạn đặt giữ, nhắc hạn, quá hạn) → `BackgroundService`/`IHostedService` hoặc Hangfire provider đúng CSDL; chạy giao dịch có khóa | `ReservationStatus.Expired`, `LoanStatus.Overdue`, Notification | 2 | Test job với đồng hồ giả |
| 20 | AutoMapper 12.0.1 + `MappingProfile` | Ánh xạ DTO | **Do not reuse** | Quét toàn bộ assembly; **[R]** phiên bản cũ — cần chạy `dotnet list package --vulnerable`; DTO Contracts dùng `required` + `init` | Ánh xạ thủ công (extension method) cho tầng nhỏ | — | 1 | `dotnet list package --vulnerable` |
| 21 | Autofac + Scrutor | DI | **Do not reuse** | Không cần; Scrutor không được dùng [E] | `Microsoft.Extensions.DependencyInjection` | — | — | — |
| 22 | CORS trong `Program.cs` | Cho React dev server | **Do not reuse** | WPF không gửi `Origin`; một origin viết sai (không có scheme) [E] | Bỏ; chỉ thêm khi có web client | — | — | — |
| 23 | `appsettings.json` / `launchSettings.json` | Cấu hình | **Adapt** | Cấu trúc `Jwt:Key/Issuer/Audience`, `ConnectionStrings:DefaultConnection` dùng được; **secret thật không nên nằm trong file commit** [E] | Dùng user-secrets/biến môi trường; `appsettings.json` chỉ có placeholder | — | 1 | Quét repo không còn secret |
| 24 | Logging / exception / validation | Gần như không có | **Rewrite** | Không có middleware lỗi; `catch` rỗng; không DataAnnotations [E] | Middleware → `ApiError`; `InvalidModelStateResponseFactory` → `FieldErrors`; `ILogger`; Audit Log (BR-36) | `ApiError`, `ApiErrorCodes` | 1 | Test 400/401/403/404/409 trả `ApiError` |
| 25 | `TestItem*` (controller/service/DTO/config) | Scaffold | **Do not reuse** | Không liên quan nghiệp vụ | — | — | — | — |

### 5.2 Nghiệp vụ SE104 → phải thiết kế lại theo LIBERO

| # | SE104 | Vì sao không đổi tên được | LIBERO cần | Contract | Phase | Kiểm chứng |
|---|---|---|---|---|---|---|
| 26 | `Product` (kho; `StockQuantity/DefectiveQuantity/DamagedQuantity` là **bộ đếm**) | LIBERO có **hai tầng**: `Book` (thư mục) và `BookCopy` (bản sao có `Barcode`, `Status`, `ConditionStatus`) — tồn kho là kết quả đếm bản sao (BR-09), không phải cột cộng/trừ | `Books`, `BookCopies`, `Categories`, `Authors`; `AvailableCopies` suy ra/đồng bộ trong transaction | `BookSummaryDto`, `BookDetailDto`, `BookCopyDto`, `CategoryDto` | 1 | Test BR-08/09; DR-04 |
| 27 | `Warehouse`, `WarehouseStaff`, `Invitation`, `Role/Permission/RolePermission` | Đa kho + nhiều vai trò theo kho. LIBERO là **một thư viện**, vai trò nằm trên `Users.Role` | Bỏ hoàn toàn bốn bảng; `UserRole` | `UserDto`, `UserRole` | 1 | — |
| 28 | `GoodsReceipt/DeliveryNote/DamageNote` + `Note` (PENDING→APPROVED/REJECTED, cộng/trừ tồn) | Là chứng từ kho, không phải mượn–trả. Hỏng/mất của LIBERO phát sinh khi **trả** sách (BR-06, BR-18) và chuyển bản sao sang `Withdrawn`, không phải phiếu duyệt | `Loans`, `Fines`; (nhập kho = `UC-13` thêm bản sao) | `LoanDto`, `FineDto`, `ReturnLoanRequest` | 1 | Test BR-05/06/16/17/18 |
| 29 | `NoteService.ApproveAsync` (`NoteService.cs:138–185`) | Cập nhật trạng thái phiếu rồi **từng sản phẩm bằng lệnh `SaveChanges` riêng**, **không transaction**; đọc–sửa–ghi `StockQuantity` (mất cập nhật khi đồng thời); `Math.Max(0, …)` che lỗi âm kho (`:165,177`) [E] | Giao dịch nguyên tử + khóa hàng (BR-38, BR-39): mượn/trả/giữ chỗ | `ApiErrorCodes.ConcurrencyConflict`, `CopyNotAvailable` | 1 | Test song song: 2 request cùng bản sao cuối |
| 30 | `Supplier`, `ProductSupplier`, `Shift`, `InfractionTicket` | Không có trong yêu cầu LIBERO (`InfractionTicket` ≠ `Fine`) | — | — | — | — |
| 31 | `Reservation`, `Wishlist`, `Review`, `Notification`, `Dashboard`, `Reports`, `SystemConfig`, `AuditLog` | **SE104 không có endpoint/entity tương ứng** | Viết mới hoàn toàn | `Reservations/*`, `Reviews/*`, `Notifications/*`, `Dashboard/*`, `Reports/*`, `Admin/*` | 1→3 | Theo ma trận traceability |
| 32 | `User` | Có `Dob`, `Address`, `IsVerified`; **không có** `UserCode`, `IdentityNumber`, `Role`, `Status`, khóa/lý do khóa, `FailedLoginCount` (SDD §3.3) | Entity `Users` theo SDD | `UserDto`, `AdminUserDto` | 1 | Unique `Email`/`UserCode`/`IdentityNumber` (DR-01/02) |

### 5.3 DTO SE104 ↔ Contracts LIBERO

| DTO SE104 | Tương ứng LIBERO | Khác biệt |
|---|---|---|
| `LoginDTO` (Email, Password) | `LoginRequest` (`Identifier`, `Password`) | LIBERO nhận Email hoặc mã |
| `ResponseLoginDTO`/`TokenDTO` (access + refresh + user) | `LoginResponse` (`AccessToken`, `Role`) | Contracts v2 **không có refresh token**; user lấy qua `GET /api/me` |
| `SignupDTO` (+ `ConfirmPassword`) | `RegisterRequest` | LIBERO bỏ `ConfirmPassword` (client kiểm); có `IdentityNumber` |
| `ForgotPasswordDTO`, `VerifyOtpDTO`, `ChangePasswordDTO` (token) | `ForgotPasswordRequest`, `VerifyOtpRequest`, `ResetPasswordRequest` (email+otp+mật khẩu) | Luồng khác (không có reset token riêng) |
| `UserDTO` | `UserDto` / `AdminUserDto` | Không dùng `Dob/Address`; thêm Role/Status/UserCode |
| `VerifyEmailDTO` | — | LIBERO không có xác thực email khi đăng ký (UC-02) |
| `ProductDTO` … `Warehouse*`, `Invitation*`, `Shift*`, `Notes/*`, `Supplier*`, `Infraction*` | — | Không có tương ứng |
| Không có DTO phân trang/lỗi | `PagedResult<T>`, `ApiError` | LIBERO phải bổ sung hạ tầng này |

## 6. Rủi ro quan trọng

### 6.1 Phát hiện có bằng chứng trong source [E]

| Mã | Phát hiện | Bằng chứng | Mức |
|---|---|---|---|
| S-1 | **Thông tin đăng nhập SMTP (tài khoản + mật khẩu ứng dụng) nằm cứng trong source** | `EmailService.cs:138–139` | Cao — mọi người có repo đều thấy; **SE104 cần thu hồi/đổi** |
| S-2 | Refresh token không kiểm tra hạn, không thu hồi, lưu thô; không logout | `AuthService.cs:~206`; không endpoint logout | Cao |
| S-3 | Access token không có role; hạn 3 phút dùng giờ máy | `TokenService.cs:29,41` | Trung bình |
| S-4 | OTP lưu thô, 15 phút, không giới hạn thử, chọn OTP không theo mới nhất | `EmailService.cs:40`, `OTPRepository.cs:15` | Trung bình |
| S-5 | Seed 3 user mật khẩu `"1"` (salt cố định) + 2 refresh token cố định trong migration → nằm vào DB thật | `UserConfiguration.cs:31`, `RefreshTokenConfiguration.cs:24,31` | Cao nếu migration chạy ở môi trường thật |
| S-6 | Giao dịch: **không có** transaction/khóa/token đồng thời trong toàn source; `SaveChanges` mỗi lệnh | grep: không có kết quả cho `BeginTransaction`, `RowVersion`, `UPDLOCK`; `GenericRepository.cs:19,33,52` | Cao cho LIBERO (BR-38/39) |
| S-7 | Lost-update tồn kho; `Math.Max(0,…)` che âm | `NoteService.cs:155,165,177` | Cao |
| S-8 | Không có exception handler/validation/logging; `catch` rỗng | `Program.cs:125`, `ProductService.AddProductAsync` | Trung bình |
| S-9 | Phụ thuộc SQL Server (Hangfire, EF, migration) | `Program.cs:63,66`, snapshot | Trung bình — chặn nếu chọn PostgreSQL |
| S-10 | Entity trả thẳng từ controller (`Ok(product)`) | `WarehouseProductsController.cs:26,36,48` | Trung bình (lộ cấu trúc DB, vòng tham chiếu) |
| S-11 | Redis cố định `localhost:6379`, bắt buộc cho mọi `GetById` | `Program.cs:70–72`; decorator generic | Trung bình |
| S-12 | Không HTTPS redirect/HSTS/rate limit | `Program.cs` | Trung bình |
| S-13 | `appsettings.json` có chứa `Jwt:Key` (42 ký tự) và connection string | đã kiểm tra độ dài, không in giá trị | Trung bình |

### 6.2 Rủi ro cần kiểm tra thêm [R]

- Có thực sự `Migrate()` không chạy do `GetRequiredService<DbContext>()` không? (cần chạy SE104.)
- `AutoMapper 12.0.1` và các gói khác có lỗ hổng đã công bố không? (`dotnet list package --vulnerable`).
- Redis 10.0.5 trên net9 (lệch major version) có cảnh báo/không tương thích không?
- Dashboard Hangfire có lộ khi triển khai sau reverse proxy không (mặc định chỉ cho request cục bộ)?
- Khả năng **tương thích EF Core 10 + provider PostgreSQL** (nếu chọn .NET 10): cần kiểm tra khi tạo project, vì tôi không build được ở đây.
- Endpoint SE104 **không có** trong Contracts LIBERO: `verify-email`, `refresh-token`, toàn bộ `warehouses/*`, `invitations`. Về phía LIBERO: SE104 chỉ có tương ứng *một phần* cho 5 endpoint Auth (login, register, forgot, verify-otp, đặt lại mật khẩu); **43/48 endpoint trong SDD §4 không có implementation tương ứng ở SE104** (đếm theo bảng ánh xạ `CONTRACT_MAPPING.md`).

## 7. Đề xuất kiến trúc BE cho LIBERO

```
LIBERO/
├── LIBERO.sln
├── src/
│   ├── LIBERO/                 (WPF — giữ nguyên, net8.0-windows)
│   ├── LIBERO.Contracts/       (giữ nguyên; xem D-A2 về multi-target)
│   └── LIBERO.Api/             (MỚI — một project)
│       ├── Controllers/        (mỏng; trả DTO Contracts)
│       ├── Services/           (nghiệp vụ + transaction)
│       ├── Repositories/       (chỉ khi cần truy vấn phức tạp)
│       ├── Data/               (AppDbContext, Entities, Configurations, Migrations)
│       ├── Middleware/         (ExceptionHandling → ApiError; Audit)
│       └── Jobs/               (BackgroundService cho UC-20)
├── database/                   (script/ghi chú migration)
└── tests/
    ├── LIBERO.UnitTests/
    └── LIBERO.ApiTests/
```

- **Project giữ/mượn:** không giữ project nào của SE104; mượn các mẫu #2, #4, #5, #9, #11, #12, #15, #16 (§5.1).
- **Project tạo mới:** `LIBERO.Api`, hai project test.
- **Tham chiếu mong muốn:** `LIBERO.Api → LIBERO.Contracts`; `LIBERO.UnitTests/ApiTests → LIBERO.Api, LIBERO.Contracts`; WPF → Contracts (sau khi duyệt, ở bước riêng). **Không** để `LIBERO.Api` tham chiếu WPF và ngược lại.
- **Tách API khỏi WPF:** giao tiếp duy nhất qua HTTP + Contracts; WPF thêm `Services/Api/` (typed `HttpClient`, `DelegatingHandler` gắn Bearer, ánh xạ `ApiError` → toast), triển khai cùng interface với `Mock*` (giữ nguyên mô hình hiện có trong `Services/`).
- **Đưa Contracts làm chuẩn:** endpoint chỉ nhận/trả kiểu trong Contracts; validation dùng DataAnnotations đã có (`InvalidModelStateResponseFactory` → `ApiError.FieldErrors`); lỗi nghiệp vụ dùng `ApiErrorCodes`; test API kiểm hợp đồng bằng chính các DTO.

## 8. Kế hoạch triển khai theo Phase (ưu tiên rủi ro thấp)

| Bước | Nội dung | Mượn từ SE104 | Phụ thuộc quyết định | Phase |
|---|---|---|---|---|
| 0 | Chốt D-A1…D-A6; SE104 thu hồi credential SMTP; tạo secrets cục bộ | — | D-A1, A2, A3 | — |
| 1 | Khung `LIBERO.Api`: Program.cs tối thiểu, JWT Bearer, middleware lỗi → `ApiError`, validation → `FieldErrors`, `/health`, cấu hình qua user-secrets | #2, #23 | D-A2 | 1 |
| 2 | `AppDbContext` + entity Users/Categories/Authors/Books/BookCopies/Loans/Reservations/Fines/SystemConfigs/AuditLogs; migration đầu; seed Admin từ biến môi trường | #11, #12 | D-A1 | 1 |
| 3 | Auth: login (+ khóa BR-28), register, forgot/verify/reset, `/api/me`, đổi mật khẩu | #3–#6, #8, #9 | D-A3, D-A5 | 1 |
| 4 | Users (admin) + `GET /api/admin/config` đọc `MaxBooks/LoanDays/FineRate/ReserveHours` | — | D-20 (changelog) | 1 |
| 5 | Books/Categories/Copies: search, detail, lookup, tạo/sửa | — | D-06, D-07 (changelog) | 1 |
| 6 | Reservations → Loans → Fines với transaction + khóa hàng; **test đồng thời** | #16 (ý tưởng) | D-01, D-03, D-A1 | 1 |
| 7 | Wishlist, Reviews, Notifications, Dashboard, Report summary; job UC-20 | — | D-17 | 2 |
| 8 | Config ghi + SMTP test, Audit Log, Import/Export, Report export | #9 | D-08, D-15 | 3 |
| 9 | WPF `Services/Api/` (HttpClient + token + lỗi) thay dần mock | — | duyệt riêng | sau Phase 1 |

**Kiểm chứng chung:** build + `dotnet test`; test API theo ma trận traceability (mỗi endpoint × role: 200/400/401/403/404/409 trả đúng `ApiError`); test song song cho BR-39; `dotnet list package --vulnerable`; quét repo không còn secret.

## 9. Thành phần dùng được ngay / thiết kế mới

| Dùng được ngay (sau chỉnh nhỏ) | Phải thiết kế mới |
|---|---|
| Mẫu JWT Bearer validation; `GenerateRandomStringToken`; BCrypt; MailKit gửi mail (sau khi đưa SMTP ra cấu hình); mẫu `IEntityTypeConfiguration`; phong cách controller | Entity + schema (toàn bộ); phân quyền 3 vai trò; Book/BookCopy/Category/Author; Reservation/Loan/Fine (transaction, khóa); Wishlist/Review/Notification; Dashboard/Report; SystemConfig/SMTP động; Audit Log; Import/Export; job nền UC-20; middleware lỗi/validation/logging; test |

## 10. Quyết định cần bạn xác nhận trước khi code

| ID | Câu hỏi | Phương án | Tác động | Đề xuất và lý do |
|---|---|---|---|---|
| **D-A1** | **CSDL: PostgreSQL hay SQL Server?** Vision, SRS, SDD nói PostgreSQL; Test Plan, Midterm Report, SE104 nói SQL Server | (A) PostgreSQL; (B) SQL Server | Provider EF, kiểu cột, cách khóa hàng, migration, môi trường test; Test Plan §Môi trường cần sửa nếu chọn A | **A (PostgreSQL)**: 3 tài liệu nền + SDD yêu cầu `SELECT FOR UPDATE`; vì entity/migration SE104 đằng nào cũng viết lại nên đổi provider gần như không mất công tái dùng. Chọn B chỉ nếu nhóm đã có SQL Server cho môi trường chấm/triển khai |
| **D-A2** | **Target framework của `LIBERO.Api`** (và Contracts): .NET 8 và 9 cùng hết hỗ trợ 10/11/2026 | (A) net10.0 cho API, Contracts multi-target `net8.0;net10.0`, WPF giữ net8 trong lúc này; (B) net8.0 cho tất cả (đúng tài liệu); (C) net9.0 (giống SE104) | Gói NuGet (EF/JwtBearer phải đúng phiên bản major), CI, khả năng nhận bản vá bảo mật | **A** — dự án mới không nên bắt đầu trên bản sắp hết hỗ trợ; API và WPF là hai tiến trình khác nhau. Việc nâng WPF lên net10 là quyết định riêng (không bắt buộc ngay). Cần kiểm tra provider PostgreSQL cho EF Core 10 khi tạo project |
| **D-A3** | **Refresh token**: SDD/Contracts v2 không có; SE104 dùng token 3 phút + refresh | (A) Không refresh: JWT sống vài giờ, đăng nhập lại khi hết; (B) Thêm refresh token (cần thêm DTO + bảng + endpoint logout) | WPF phải xử lý hết phiên; Contracts + Test Plan | **A** trước (đúng SDD, ít bề mặt tấn công); chuyển B nếu thủ thư cần phiên dài. Đây là D-12 của changelog |
| **D-A4** | **Quyền truy cập**: dùng role claim đơn giản hay policy theo từng quyền | (A) `Roles` + kiểm sở hữu ở service; (B) policy theo permission như SE104 | Độ phức tạp, số truy vấn mỗi request | **A** — BR-32 là ma trận cố định 3 vai trò |
| **D-A5** | **Mật khẩu Admin đầu tiên** và seed | (A) biến môi trường/CLI; (B) seed trong migration | Bảo mật | **A** (S-5 cho thấy B nguy hiểm) |
| **D-A6** | **Thu hồi credential SMTP đã lộ trong SE104** và tách `appsettings` secret | Hành động của chủ repo SE104 | Bảo mật | Làm ngay, ngoài phạm vi code LIBERO |
| **D-A7** | **Job nền (UC-20)**: `BackgroundService` hay Hangfire | (A) `BackgroundService`; (B) Hangfire + provider đúng CSDL | Độ phức tạp, có dashboard | **A** — chỉ 3 job định kỳ, không cần dashboard |
| **D-A8** | **Phạm vi tái sử dụng SE104**: chấp nhận chỉ mượn mẫu nhỏ (§9), không sao chép service/entity | Xác nhận | Kỳ vọng tiến độ | Xác nhận để tránh mang code SE104 vào khi chưa được duyệt |

*Chưa có thay đổi nào ở LIBERO/SE104. Chờ bạn duyệt §8 và các quyết định D-A1…D-A8 trước khi bắt đầu bước kế thừa code.*
