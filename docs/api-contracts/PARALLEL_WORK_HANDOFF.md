# LIBERO — Bàn giao làm việc song song FE / BE

**Hợp đồng duy nhất có hiệu lực: `LIBERO.Contracts` v2.1.0.** Tài liệu gốc để tra cứu: `CONTRACT_MAPPING.md` (endpoint, DTO, quyền, lỗi, quy tắc, trạng thái chuyển tiếp), `CONTRACT_TRACEABILITY_MATRIX.md` (yêu cầu ↔ contract), `ARCHITECTURE_DECISIONS.md` (quyết định), `CONTRACT_CHANGELOG.md` (thay đổi), `SE104_REUSE_AUDIT.md` (tái sử dụng SE104).

## 0. Quy tắc chung cho cả hai agent

1. Không tự đổi DTO, route, mã lỗi, enum hay quy tắc nghiệp vụ. Cần đổi → sửa `src/LIBERO.Contracts` **và** `CONTRACT_CHANGELOG.md`, tăng `<Version>` + `ContractVersion.Current`, và báo agent còn lại trong mô tả thay đổi.
2. Khi tài liệu không đủ, dùng mặc định `Provisional` trong `ARCHITECTURE_DECISIONS.md`; không tự chọn khác.
3. Hoàn thành hợp đồng ≠ đã triển khai. Chỉ ghi "đã triển khai" khi có code + test đạt (xem §3.2).
4. FE và BE phải build độc lập: `dotnet build src/LIBERO.Contracts`, `dotnet build src/LIBERO.Api`, `dotnet build src/LIBERO` (WPF, Windows). Không project nào tham chiếu WPF ngoài WPF; `LIBERO.Api` không tham chiếu WPF.
5. Không đưa secret vào repo (JWT key, SMTP, mật khẩu Admin): dùng user-secrets/biến môi trường.

## 1. FE agent (WPF, mock trước)

**Làm tiếp UI và các luồng của prototype bằng mock service. Không chờ API thật.**

- **Việc đầu tiên:** thêm `ProjectReference` từ `src/LIBERO/LIBERO.csproj` tới `src/LIBERO.Contracts` (cùng `net8`, tương thích; không đổi TFM của WPF). Từ đó mock service **trả và nhận đúng các DTO của Contracts**; không tạo DTO song song trong `Models/` cho dữ liệu đi qua API (model hiển thị riêng của ViewModel được phép nhưng phải ánh xạ từ DTO).
- **Cấu trúc service:** mỗi nhóm chức năng một interface trong `Services/Interfaces/` (ví dụ `IAuthService`, `IBookCatalogService`, `IReservationService`, `ILoanDeskService`, `IFineService`, `IWishlistService`, `IReviewService`, `INotificationService` đã có, `IDashboardService`, `IReportService`, `IUserAdminService`, `ISystemConfigService`, `IAuditLogService`). Mock ở `Services/Mock/`, bản API ở `Services/Api/` (chưa viết). Chọn bản nào bằng một cờ cấu hình DI (`Api:UseMock` hoặc theo từng nhóm), để thay từng service độc lập.
- **Mock phải mô phỏng đúng contract:** trả `PagedResult<T>`; lỗi trả/ném `ApiError` với đúng `Code` trong `ApiErrorCodes` (ví dụ mượn khi nợ phạt → `READER_HAS_UNPAID_FINES`); tôn trọng các quy tắc trong `CONTRACT_MAPPING.md` §5 (trạng thái, tồn kho, hạn mức).
- **Xử lý lỗi UI:** 401 → về đăng nhập; 403 `ACCOUNT_LOCKED` → thông báo BR-29 và đăng xuất; 400 → hiển thị `FieldErrors` cạnh ô; 409 → toast `Message` theo `Code`; 404 → trạng thái trống/không tìm thấy.
- **Đăng xuất / ghi nhớ đăng nhập:** thuần client (D-12): đăng xuất xóa token; "Ghi nhớ đăng nhập" lưu token bằng DPAPI. Không có endpoint.
- **Chỗ prototype cần điều chỉnh khi nối API:** hộp thoại hồ sơ nhân viên thêm "Mật khẩu hiện tại" (D-09); màn thu phạt cho thủ thư (D-01) chưa có trong prototype; ẩn dòng "Sinh viên · Khoa" (D-23); không làm thông báo 'đổi vai trò chờ duyệt' (D-24).
- **Không làm:** gọi HTTP thật, thêm `HttpClient`, tự đặt route/mã lỗi, đổi theme/palette, đổi TFM.

## 2. BE agent (backend riêng `LIBERO.Api`)

