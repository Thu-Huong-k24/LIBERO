# LIBERO.Api

ASP.NET Core API (`net10.0`) cho LIBERO. Hợp đồng FE↔BE là `src/LIBERO.Contracts` (không tự đổi DTO/route/mã lỗi).

## Cấu trúc module và luật phụ thuộc

| Thư mục | Vai trò |
|---|---|
| `Data`, `Domain` | Lõi: entity/DbContext, quy tắc nghiệp vụ thuần (không phụ thuộc module nào) |
| `Persistence` | Dùng chung cho các module: `Paging`, `SystemConfigStore`, `AesGcmSecretProtector`, `CirculationRepositoryBase` (phần chung của hai repository lưu thông), record dùng chung |
| `Security` | Hạ tầng xác thực: JWT, `Policies`, `ICurrentUser`, `AccountStatusGuard` (`AddLiberoSecurity`). Không phụ thuộc module tính năng nào |
| `Middleware`, `Auditing`, `Notifications` | Hạ tầng dùng chung: lỗi/JSON, Audit Log, thông báo + email (`EmailSenderExtensions.TryQueueAsync`) |
| `Accounts` | Đăng nhập, đăng ký, hồ sơ, quản trị người dùng, bootstrap Admin (`AddLiberoAccounts`) |
| `Catalog` | `CatalogQueries` (đọc), `BookAdminService` (thêm/sửa sách), `BookCoverStorage` (ảnh bìa), `BookReviewService` (đánh giá sách), `WishlistService` |
| `Reservations`, `Loans` | Lưu thông; mọi chuyển trạng thái đơn/phiếu nằm trong module của nó |
| `Admin` | Cấu hình hệ thống (`SystemConfigService`) và gửi email thử (`SmtpTestService`) |
| `Reports` | Dashboard theo vai trò và báo cáo tóm tắt (`DashboardService`, `ReportSummaryService`): chỉ đọc |
| `Jobs` | Chỉ lập lịch; gọi service của `Loans`/`Reservations`, không đụng `Data` |

`tests/LIBERO.Api.Tests/ArchitectureTests.cs` kiểm bằng reflection: không có vòng phụ thuộc giữa các thư mục cấp một; `Security` không phụ thuộc module tính năng; `Jobs` không dùng `Data`/`Persistence`/`Notifications`; `Catalog`/`Admin`/`Accounts` không phụ thuộc lưu thông và không phụ thuộc nhau; module chỉ dùng interface của Audit/Notifications. Reflection thấy kiểu trong chữ ký (trường, tham số, kiểu trả về), không thấy biến cục bộ trong thân hàm.

## Chạy cục bộ

```powershell
docker compose up -d          # PostgreSQL dev, cổng 5433
dotnet run --project src/LIBERO.Api
```

## Secret (không commit)

Dùng user-secrets (hoặc biến môi trường `Jwt__Key`, `ConnectionStrings__Default`, `DataEncryption__Key`):

```powershell
cd src/LIBERO.Api
dotnet user-secrets set "ConnectionStrings:Default" "Host=localhost;Port=5433;Database=libero;Username=libero;Password=libero_dev"
dotnet user-secrets set "Jwt:Key" "<chuỗi ngẫu nhiên >= 32 ký tự>"
# Khóa mã hóa App Password SMTP (BE-009): base64 của đúng 32 byte ngẫu nhiên.
dotnet user-secrets set "DataEncryption:Key" ([Convert]::ToBase64String([Security.Cryptography.RandomNumberGenerator]::GetBytes(32)))
```

`DataEncryption:Key` chỉ cần khi lưu/dùng App Password SMTP; thiếu khóa thì API vẫn chạy, nhưng lưu App Password trả 500 và gửi email báo "không giải mã được App Password". **Đổi hoặc mất khóa thì App Password đã lưu không dùng được nữa**: Admin nhập lại App Password ở màn Cấu hình.

## Admin khởi tạo và dữ liệu demo (BE-007, D-A5)