- **Tạo** `src/LIBERO.Api` (một project: `Controllers/`, `Services/`, `Repositories/` nếu cần, `Data/`, `Middleware/`, `Jobs/`), thêm vào `LIBERO.sln` và `ProjectReference` tới `LIBERO.Contracts`. DB PostgreSQL (D-A1). Target framework dự kiến `net10.0`; **bước đầu tiên là restore/build thử EF Core + Npgsql + JwtBearer + BCrypt trên net10, nếu có gói không khả dụng thì dùng `net8.0` + gói 8.x** (D-A2). Contracts giữ `net8.0`.
- **Chỉ tái sử dụng từ SE104** các mục xếp Reuse/Adapt trong `SE104_REUSE_AUDIT.md` §5.1 (JWT Bearer config, sinh token ngẫu nhiên, BCrypt, mẫu `IEntityTypeConfiguration`, phong cách controller, MailKit sau khi đưa SMTP ra cấu hình). **Không** sao chép: entity/migration/service kho (Warehouse, Product, Note, Supplier, Shift…), seed user/refresh token, Redis, Hangfire, AutoMapper, Autofac, quyền theo kho, và **không bao giờ** sao chép secret hay credential cứng. Không sửa thư mục SE104.
- **Phần chung phải có trước nghiệp vụ:** middleware lỗi → `ApiError`; `InvalidModelStateResponseFactory` → `ApiError.FieldErrors` (dùng DataAnnotations đã có trong Contracts); xác thực JWT (role claim, UTC, kiểm `UserStatus` mỗi request — D-27); phân quyền theo vai trò + kiểm quyền sở hữu; bootstrap Admin từ biến môi trường (D-A5); migration mới; Audit Log (ghi từ Phase 1).
- **Thứ tự triển khai** (theo D-20): xem §4. Mỗi endpoint làm đúng route/quyền/request/response/lỗi trong `CONTRACT_MAPPING.md`; thao tác có tranh chấp phải theo §5 của file đó (transaction + `SELECT … FOR UPDATE`, khóa theo `BookCopyId` tăng dần).
- **Test bắt buộc cho luật quan trọng:** BR-01/05/07 (điều kiện mượn), BR-03 (gia hạn), BR-04/09/14/15 (đặt giữ + tồn kho), BR-13, BR-16/18 (trả, phạt, Withdrawn), BR-28/29 (khóa), BR-32 (mỗi endpoint × mỗi role: 401/403), BR-39 (hai request đồng thời cho bản cuối → đúng một thành công, một 409).
- **Không** tuyên bố endpoint hoàn tất cho đến khi code + test liên quan đã chạy và đạt; báo cáo ghi rõ phần chưa chạy.

## 3. Tích hợp

### 3.1 Khi nào thay mock bằng API thật (theo từng service, độc lập)

| Mốc | Service thay | Điều kiện BE | Điều kiện FE |
|---|---|---|---|
| M1 | Auth, Account (`/api/auth/*`, `/api/me*`), Catalog đọc (`/api/books/search`, `/{id}`, `/api/categories`) | Slice 1 (xem §4.1) đạt tiêu chí §3.2; có script `dev-seed` | Có `Services/Api/*` cho 3 service, `HttpClient` + handler gắn Bearer + ánh xạ `ApiError` |
| M2 | Reservations (độc giả + thủ thư) | Slice 2 đạt, gồm test đồng thời đặt giữ | Mock Reservations vẫn dùng được đến lúc đó |
| M3 | Loan Desk + Loans/Fines của độc giả | Slice 3 đạt (mượn, trả, gia hạn, thu phạt) | Màn Mượn/Trả chạy với mock đúng contract |
| M4 | Books quản lý (thêm/sửa/lookup/stats), Users admin | Slice 4 | |
| M5 | Phase 2 (Wishlist, Reviews, Notifications, Dashboard, Report summary) | Theo từng nhóm | |
| M6 | Phase 3 (Config/SMTP, Audit, Import/Export, hours) | Theo từng nhóm | |

Không cần hoàn tất toàn bộ FE hay BE trước M1. Mỗi mốc có thể bật riêng một nhóm bằng cờ cấu hình, còn các nhóm khác tiếp tục dùng mock.

### 3.2 Tiêu chí tối thiểu

**Endpoint đạt (readiness):**
1. Route/method/quyền/request/response đúng `CONTRACT_MAPPING.md` (kiểm bằng test API dùng chính DTO của Contracts).
2. Mọi trạng thái lỗi liệt kê trả `ApiError` đúng HTTP + `Code`; 400 có `FieldErrors`.
3. Test 401 (không token), 403 (sai role) và, nếu dữ liệu theo chủ sở hữu, test truy cập chéo.
4. Các quy tắc nghiệp vụ liệt kê ở §2 của mapping có test.
5. Không trả trường bí mật; build sạch, không cảnh báo nullable mới.

**Workflow đạt:** toàn bộ endpoint của workflow đạt; chạy được từ WPF thật trên DB seed; thao tác tranh chấp có test đồng thời; cập nhật trạng thái "Đã triển khai" trong mapping cùng commit.

### 3.3 Giữ build độc lập
- Contracts không phụ thuộc ai. BE và FE chỉ gặp nhau qua Contracts và HTTP.
- CI: ba lệnh build riêng; test BE chạy không cần WPF; test FE chạy với mock không cần BE.
- Thay đổi contract đi qua quy trình §0.1; agent còn lại cập nhật theo changelog.

## 4. Kế hoạch triển khai BE

### 4.1 Lát cắt đầu tiên (Slice 1) — khuyến nghị bắt đầu ngay

Mục tiêu: có thể **đăng nhập và duyệt sách** từ WPF thật (mốc M1).

| Phần | Nội dung |
|---|---|
| Nền | Project `LIBERO.Api`, DbContext, migration đầu (Users, Categories, Authors, Books, BookCopies, SystemConfigs, AuditLogs), middleware lỗi, validation → `FieldErrors`, JWT, bootstrap Admin, `dev-seed` (≈ vài chục sách, 30 thể loại, người dùng demo) |
| Endpoint | `POST /api/auth/login`, `POST /api/auth/register`, `GET /api/me`, `GET /api/books/search`, `GET /api/books/{id}`, `GET /api/categories` |
| DTO | `LoginRequest`, `LoginResponse`, `RegisterRequest`, `UserDto`, `BookSearchQuery`, `BookSummaryDto`, `BookDetailDto`, `CategoryDto`, `PagedResult<T>`, `ApiError`, `ApiErrorCodes`, enum `UserRole`, `UserStatus`, `BookAvailabilityStatus` |
| Luật | BR-08, BR-26, BR-27, BR-28/29, BR-41…45 |
| Chưa làm trong slice | Quên mật khẩu/OTP (cần SMTP), `IsWishlisted`/`CanReview` (trả null), đặt giữ, mượn trả |

### 4.2 Các lát tiếp theo
- **Slice 2:** `POST /api/auth/forgot-password|verify-otp|reset-password`, `PUT /api/me`, `PUT /api/me/password`, Reservations (độc giả: tạo, danh sách, hủy; thủ thư: danh sách, xác nhận, từ chối) + test đồng thời.
- **Slice 3:** `GET /api/readers/{code}/eligibility`, `GET /api/books/lookup`, `POST /api/loans`, `GET /api/loans/by-barcode/{barcode}`, `POST /api/loans/{id}/return`, `POST /api/loans/{id}/renew`, `GET /api/loans/mine`, `GET /api/fines/mine`, `GET /api/fines`, `PUT /api/fines/{id}/collect`, đọc `GET /api/admin/config`.
- **Slice 4:** `POST|PUT /api/books`, `GET /api/books/inventory/stats`, `GET /api/admin/users` + tạo/sửa/khóa.
- **Phase 2/3:** theo `CONTRACT_MAPPING.md` cột Phase.

### 4.3 Thứ tự phụ thuộc
Nền (DB, lỗi, JWT) → Users/Auth → Books/Copies → Reservations → Loans/Fines (cần Users, BookCopies, Reservations) → Notifications/Dashboard/Report (cần dữ liệu giao dịch) → Config ghi/SMTP/Audit xem/Import/Export.

## 5. Việc tiếp theo chính xác cho từng agent

**FE agent — Task F1:** thêm `ProjectReference` tới `LIBERO.Contracts`; tạo interface và mock service cho Auth, Account, Catalog (search/detail/categories) dùng DTO Contracts; thêm cờ DI chọn mock/API; xử lý `ApiError` ở lớp dùng chung (toast, 401/403); nối màn Đăng nhập, Tra cứu sách, Chi tiết sách vào các mock đó. Build WPF và báo kết quả.

**BE agent — Task B1:** thực hiện Slice 1 (§4.1). Bước 0: tạo project, restore/build thử gói trên net10 (D-A2); báo quyết định TFM cuối cùng. Sau đó nền + 6 endpoint + test (login/lock BR-28, 401/403, tìm kiếm/phân trang, `ApiError` shape). Báo rõ lệnh build/test đã chạy và kết quả.