- **Admin thật:** đặt **cả hai** biến `LIBERO_BOOTSTRAP_ADMIN_EMAIL` và `LIBERO_BOOTSTRAP_ADMIN_PASSWORD` (user-secrets hoặc biến môi trường, không commit). Khi khởi động, nếu **chưa có Admin nào**, API tạo tài khoản `AD0001` (vai trò Admin, đang hoạt động, mật khẩu băm BCrypt work factor 12, ghi Audit "Tạo tài khoản" với người thực hiện là hệ thống). Không đặt biến nào thì không có tài khoản mặc định và API không chạm DB lúc khởi động vì việc này.
- Đã có Admin (kể cả Admin bị khóa) thì biến bị bỏ qua và **không bao giờ ghi đè** mật khẩu Admin hiện có. Nên xóa biến mật khẩu khỏi môi trường sau lần chạy đầu.
- Cấu hình sai thì API **không khởi động** kèm thông báo nêu rõ lý do (không in mật khẩu): chỉ đặt một biến, mật khẩu < 8 hoặc > 128 ký tự, email sai định dạng, email đã thuộc tài khoản không phải Admin.
- **Dữ liệu demo cho dev** (30 thể loại, 12 sách, 5 tài khoản mẫu): `database/dev-seed/` (có README). Script từ chối chạy nếu chưa đặt `libero.allow_dev_seed = 'on'`; không đưa vào migration hay quy trình triển khai.

## Hồ sơ cá nhân (BE-103)

- `GET/PUT /api/me` và `PUT /api/me/password` (mọi vai trò): danh tính lấy từ JWT, không nhận `UserId`. `PUT /me` chỉ đổi họ tên, số điện thoại và (tùy chọn) email; email trùng → 409 `DUPLICATE_EMAIL`. Đổi mật khẩu: sai mật khẩu hiện tại → 409 `WRONG_CURRENT_PASSWORD`, mật khẩu mới ≥ 8 ký tự và khác mật khẩu cũ. Ghi Audit "Cập nhật hồ sơ", "Đổi mật khẩu", "Đổi mật khẩu thất bại" (không chứa mật khẩu). Xem D-35 về giới hạn còn mở (chưa có giới hạn tần suất cho việc dò mật khẩu hiện tại).

## Đăng ký và quản lý người dùng của Admin (BE-102, BE-105)

- `POST /api/auth/register` (công khai, giới hạn tần suất `public-auth`): tạo Độc giả `Active`; vai trò và `UserCode` do server quyết định (request không nhận hai trường này, trường thừa bị bỏ qua). Email lưu chữ thường; trùng Email → 409 `DUPLICATE_EMAIL`, trùng IdentityNumber → 409 `DUPLICATE_IDENTITY_NUMBER`; mật khẩu 8–128 ký tự (BR-27). Audit "Tạo tài khoản" có người thực hiện là chính tài khoản mới, không chứa mật khẩu.
- `GET /api/admin/users` (Admin): phân trang phía server (`pageSize` 1–100, mặc định 8, sắp theo `UserId` tăng), lọc `role`, `status`, tìm `query` theo mã/họ tên/email không phân biệt hoa thường và dấu (dùng hàm DB `fn_normalize_search_text`, ký tự `%`/`_`/`\` được coi là chữ thường). Tên tham số action **không** được là `query` (xem ghi chú trong `AdminUsersController`).
- `POST /api/admin/users` (Admin): tạo tài khoản, `UserCode` sinh theo tiền tố (Reader `22`+6 số, Librarian `NV`+4 số, Admin `AD`+4 số; số lớn nhất hiện có + 1, D-15). Hai request cùng tiền tố được xếp hàng bằng khóa tư vấn `pg_advisory_xact_lock` trong transaction nên không bao giờ nhận cùng mã. `SendActivationEmail` xếp một thư vào hàng đợi trong cùng transaction (D-29), thư **không** chứa mật khẩu tạm. `CreateUserRequest` không có số điện thoại nên tài khoản do Admin tạo chưa có điện thoại.
- `PUT /api/admin/users/{id}` (Admin): sửa họ tên, email, vai trò. Đổi vai trò ghi Audit "Đổi vai trò" (before/after); không tự đổi vai trò mình (D-13) và không đổi vai trò Độc giả còn phiếu chưa trả/đơn giữ mở/phạt chưa thu (D-14), cả hai là 400 kèm `FieldErrors.Role`. Email trùng → 409 `DUPLICATE_EMAIL`. Token cũ sau khi đổi vai trò bị 401 (BR-34).
- `PUT /api/admin/users/{id}/lock` (Admin): khóa (bắt buộc `Reason` ≤ 255, BR-30) hoặc mở khóa (đặt lại bộ đếm đăng nhập sai, BR-28); tự khóa → 409 `CANNOT_LOCK_SELF`. Khóa có hiệu lực ngay ở request kế tiếp của tài khoản đó (403 `ACCOUNT_LOCKED`). Thao tác lặp lại cùng trạng thái là 200 không đổi gì. Cả hai khóa dòng `users` (`FOR UPDATE`) trong transaction và ghi Audit cùng transaction.

## Cấu hình hệ thống của Admin (BE-106, BE-107)

- `GET /api/admin/config` (#42): trả `SystemConfigDto`. Bốn tham số nghiệp vụ đọc qua `IBusinessParametersProvider` (cùng nguồn với mượn/đặt giữ; thiếu dòng thì mặc định 5 / 14 / 5.000 / 72). SMTP đọc `SmtpHost`, `SmtpPort`, `SmtpSenderEmail`, `SmtpEnableSsl` qua `Persistence/SystemConfigStore` (thiếu thì máy chủ rỗng, cổng 587, SSL bật như seed).
- `PUT /api/admin/config` (#43): ít nhất một nhóm (`Business`, `Smtp`); nhóm null = không đổi. Khoảng hợp lệ theo SRS 4.6: MaxBooks 1–50, LoanDays 1–90, ReserveHours 1–168; FineRate > 0 (SRS ghi ≥ 0, nhưng hợp đồng và ràng buộc DB yêu cầu > 0). Sai → 400 kèm `FieldErrors` (`Business.MaxBooks`, `Smtp.Server`…). Chỉ ghi khóa có thay đổi; giá trị mới có hiệu lực cho giao dịch sau, không hồi tố (BR-35). Mỗi nhóm thay đổi ghi một Audit "Đổi cấu hình" với `{ before, after, note }` trong cùng transaction (BR-36). Hai lần lưu đồng thời xếp hàng bằng khóa tư vấn nên chuỗi before/after trong Audit luôn liền mạch.
- **App Password** (NFR-05, D-19, `v2.2.0`): `AppPassword` null/rỗng/chỉ khoảng trắng (với `ClearAppPassword = false`) = giữ mật khẩu cũ; đặt `ClearAppPassword = true` (không kèm `AppPassword`) sẽ xóa trắng `SmtpPasswordEncrypted` trong DB (gửi kèm cả hai trả 400); có giá trị thì mã hóa AES-256-GCM (`Persistence/AesGcmSecretProtector`, khóa `DataEncryption:Key`) rồi lưu vào `SmtpPasswordEncrypted`. Không bao giờ trả ra (chỉ `IsAppPasswordSet`) và không ghi vào Audit Log, kể cả bản mã.
- `GET /api/admin/audit-logs` (#45, BE-108, `Admin/AuditLogsController` + `Auditing/AuditLogQueries`): chỉ Admin, chỉ đọc (không có POST/PUT/DELETE → 405; bảng `audit_logs` có trigger chặn sửa/xóa, BR-36). Theo D-16 chỉ phân trang (`PagedQuery`), mới nhất trước (`CreatedAt` rồi id giảm dần), không bộ lọc. Người thực hiện lấy mã và họ tên từ `users`; hành động của hệ thống có `UserCode`/`UserName` null. `Detail` là JSON gốc (`{}` → null); không trả IP, User-Agent.
- `POST /api/admin/config/smtp-test` (#44, D-15): không body; gửi ngay (không qua outbox) tới email của Admin đang đăng nhập bằng cấu hình **đã lưu**. Thành công 200 trống; lỗi 502 `SMTP_TEST_FAILED` với lý do (chưa cấu hình, không kết nối được, sai đăng nhập, không hỗ trợ STARTTLS, không giải mã được App Password). Ghi Audit "Gửi email thử" (thành công/thất bại).

## Gửi email (BE-009)

- **Đường đi:** nghiệp vụ gọi `IEmailSender.QueueAsync` (mặc định `OutboxEmailSender`) → dòng `Pending` trong `email_outbox`, cùng transaction (D-29) → `EmailOutboxWorker` (nền, mỗi `EmailOutbox:PollSeconds` = 30 giây) gọi `EmailOutboxDispatcher` → `MailKitSmtpMailer` với cấu hình đọc từ `system_configs` (`ISmtpSettingsProvider`, giải mã App Password khi gửi).
- **Lỗi SMTP không làm hỏng giao dịch:** giao dịch nghiệp vụ chỉ ghi outbox. Dispatcher xử lý mỗi email trong một transaction riêng chỉ khóa dòng outbox đó (`FOR UPDATE SKIP LOCKED`), nên chạy nhiều worker không gửi trùng và SMTP chậm không giữ khóa sách/phiếu.
- **Thử lại:** lỗi tạm thời tăng `attempts`, ghi `last_error`, hẹn lại sau 1 / 5 / 15 / 60 phút; tới 5 lần thì `Failed` và báo mọi Admin đang hoạt động "Gửi email SMTP thất bại" trỏ tới tab Email SMTP (UC-15 [A1]). Địa chỉ/nội dung sai thì `Failed` ngay. **Lỗi cấu hình** (chưa cấu hình, App Password không giải mã được hoặc bị từ chối, máy chủ không hỗ trợ đăng nhập/STARTTLS) thì dừng cả lượt và **không** tốn lượt thử của email nào, để một App Password sai không biến mọi email đang chờ thành `Failed`.
- **Gửi ít nhất một lần:** gửi xong thì kết quả được lưu kể cả khi API đang tắt, nên tắt API không làm gửi lại. Chỉ khi chính DB lỗi đúng lúc lưu kết quả thì email có thể bị gửi lại một lần.
- Gửi xong (hoặc `Failed`) thì xóa `body` (có thể là OTP). Không ghi nội dung email hay mật khẩu vào log; địa chỉ nhận bị che.
- `MailKitSmtpMailer`: bật SSL thì bắt buộc STARTTLS (cổng 465: SSL ngay khi kết nối), máy chủ không hỗ trợ thì lỗi, không gửi bản rõ. Có App Password thì đăng nhập bằng địa chỉ gửi; máy chủ không hỗ trợ đăng nhập thì báo lỗi rõ.
- **Thử với Mailpit (dev):** `docker compose --profile mail up -d`, đăng nhập Admin, lưu SMTP: máy chủ `localhost`, cổng `1025`, tắt SSL, để trống App Password hoặc nhập giá trị bất kỳ (Mailpit dev đã bật `MP_SMTP_AUTH_ACCEPT_ANY=1`); xem thư ở http://localhost:8025.
- Cấu hình worker: `EmailOutbox:Enabled` (mặc định `true`; test đặt `false` và tự gọi dispatcher), `EmailOutbox:PollSeconds`, `EmailOutbox:BatchSize` (20).

## Gói đã kiểm tra trên net10.0 (D-A2)

EF Core 10.0.15, Npgsql.EntityFrameworkCore.PostgreSQL 10.0.4, JwtBearer 10.0.15, BCrypt.Net-Next 4.2.0, MailKit 5.0.0 (BE-009).
`Microsoft.Bcl.Cryptography` được ghim 10.0.16 vì bản 10.0.2 mà JwtBearer kéo vào có lỗ hổng GHSA-jhxf-6qff-p2jg (NuGet báo NU1903, CI dùng `-warnaserror` nên đỏ). Bỏ dòng ghim khi JwtBearer tự kéo bản đã vá.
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
- Policy: `ReaderOnly`, `LibrarianOnly`, `AdminOnly`, `ReaderOrLibrarian`, `LibrarianOrAdmin`, `AnyRole` (`Security/Policies.cs`). Danh tính lấy qua `ICurrentUser`, request không nhận `UserId`.
- **Kiểm `UserStatus` mỗi request (BE-003 phần 2, D-27):** hook `OnTokenValidated` (`Security/AccountStatusGuard.cs`) đọc `users.status` và `users.role` qua `IAccountStatusReader` cho **mọi** request mang token hợp lệ, không cache, nên khóa tài khoản có hiệu lực ở request kế tiếp (BR-28). Tài khoản `Locked` → 403 `ACCOUNT_LOCKED`; tài khoản không còn → 401; lỗi khi đọc DB → 500 (đóng, không cho qua khi không kiểm chứng được). Endpoint `[AllowAnonymous]` không bị ảnh hưởng; token sai chữ ký/hết hạn bị loại trước đó và không chạm DB. Test thay `IAccountStatusReader` bằng `FakeAccountStatusReader` để không cần DB.
- **Vai trò trong token phải khớp `users.role` (BR-34):** cùng hook đó so claim `role` với `users.role` (cùng một truy vấn, lấy thêm cột). Khác nhau (nâng hay hạ quyền đều vậy) → 401, không có mã lỗi riêng; client đăng nhập lại để nhận token đúng vai trò. Khóa tài khoản được xét trước vai trò (403 `ACCOUNT_LOCKED`). Hệ quả: token có claim `role` ngoài enum cũng bị 401 thay vì 403 như trước.

## Giới hạn tần suất và reverse proxy (D-31)

- **Rate limiting:** policy `public-auth` (`Middleware/RateLimitingExtensions.cs`) giới hạn theo IP, mặc định 10 request/60 giây, cấu hình `RateLimiting:PublicAuth:PermitLimit` / `WindowSeconds` (giá trị `< 1` làm API không khởi động). Vượt giới hạn → 429 `ApiError` (không có `Code`) kèm `Retry-After`. **Endpoint công khai mới (đăng nhập, gửi/đổi OTP, quên mật khẩu) phải gắn `[EnableRateLimiting(RateLimitPolicies.PublicAuth)]`**; endpoint không gắn thì không bị giới hạn. Bộ đếm nằm trong bộ nhớ một instance (xem mục Triển khai).
- **Forwarded headers:** mặc định **tắt**, vì tin `X-Forwarded-For` từ nguồn không rõ cho phép giả mạo IP để né giới hạn. Khi API chạy sau nginx/load balancer, bật và khai proxy được tin, nếu không mọi người dùng chung một bộ đếm của IP proxy:

```json
"ForwardedHeaders": { "Enabled": true, "KnownProxies": ["10.0.0.5"], "KnownNetworks": ["10.1.0.0/16"] }
```

Bật mà không khai proxy nào thì chỉ tin loopback. Địa chỉ không hợp lệ làm API không khởi động.

## Triển khai (BE-401, một phần)

```powershell
docker build -t libero-api .      # từ thư mục gốc repo; image alpine, chạy bằng user không phải root, có HEALTHCHECK /health
docker run -p 8080:8080 -e Jwt__Key="<>=32 ký tự>" -e ConnectionStrings__Default="<chuỗi kết nối>" -e DataEncryption__Key="<base64 32 byte>" libero-api
```

- Image không chứa secret; truyền `Jwt__Key`, `ConnectionStrings__Default` và `DataEncryption__Key` bằng biến môi trường. Giữ `DataEncryption__Key` cố định giữa các lần triển khai, nếu không App Password SMTP đã lưu sẽ không giải mã được.
- **Chỉ chạy một instance API.** Worker gửi email (BE-009) đã an toàn khi chạy nhiều instance (`FOR UPDATE SKIP LOCKED`), nhưng job nền (BE-309) chưa có khóa phân tán: nhiều instance sẽ chạy job trùng (dữ liệu vẫn đúng nhờ khóa hàng và `dedupe_key`, nhưng tốn tài nguyên và rate limiter đếm riêng từng instance). Cần `pg_advisory_lock` hoặc tương đương trước khi nâng số instance.
- **Chuyển HTTP → HTTPS (308) chưa làm**: nên để reverse proxy xử lý TLS, kèm cấu hình `ForwardedHeaders` ở trên. `restart: always` thuộc tệp compose/hệ thống triển khai, chưa có tệp compose cho API.
- **Tham số nghiệp vụ** (`IBusinessParametersProvider`) hiện đọc lại từ DB mỗi lần dùng, chưa cache. Nếu sau này cache, phải làm mới ngay khi Admin đổi cấu hình, nếu không `FineRate`, hạn mượn… sẽ lệch so với cấu hình.

### Sao lưu (BE-402, NFR-10)

`tools/backup/backup-db.sh` chạy `pg_dump` định dạng custom, kiểm tra bản dump đọc được rồi mới nhận, và giữ `KEEP` bản mới nhất (mặc định 7). Dump lỗi thì không xóa bản cũ. Đây là **script lên lịch ngoài** (cron `0 2 * * *`, xem đầu tệp), không phải `BackupJob` trong API. Khôi phục: `pg_restore -d <db> libero-<thời điểm>.dump`. Chưa có lịch chạy thật và chưa có sao lưu ra máy khác (bản sao lưu cùng máy chủ không bảo vệ khi hỏng đĩa).

## Email outbox (D-29)

Bảng `email_outbox` là hàng đợi gửi email: service ghi dòng `Pending` trong **cùng transaction** nghiệp vụ (`OutboxEmailSender`, mặc định từ BE-009), `EmailOutboxWorker` gửi sau commit. Chi tiết ở mục "Gửi email (BE-009)" bên dưới.

## Tìm kiếm không dấu (FR-CAT-01, BE-201)

Cột `books.search_text` lưu văn bản chuẩn hóa bằng `TextNormalizer.BuildBookSearchText` (`Persistence/TextNormalizer.cs`: NFD bỏ dấu, `đ/Đ → d`, chữ thường, ghép tên sách, tác giả, ISBN có/không gạch và ký hiệu, tối đa 1000 ký tự). Extension `pg_trgm` và chỉ mục `ix_books_search_text_gin` (`USING gin (search_text gin_trgm_ops)`) được tạo trong `0001_init_schema.sql` và migration `AddBookSearchGinIndex`. Khi thêm/sửa sách (`BE-203`), phải cập nhật lại `search_text` qua `TextNormalizer.BuildBookSearchText`.

## Audit Log, thông báo và email (BE-006, BE-008)

Ba dịch vụ dùng chung, đã đăng ký trong `Program.cs`; story khác chỉ việc inject interface.

| Interface | Dùng để | Ghi vào |
|---|---|---|
| `IAuditLogWriter.Add(AuditEntry)` | Audit Log (BR-36) | `audit_logs` |
| `INotificationService.Add(userId, content)` / `AddForRoleAsync(role, content)` | Thông báo trong ứng dụng (BR-25) | `notifications` |
| `IEmailSender.QueueAsync(EmailMessage)` | Xếp email vào hàng đợi (BR-11) | bản mặc định chỉ ghi log; `OutboxEmailSender` ghi `email_outbox` |

Quy tắc dùng:
- **Audit và thông báo chỉ thêm vào `DbContext`, không tự lưu.** Chúng được lưu khi service nghiệp vụ gọi `SaveChanges` trong cùng giao dịch, nên nghiệp vụ rollback thì log và thông báo cũng mất. Vì vậy chúng phải được gọi **trước** lần `SaveChanges` cuối của giao dịch.
- Audit: người thực hiện lấy từ JWT của request; không có request (job nền) thì là "hệ thống" (null). Chỉ truyền `ActorUserId` khi người thực hiện khác người của request (ví dụ đăng nhập sai chưa có JWT). IP và User-Agent tự lấy từ request (User-Agent cắt còn 500 ký tự). Tên hành động phải là hằng trong `AuditActions`. `Details` là đối tượng JSON, khuyến nghị `{ before, after, note }`; khóa chứa `password`, `otp`, `token`, `secret`, `hash` (kể cả lồng nhau) bị từ chối bằng `ArgumentException`.
- Thông báo: `TargetScreen`/`TargetTab` phải đúng `NotificationTargets` và tab phải thuộc màn hình (D-17), tiêu đề tối đa 150, nội dung tối đa 500 ký tự. `AddForRoleAsync` chỉ báo tài khoản **đang hoạt động** (ví dụ báo Admin khi tài khoản bị khóa do đăng nhập sai, BR-28).
- Email là **hàng đợi**, không gửi đồng bộ và không bao giờ làm hỏng giao dịch vì SMTP (D-29). `DedupeKey` chống gửi trùng cho job lặp; trả `false` nếu khóa đã có. `LoggingEmailSender` (chỉ ghi log, không gửi, không lưu, **không ghi nội dung email**) vẫn còn cho test. Bản mặc định `OutboxEmailSender` ghi ngay bằng `INSERT … ON CONFLICT DO NOTHING` trong giao dịch đang mở (ngoài giao dịch thì bị từ chối), nên trùng khóa không ném lỗi và không hỏng giao dịch nghiệp vụ.
- Đọc Audit Log: `GET /api/admin/audit-logs` (BE-108, xem mục "Cấu hình hệ thống của Admin"). Đọc/đánh dấu đã đọc thông báo **chưa làm** (BE-111).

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

## Mượn / Trả / Gia hạn sách (BE-302, BE-303, BE-305, BE-311)

- `Loans/LoanService` trên `EfLoanRepository` (đăng ký ở `LoansExtensions.AddLiberoLoans` và `Program.cs`):
  - `#32` (`GET /api/readers/{code}/eligibility`, `Loans/ReadersController`): chỉ `Librarian` (`Policies.LibrarianOnly`, BR-32), lọc `UserRole.Reader`, so khớp `UserCode` không phân biệt hoa/thường (index `uq_users_user_code_lower`), cộng tổng nợ từ `fines` có `Status = Unpaid`. Mã trống hoặc > 20 ký tự trả 400 kèm `FieldErrors.Code`.
  - `#33` (`POST /api/loans`, `Loans/LoansController`): lập phiếu cho cả giỏ trong một transaction, giữ thứ tự `BookCopyIds`, ghi `LibrarianId` từ JWT và Audit Log mỗi phiếu (BR-36).
  - `#34` (`GET /api/loans/by-barcode/{barcode}`, `Loans/LoansController`): chỉ đọc, tra phiếu đang mở theo barcode bản sao (không phân biệt hoa/thường), tính phạt quá hạn tạm tính theo ngày lịch Việt Nam UTC+7 (BR-17) và đền bù dự kiến (BR-06). Mã trống hoặc > 50 ký tự trả 400 kèm `FieldErrors.Barcode`.
  - `#35` (`POST /api/loans/{id}/return`, `Loans/LoansController`): một transaction khóa bản sao → phiếu → đầu sách (BR-38); `Good` trả bản sao về `Available` (+1 tồn, BR-09), `Damaged`/`Lost` chuyển `Withdrawn` (không cộng tồn, BR-18), tạo `Fine` (`Paid`/`Unpaid` theo `CashCollected`, BR-16) và ghi Audit `FineCollected` cho từng khoản đã thu (BR-36). Vẫn cho trả đầu sách `IsActive = false` (BR-21).
  - `#37` (`POST /api/loans/{id}/renew`, `Loans/LoansController`): chỉ `Reader` (`Policies.ReaderOnly`), kiểm quyền sở hữu (BR-32), khóa theo thứ tự độc giả → bản sao → phiếu (BR-38), kiểm đủ 4 điều kiện BR-03 (`RenewCount < 1`, chưa quá hạn theo ngày lịch Việt Nam UTC+7, không nợ phạt `Unpaid`, đầu sách không có đơn đặt giữ còn hiệu lực của độc giả khác); hợp lệ thì cộng `+7` ngày `DueDate` và `RenewCount = 1`.
  - `#36` (`GET /api/loans/mine`, `Loans/LoansController`) & `#38` (`GET /api/fines/mine`, `Loans/FinesController`): chỉ `Reader` (`Policies.ReaderOnly`), lấy danh tính từ JWT (`NFR-06`), sắp mới nhất trước; `#36` hỗ trợ `OnlyActive`, tính `OverdueDays`/`FineAmount` tạm tính theo ngày lịch Việt Nam (BR-17) và `CanRenew` theo 4 điều kiện BR-03.
  - `#54` (`GET /api/fines`) & `#55` (`PUT /api/fines/{id}/collect`, `Loans/FinesController`, `BE-306`): chỉ `Librarian` (`Policies.LibrarianOnly`, BR-32, D-01); tra cứu phân trang theo `UserCode` (không phân biệt hoa/thường) và `Status`; thu tiền mặt khóa dòng khoản phạt (`SELECT … FOR UPDATE`), chuyển `Unpaid → Paid`, ghi `PaidAt`/`CollectedBy`/`Cash` và Audit `FineCollected` (BR-16, BR-36, BR-38), thu trùng → 409 `FINE_ALREADY_PAID`.
- **Danh mục & Yêu thích (`Catalog/`):**
  - `#27` (`POST /api/wishlist/{bookId}`), `#28` (`DELETE /api/wishlist/{bookId}`), `#29` (`GET /api/wishlist`, `Catalog/WishlistController`, `BE-207`) & `#14` `IsWishlisted`: chỉ `Reader` (`Policies.ReaderOnly`); thêm trùng bỏ qua và xóa không tồn tại trả 204 (`ON CONFLICT DO NOTHING`), ẩn đầu sách `IsActive = false` (BR-21), `GET /api/books/{id}` điền `IsWishlisted` cho `Reader` và `null` cho vai trò khác.
- **Thứ tự khóa:** độc giả → bản sao (BookCopyId tăng dần) → đơn đặt giữ/phiếu → đầu sách (BookId tăng dần). Khóa độc giả (`FOR NO KEY UPDATE`) là bổ sung của BE-302: khóa bản sao không chặn được hai phiếu mượn các bản *khác nhau* của cùng một độc giả cùng vượt hạn mức BR-01.
- Mượn từ đơn đặt giữ (BR-13, D-03): bản `Reserved` chỉ mượn được khi đơn đang mở là `Confirmed`, đúng độc giả, chưa quá `ExpiresAt` (đúng `ExpiresAt` vẫn được); khi đó đơn → `Completed`, bản sao `Reserved → Borrowed`, **không** trừ tồn lần hai (BR-09). Mọi trường hợp khác là 409 `COPY_NOT_AVAILABLE`.
- Phiếu `Borrowed` đã quá `DueDate` theo ngày lịch Việt Nam được tính là quá hạn dù job chưa đánh dấu (BR-17), nên không mượn tiếp hoặc gia hạn được.
- Giỏ rỗng, trùng bản sao hoặc mã thẻ trống là lỗi dữ liệu vào (`ArgumentException`): endpoint phải trả 400 kèm `FieldErrors` trước khi gọi service.
- **Test đồng thời đặt giữ và mượn/trả/gia hạn trên PostgreSQL thật (`BE-311`):**
  - Phần 1 (`tests/LIBERO.Api.Tests/Concurrency/ReservationConcurrencyTests.cs`): kiểm 6 độc giả tranh 1 bản cuối / 2 bản cuối, thông báo BR-39, hủy/từ chối/xác nhận đồng thời và hết hạn song song thao tác HTTP.
  - Phần 2 (`tests/LIBERO.Api.Tests/Concurrency/LoanConcurrencyTests.cs`): giỏ ngược thứ tự lặp 5 vòng, 4 thủ thư tranh bản cuối, chạm hạn mức `MaxBooks` đồng thời, mượn từ đơn giữ song song hủy đơn, đặt giữ song song mượn tại quầy, trả sách đồng thời (`Good` và `Damaged`+quá hạn), gia hạn đồng thời, gia hạn song song trả sách, gia hạn song song đặt giữ của độc giả khác; luôn kiểm tra bất biến `0 ≤ AvailableCopies ≤ TotalCopies`.

## Job nền lưu thông (BE-309, UC-20 / SRS §9.6)

- Đăng ký ở `JobsExtensions.AddLiberoJobs` và `Program.cs`; bật qua `Jobs:Enabled` (mặc định `true`; các factory test đặt `false`).
- `Jobs/CirculationJobsHostedService` (`BackgroundService`) gọi `Jobs/CirculationJobRunner` theo lịch SRS §9.6. Runner chỉ điều phối; logic nằm ở module sở hữu dữ liệu: `Reservations/ReservationService.ExpireDueAsync`, `Reservations/ReservationReminderService`, `Loans/LoanMaintenanceService` (chuyển `Borrowed → Overdue` qua `LoanStateMachine`). Lịch (`D-15`, giờ Việt Nam UTC+7, chạy một instance theo `D-32`):
  - **Mỗi 10 phút (`ExpireReservationsAsync`):** gọi `ReservationService.ExpireDueAsync` hủy đơn `Pending`/`Confirmed` quá hạn, hoàn bản sao về `Available`, `+1` tồn kho, tạo `Notification` và xếp email (`reservation-expired:{code}`).
  - **Mỗi 60 phút (`SendReservationExpiryRemindersAsync`):** nhắc đơn `Pending`/`Confirmed` còn ≤ 12 giờ (`Notification` + email `reservation-expiring:{code}`).
  - **Hằng ngày sau 01:00 VN (`MarkOverdueLoansAsync`):** theo lô 100, khóa `BookCopy → Loan` (`BR-38`), chuyển `Borrowed → Overdue` theo ngày lịch VN (`BR-17`), tạo `Notification` + email (`loan-overdue:{code}`) cho độc giả và 1 thông báo tổng hợp cho `Librarian` đang hoạt động.
  - **Hằng ngày sau 08:00 VN (`SendDueRemindersAsync`):** nhắc phiếu `Borrowed` trong cửa sổ 0..2 ngày lịch VN tới hạn (`Notification` + email `loan-due-reminder:{code}:{dueDate}`).
- Kiểm thử: `tests/LIBERO.Api.Tests/Jobs/CirculationJobsTests.cs` (6 ca trên PostgreSQL thật, `FakeTimeProvider`, `OutboxEmailSender` và `MarkOverdue` song song `POST /api/loans/{id}/return`).

## Dashboard và báo cáo tóm tắt (BE-307)

- `#39 GET /api/dashboard` (`Reports/DashboardController`, `Policies.AnyRole`): trả `DashboardDto` chỉ điền đúng một nhánh (`Reader` / `Librarian` / `Admin`) theo vai trò trong JWT (`Reader`/`Librarian`/`Admin` dùng múi giờ Việt Nam UTC+7 cho mốc "hôm nay", "tháng này" và xu hướng 6 tháng; đọc lại bảng qua `LoanQueries`, `ReservationQueries`, `BookSummaryProjection`, `IAuditLogQueries`).
- `#40 GET /api/reports/summary?range=` (`Reports/ReportsController`, `Policies.LibrarianOrAdmin`): hỗ trợ `Last3Months` / `Last6Months` / `ThisYear`; tính 3 `KpiDto` (`Borrows`, `OverdueBooks`, `FineRevenue` chỉ từ khoản phạt `Paid`) so với kỳ liền trước cùng độ dài (`D-14`), `BorrowReturnTrend`, `TopBooks` (top 5 kèm tác giả chính), `OverdueLoans` đang mở trong kỳ và `FineRevenueTrend`. Kỳ hiện tại không có dữ liệu trả KPI `Current = 0` và 4 danh sách rỗng (`UC-14 [E1]`).
- Kiểm thử: `tests/LIBERO.Api.Tests/Domain/ReportPeriodRulesTests.cs`, `tests/LIBERO.Api.Tests/Reports/DashboardEndpointsTests.cs`, `tests/LIBERO.Api.Tests/Reports/ReportSummaryEndpointsTests.cs`.

