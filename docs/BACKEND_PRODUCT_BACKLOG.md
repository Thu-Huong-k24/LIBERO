# LIBERO — Product Backlog Backend (10 ngày, 3 người)

Phạm vi: xây `src/LIBERO.Api` (ASP.NET Core + EF Core + PostgreSQL) theo `LIBERO.Contracts` v2.1.0.
Nguồn: `docs/libero-srs/` (SRS v1.0), `docs/api-contracts/CONTRACT_MAPPING.md` (55 endpoint), `ARCHITECTURE_DECISIONS.md`, `PARALLEL_WORK_HANDOFF.md`, `database/scripts/0001_init_schema.sql`.
Hiện trạng khi lập backlog: `src/LIBERO.Api` chỉ có `appsettings.Development.json`, chưa có `.csproj`, controller hay service. `LIBERO.sln` đã có ở gốc repo.

## 1. Kết luận về khả năng hoàn thành

| Hạng mục | Người-ngày (PD) |
|---|---|
| Năng lực: 3 người × 10 ngày | 30 |
| Trừ Ngày 10 (tích hợp, sửa lỗi, cập nhật tài liệu) | **27 khả dụng** |
| Nhu cầu: Must + Should (cam kết) | **26,9** |
| Nhu cầu: Stretch (làm nếu dư) | 5,7 |
| Nhu cầu: Could (để sau sprint) | 4,0 |
| **Tổng toàn bộ backend** | **36,6** |

- **Toàn bộ 55 endpoint trong 10 ngày với 3 người không khả thi** theo ước lượng này (cần 36,6 PD, chỉ có 27 PD). Muốn làm đủ cần thêm khoảng 10 PD hoặc kéo dài sprint.
- **Cam kết thực tế:** 35/55 endpoint cùng job nền, email và Audit Log. Luồng nghiệp vụ lõi (đăng nhập, tra cứu, đặt giữ, mượn, trả, gia hạn, phạt, quản lý sách và người dùng) chạy end-to-end trên PostgreSQL.
- **Stretch:** thêm 16 endpoint nếu bám kịp lịch. **Could:** 4 endpoint (import/export sách, xuất báo cáo) và hạ tầng.
- Ước lượng là người-ngày làm việc tập trung (khoảng 6 giờ), đã gồm viết test. Đây là ước lượng của tôi, chưa qua planning poker; nhóm nên rà lại ở buổi họp đầu Ngày 1.
- Nếu nhóm dùng Claude Code để sinh khung CRUD, phần Stretch có thể kéo vào cam kết. Đừng dựa vào điều này khi lập kế hoạch ban đầu.

## 2. Phân vai

| Người | Vai trò | Sở hữu thư mục chính (giảm xung đột merge) | Cam kết (PD) | Stretch (PD) |
|---|---|---|---|---|
| **A** | Platform, Identity, Admin | `Data/` (DbContext, migration), `Auth/`, `Admin/`, `Notifications/`, `Email/` | 9,3 | 1,8 |
| **B** | Catalog, Inventory, reader read-model, hạ tầng test | `Catalog/`, `Inventory/`, `Fines/`, `Middleware/`, `tests/…/Infrastructure` | 8,5 | 2,1 |
| **C** | Circulation (đặt giữ, mượn, trả, gia hạn), job nền | `Reservations/`, `Loans/`, `Domain/`, `Jobs/` | 9,1 | 1,8 |

Quy tắc phối hợp:
- Mỗi người làm trên nhánh riêng `feat/BE-xxx-ten-ngan`, merge vào `master` qua PR có người khác review. Pair review chéo: A↔B, C review cả hai.
- Không tự đổi DTO, route, mã lỗi hay enum. Cần đổi thì sửa `LIBERO.Contracts` và `CONTRACT_CHANGELOG.md`, tăng version, báo cả nhóm (theo `PARALLEL_WORK_HANDOFF.md` §0).
- Ghi mã FR/BR/UC vào tên test và commit message (quy ước của `docs/libero-srs/AGENTS.md`).
- Họp đứng 10 phút mỗi sáng, chỉ báo: xong gì, chặn gì, cần gì từ ai.

## 3. Mốc và cổng chất lượng

| Mốc | Hạn | Điều kiện đạt | Phục vụ |
|---|---|---|---|
| **G1 – Nền tảng** | Giữa Ngày 3 | Skeleton + DbContext + migration chạy trên PostgreSQL; JWT/RBAC; middleware lỗi → `ApiError`; test harness có Testcontainers và helper tạo token theo vai trò | Mở khóa mọi story nghiệp vụ |
| **M1 – Auth + Catalog đọc** | Cuối Ngày 5 | login, register, `/me`, search, detail, categories đạt tiêu chí endpoint; có dev-seed | WPF thay mock Auth và Catalog |
| **M2 – Đặt giữ** | Cuối Ngày 5 | 6 endpoint reservations + test đồng thời BR-39 | WPF thay mock Reservations |
| **M3 – Mượn/trả** | Cuối Ngày 8 | eligibility, `POST /loans`, return, renew, loans/fines của độc giả, thu phạt | WPF thay mock Loan Desk |
| **M4 – Quản lý sách và người dùng** | Cuối Ngày 7 | `POST/PUT /books`, lookup, stats, admin users, config GET | WPF thay mock Books và Users |
| **M5 – Job nền, email, config ghi, audit** | Cuối Ngày 9 | job hết hạn đặt giữ, email, `PUT /admin/config`, smtp-test, audit-logs | Tích hợp cuối |
| **Ngày 10** | Cuối Ngày 10 | Chạy WPF thật trên DB seed cho các luồng M1–M4; cập nhật trạng thái "Đã triển khai" trong `CONTRACT_MAPPING.md`; báo cáo phần chưa làm | Bàn giao |

## 4. Product Backlog

Ưu tiên: **Must** (cam kết, phải xong), **Should** (cam kết), **Stretch** (làm khi dư), **Could** (sau sprint).
PD = người-ngày, đã gồm test. "Contract #" là số thứ tự endpoint trong `CONTRACT_MAPPING.md` §1.

### EP-0. Nền tảng

| ID | Story | Contract # / FR / BR | PD | Chủ | Ưu tiên | Phụ thuộc |
|---|---|---|---|---|---|---|
| BE-001 | Tạo project `LIBERO.Api`, thêm vào `LIBERO.sln`, tham chiếu `LIBERO.Contracts`. Thử restore/build EF Core + Npgsql + JwtBearer + BCrypt trên `net10.0`, nếu thiếu gói thì lùi `net8.0` (D-A2). `docker-compose` PostgreSQL 16, user-secrets, CI chạy 3 lệnh build riêng. | NFR-13 | 0,5 | A | Must | – |
| BE-002 | `DbContext`, entity và cấu hình EF khớp `database/scripts/0001_init_schema.sql` (15 bảng). Migration đầu, kiểm tra schema EF khớp script SQL. Helper `SELECT … FOR UPDATE` và quy ước khóa theo `BookCopyId` tăng dần. Lưu thời gian `timestamptz` UTC. | DR, BR-38, BR-39 | 1,5 | A | Must | BE-001 |
| BE-003 | JWT HS256 (claim `sub`, `role`, `jti`; thời hạn từ cấu hình, mặc định 480 phút theo D-A3). Policy phân quyền theo vai trò (BR-32). Hook `OnTokenValidated` kiểm `UserStatus == Active` (D-27). Accessor lấy người dùng hiện tại từ token. | AC-01, AC-02, NFR-06, BR-32, BR-41, BR-42 | 1,0 | B | Must | BE-001 |
| BE-004 | Middleware lỗi → `ApiError`. `InvalidModelStateResponseFactory` → `FieldErrors`. JSON camelCase, enum dạng chuỗi PascalCase. Dạng 401/403/404/409. | BR-41…45 | 0,5 | B | Must | BE-001 |
| BE-005 | Test harness: `WebApplicationFactory` + Testcontainers PostgreSQL, builder dữ liệu, helper tạo token theo vai trò, helper chạy 2 request đồng thời. Chạy được `dotnet test` mà không cần WPF. | PARALLEL §3.3 | 1,0 | B | Must | BE-002, BE-003 |
| BE-006 | Dịch vụ Audit Log, ghi từ Phase 1 (hành động, đối tượng, người thực hiện). | BR-36 | 0,5 | A | Must | BE-002 |
| BE-007 | Bootstrap Admin từ biến môi trường `LIBERO_BOOTSTRAP_ADMIN_EMAIL/PASSWORD` (D-A5). Script `database/dev-seed`: sách, 30 thể loại, người dùng demo mỗi vai trò, chỉ cho Development. | D-A5 | 0,5 | A | Must | BE-002 |
| BE-008 | Dịch vụ tạo thông báo (ghi bảng `notifications`, gắn `NotificationTargets`). `IEmailSender` có bản no-op/log để các story khác gọi trước khi có email thật. | BR-25 | 0,5 | A | Must | BE-002 |
| BE-009 | Dịch vụ email: MailKit STARTTLS, đọc SMTP từ `system_configs`, App Password mã hóa khi lưu, lỗi SMTP chỉ ghi nhận và gửi lại lượt sau, không làm hỏng transaction nghiệp vụ. Dev dùng Mailpit. | FR-NTF-03, BR-11, NFR-05 | 1,0 | A | Should | BE-008 |

### EP-1. Identity và Admin (A)

| ID | Story | Contract # / FR / BR | PD | Chủ | Ưu tiên | Phụ thuộc |
|---|---|---|---|---|---|---|
| BE-101 | `POST /auth/login` bằng email hoặc UserCode. BCrypt (work factor 12). Sai 5 lần liên tiếp thì khóa tài khoản và thông báo Admin, đăng nhập thành công reset bộ đếm. Lỗi `INVALID_CREDENTIALS` (401), `ACCOUNT_LOCKED` (403). | #1; FR-AUTH-01/02/03; BR-28, BR-29 | 1,0 | A | Must | BE-003, BE-008 |
| BE-102 | `POST /auth/register`: vai trò Reader, UserCode do server sinh, chặn trùng Email và IdentityNumber. | #2; FR-AUTH-06; BR-26, BR-27 | 0,5 | A | Must | BE-002 |
| BE-103 | `GET/PUT /me`, `PUT /me/password` (kiểm mật khẩu hiện tại, `WRONG_CURRENT_PASSWORD`). | #6, #7, #8; FR-ACC-01/02 | 0,5 | A | Must | BE-003 |
| BE-105 | Admin users: danh sách phân trang phía server (lọc Role, Status, tìm theo mã/tên/email), tạo (UserCode sinh theo tiền tố), sửa và đổi vai trò (Audit), khóa/mở khóa kèm lý do, chặn tự khóa. | #9–#12; FR-USER-01…04; BR-30, BR-33, BR-34 | 1,5 | A | Must | BE-006 |
| BE-106 | `GET /admin/config` (không trả App Password, chỉ `IsAppPasswordSet`). Giá trị mặc định MaxBooks, LoanDays, FineRate, ReserveHours. | #42; FR-CFG-01 | 0,3 | A | Must | BE-002 |
| BE-107 | `PUT /admin/config` (hiệu lực cho giao dịch sau, không hồi tố; Audit `CONFIG_CHANGE`) và `POST /admin/config/smtp-test`. | #43, #44; FR-CFG-01/02; BR-35 | 0,7 | A | Should | BE-009 |
| BE-108 | `GET /admin/audit-logs` chỉ đọc, mới nhất trước, lọc theo thời gian/người dùng/hành động. | #45; FR-CFG-03; BR-36 | 0,3 | A | Should | BE-006 |
| BE-104 | Quên mật khẩu: `forgot-password`, `verify-otp`, `reset-password`. OTP 6 số, hiệu lực 5 phút, dùng một lần, sai lần thứ 5 thì vô hiệu. Ghi Audit `PASSWORD_RESET`. | #3, #4, #5; FR-AUTH-07; BR-31; AC-09 | 1,0 | A | Stretch | BE-009 |
| BE-110 | `GET /public/opening-hours` (Đang mở/Đóng cửa, T2–T7 07:30–20:00). | #49; FR-AUTH-08; BR-37 | 0,3 | A | Stretch | BE-002 |
| BE-111 | Notifications: `GET /notifications` (lọc chưa đọc, `UnreadCount`), `PUT …/{id}/read`, `PUT …/read-all`. | #46–#48; FR-NTF-01/02 | 0,5 | A | Stretch | BE-008 |

### EP-2. Catalog và Inventory (B)

| ID | Story | Contract # / FR / BR | PD | Chủ | Ưu tiên | Phụ thuộc |
|---|---|---|---|---|---|---|
| BE-201 | `GET /categories`; `GET /books/search`: tìm không phân biệt hoa/thường và dấu tiếng Việt (cột `search_text` chuẩn hóa + GIN index), ISBN có/không gạch, lọc thể loại và trạng thái theo BR-08 (N > 3, 1–3, 0), phân trang. Ẩn sách `IsActive=false` với Reader. Mục tiêu < 2 giây (NFR-02). | #13, #20; FR-CAT-01/02/03/05; BR-08; NFR-02 | 1,5 | B | Must | BE-005 |
| BE-202 | `GET /books/{id}`: chi tiết đầy đủ; `IsWishlisted` và `CanReview` để null cho tới khi có BE-207/208. | #14; FR-CAT-04 | 0,5 | B | Must | BE-201 |
| BE-203 | `POST /books` và `PUT /books/{id}`: sinh `CopyCount` mã vạch liên tiếp từ `StartBarcode`, tìm-hoặc-tạo tác giả và thể loại, chặn ISBN/barcode trùng, nhập thêm bản sao, `IsActive=false` thay cho xóa cứng, Audit "Nhập kho". | #16, #17; FR-BOOK-02/03/08; BR-19, BR-20, BR-21 | 2,0 | B | Must | BE-006 |
| BE-204 | `GET /books/lookup?isbn=`: tra theo ISBN hoặc Barcode. Với `ForCheckout` + `UserCode` chọn bản sao cho mượn, ưu tiên bản đã giữ cho đúng độc giả. `BOOK_UNAVAILABLE` (409). | #15; FR-DESK-02; BR-13 | 0,7 | B | Must | BE-203 |
| BE-205 | `GET /books/inventory/stats`: Total, Available, Borrowed+Reserved, Damaged, Lost. | #50; FR-BOOK-01 | 0,3 | B | Must | BE-203 |
| BE-304 | `GET /loans/mine` (`OnlyActive`, `CanRenew` theo BR-03) và `GET /fines/mine`; chỉ trả dữ liệu của người trong token. | #36, #38; FR-LOAN-01/02/03 | 0,5 | B | Must | BE-310 |
| BE-306 | `GET /fines` (lọc UserCode, Status) và `PUT /fines/{id}/collect` (Unpaid → Paid, ghi `PaidAt` và `CollectedBy`, Audit "Thu phạt", `FINE_ALREADY_PAID`). | #54, #55; FR-DESK-07; BR-16 | 0,5 | B | Must | BE-303 |
| BE-206 | `GET /books/{id}/loans` lịch sử mượn của một đầu sách. | #51 | 0,3 | B | Stretch | BE-310 |
| BE-207 | Wishlist: `POST/DELETE /wishlist/{bookId}` (thêm trùng bỏ qua, xóa không có = 204) và `GET /wishlist`. Điền `IsWishlisted`. | #27–#29; FR-WISH-01/02; BR-40 | 0,5 | B | Stretch | BE-202 |
| BE-208 | Reviews: `GET/POST /books/{id}/reviews`. Rating 1–5, nhận xét bắt buộc ≤ 1.000 ký tự, chỉ khi đã mượn và trả (BR-10), cập nhật `RatingAverage`. Điền `CanReview`. | #30, #31; FR-REV-01/02; BR-10, BR-24 | 0,8 | B | Stretch | BE-303 |
| BE-210 | `POST /books/{id}/cover`: JPG/PNG/WEBP ≤ 5 MB, lưu file và trả `BookDetailDto`. | #52; FR-BOOK-04; BR-22 | 0,5 | B | Stretch | BE-203 |
| BE-209 | Import/Export: `POST /books/import` (preview/commit, ≤ 10 MB, kiểm từng dòng), `GET /books/import/template`, `GET /books/export` (Excel/CSV, chọn cột). Cần thư viện Excel (đề xuất ClosedXML). | #18, #19, #53; FR-BOOK-06/07; BR-23 | 2,0 | B | Could | BE-203 |

### EP-3. Circulation (C)

Ghi chú: logic nghiệp vụ đã có bản mock ở client (`src/LIBERO/Models/LoanPolicy.cs`, `Services/Data/MockLoanService.cs`) có thể tham khảo khi cài đặt trên API. Khác biệt cần chú ý: số ngày trễ phải tính theo **ngày lịch giờ Asia/Ho_Chi_Minh** (D-05), trong khi dữ liệu server lưu UTC.

| ID | Story | Contract # / FR / BR | PD | Chủ | Ưu tiên | Phụ thuộc |
|---|---|---|---|---|---|---|
| BE-310 | Tầng domain thuần (không DB) kèm unit test: số ngày trễ theo ngày lịch, phạt trễ `OverdueDays × FineRate`, đền bù `100% giá + 20.000 ₫`, điều kiện gia hạn BR-03, máy trạng thái bản sao/đơn giữ/phiếu mượn. Làm ở Ngày 1–2 khi chờ DbContext; các story BE-301/302/303 chỉ còn phần truy cập DB và API. | FR-DESK-05/06; BR-03, BR-05, BR-06, BR-09, BR-13, BR-18; AC-06, AC-08 | 0,8 | C | Must | – |
| BE-301 | Reservations: `POST /reservations` (transaction + khóa bản sao, hạn = `ReserveHours`, mã RS-xxxx, `DUPLICATE_RESERVATION`, `READER_HAS_UNPAID_FINES`, `BOOK_UNAVAILABLE`, `CONCURRENCY_CONFLICT`, gọi `IEmailSender`), `GET /reservations/mine`, `DELETE /reservations/{id}/cancel` (chỉ chủ đơn, Pending/Confirmed, hoàn tồn). Hàng đợi thủ thư: `GET /reservations`, `PUT …/confirm`, `PUT …/reject` (hoàn tồn +1, thông báo). | #21–#26; FR-RES-01…05; BR-04, BR-09, BR-14, BR-15, BR-39; AC-04, AC-05, AC-10 | 2,2 | C | Must | BE-002, BE-005, BE-310 |
| BE-302 | `GET /readers/{code}/eligibility` (kiểm theo thứ tự: khóa → nợ phạt → quá hạn → hạn mức) và `POST /loans` (một transaction cho cả phiếu, khóa bản sao theo `BookCopyId` tăng dần, bản `Reserved` của đúng độc giả thì hoàn tất đơn, hạn = nay + `LoanDays`, Audit). Lỗi `LOAN_LIMIT_EXCEEDED`, `COPY_NOT_AVAILABLE`, `READER_HAS_UNPAID_FINES`, `ACCOUNT_LOCKED`. | #32, #33; FR-DESK-01/02/03; BR-02, BR-07, BR-12, BR-13, BR-38; AC-03 | 1,8 | C | Must | BE-301, BE-204 |
| BE-303 | `GET /loans/by-barcode/{barcode}` (phiếu đang mở, phạt tạm tính, đền bù) và `POST /loans/{id}/return`: Good → bản sao `Available` và +1 tồn; Damaged/Lost → `Withdrawn` và không cộng lại; tạo Fine quá hạn và/hoặc đền bù; `CashCollected=true` thì Fine `Paid`. `LOAN_ALREADY_RETURNED`. | #34, #35; FR-DESK-04…07; BR-05, BR-06, BR-16, BR-17, BR-18; AC-06, AC-08 | 2,1 | C | Must | BE-302 |
| BE-305 | `POST /loans/{id}/renew`: +7 ngày, tối đa 1 lần, 4 điều kiện BR-03. Lỗi `RENEWAL_LIMIT_REACHED`, `LOAN_OVERDUE`, `READER_HAS_UNPAID_FINES`, `BOOK_RESERVED_BY_OTHERS`. | #37; FR-REN-01; BR-03 | 0,5 | C | Must | BE-302 |
| BE-311 | Bộ test đồng thời trên PostgreSQL thật: hai request đặt giữ bản cuối, hai phiếu mượn cùng tập sách theo thứ tự khác nhau (không deadlock), hủy và xác nhận song song cùng một đơn. Kiểm tồn kho không âm sau mọi kịch bản. | AC-04, AC-05; BR-38, BR-39; NFR-08 | 0,7 | C | Must | BE-301, BE-302 |
| BE-309 | Job nền (`BackgroundService`): hết hạn đặt giữ mỗi 15 phút (hoàn tồn, thông báo), đánh dấu phiếu Overdue, nhắc trả trước 2 ngày, nhắc đơn giữ sắp hết hạn 12 giờ. Mỗi lần chạy trong transaction có khóa. | FR-RES-06, FR-NTF-03, FR-JOB-01; BR-04, BR-09, BR-17; UC-20 | 1,0 | C | Should | BE-301, BE-009 |
| BE-307 | `GET /dashboard` (một phần theo vai trò trong token) và `GET /reports/summary` (Last3Months/Last6Months/ThisYear, KPI so với kỳ trước, xu hướng, top sách, danh sách quá hạn, doanh thu phạt, kỳ rỗng trả KPI 0). | #39, #40; FR-RPT-01…04, FR-LOAN-04; UC-14 | 1,8 | C | Stretch | BE-303 |
| BE-308 | `GET /reports/export` (PDF/Excel theo cờ `Include*`, Audit "Export"). Cần thư viện PDF (đề xuất QuestPDF). | #41; FR-RPT-05 | 1,0 | C | Could | BE-307 |

### EP-4. Phi chức năng và vận hành (Could)

| ID | Story | FR / NFR | PD | Chủ | Ưu tiên |
|---|---|---|---|---|---|
| BE-401 | Dockerfile API, health check, `restart: always`, chuyển HTTP → HTTPS (308). | NFR-07, NFR-09 | 0,5 | A | Could |
| BE-402 | `BackupJob`: `pg_dump` hằng ngày 02:00, giữ 7 bản. | NFR-10 | 0,5 | A | Could |

## 5. Lịch 10 ngày theo người

Ngày 1 bắt đầu Thứ Hai 07/12/2026 (giả định), Ngày 10 là Thứ Sáu 18/12/2026. Điều chỉnh nếu lịch thực tế khác.

| Ngày | A – Platform, Identity, Admin | B – Catalog, Inventory | C – Circulation |
|---|---|---|---|
| **1** | BE-001 skeleton (đẩy lên trước trưa), bắt đầu BE-002 | BE-004 middleware lỗi; bắt đầu BE-003 JWT/RBAC | BE-310 domain thuần và unit test (không cần DB) |
| **2** | BE-002 hoàn thành entity, migration, helper khóa | BE-003 xong; bắt đầu BE-005 test harness | BE-310 tiếp tục; dựng khung service Reservation |
| **3** | **G1.** BE-006 Audit; BE-101 login + khóa | BE-005 xong; bắt đầu BE-201 search/categories | BE-301: `POST /reservations` có khóa |
| **4** | BE-101 xong; BE-102 register | BE-201 xong (NFR-02 < 2 giây) | BE-301: mine, cancel, confirm/reject |
| **5** | **M1/M2.** BE-103 `/me`; BE-007 bootstrap + dev-seed | BE-202 detail; bắt đầu BE-203 | BE-311 test đồng thời đặt giữ; BE-302 eligibility |
| **6** | BE-105 admin users | BE-203 thêm/sửa sách và bản sao | BE-302 `POST /loans` (transaction nhiều sách) |
| **7** | **M4.** BE-105 xong; BE-106 config GET; BE-008 thông báo | BE-203 xong; BE-204 lookup | BE-302 xong; BE-303 phần preview theo barcode |
| **8** | **M3.** BE-008 xong; BE-009 email | BE-205 stats; BE-304 loans/fines của tôi | BE-303 return + tạo Fine; BE-305 renew; BE-311 phần mượn/trả |
| **9** | **M5.** BE-009 xong; BE-107 config PUT + smtp-test; BE-108 audit-logs | BE-306 thu phạt; bắt đầu Stretch: BE-207 wishlist | BE-309 job nền |
| **10** | Tích hợp với WPF; sửa lỗi; Stretch: BE-110, BE-111 | Tích hợp; sửa lỗi; Stretch: BE-206, BE-208 | Tích hợp; sửa lỗi; Stretch: bắt đầu BE-307 |

Thứ tự ưu tiên khi dư thời gian (Stretch): BE-104 OTP → BE-307 dashboard/báo cáo → BE-208 reviews → BE-207 wishlist → BE-111 notifications → BE-210 cover → BE-110 giờ mở cửa → BE-206 lịch sử đầu sách.

Cắt giảm khi trễ: bỏ từ dưới lên trong nhóm Should (BE-108 → BE-107 → BE-309 → BE-009). Không cắt Must: BE-311 (test đồng thời) là điều kiện chấp nhận AC-05.

## 6. Definition of Done

**Mỗi endpoint đạt khi** (theo `PARALLEL_WORK_HANDOFF.md` §3.2):
1. Route, method, quyền, request, response đúng `CONTRACT_MAPPING.md`, kiểm bằng test dùng chính DTO của Contracts.
2. Mọi trạng thái lỗi liệt kê trả `ApiError` đúng HTTP và `Code`; 400 có `FieldErrors`.
3. Có test 401 (không token) và 403 (sai vai trò); nếu dữ liệu theo chủ sở hữu thì có test truy cập chéo.
4. Mỗi quy tắc nghiệp vụ nêu ở §2 của mapping có ít nhất một test.
5. Không trả trường bí mật (mật khẩu, hash, OTP, App Password); build sạch, không thêm cảnh báo nullable.
6. Cập nhật cột "Trạng thái BE" trong `CONTRACT_MAPPING.md` thành "Đã triển khai" trong cùng PR.

**Mỗi thao tác tranh chấp** (đặt giữ, mượn, trả, hủy, từ chối, hết hạn, thu phạt, gia hạn): chạy trong một transaction, khóa `BookCopy` theo `BookCopyId` tăng dần rồi mới khóa `Book`, và có test đồng thời.

**Mỗi PR:** build `LIBERO.Contracts`, `LIBERO.Api`, `LIBERO` (WPF) đều xanh; `dotnet test` pass; có người khác review; không có secret trong repo.

## 7. Rủi ro và điểm cần chốt trước Ngày 1

| # | Vấn đề | Tác động | Mặc định tôi đề xuất |
|---|---|---|---|
| 1 | **SRS và Contracts mâu thuẫn:** SRS ghi tiền tố `/api/v1`, envelope `{data, meta}`, đường dẫn khác (vd. `/loans/{id}/renew`, `/auth/forgot-password/request-otp`), refresh token 7 ngày, `Idempotency-Key`. Contracts v2.1.0 dùng `/api/...`, trả DTO trực tiếp, không refresh token (D-A3), không idempotency. | Nếu không chốt, FE và BE làm lệch nhau | **Theo Contracts v2.1.0** (handoff ghi đây là hợp đồng duy nhất có hiệu lực). Ghi các điểm lệch (FR-AUTH-09 refresh token, Idempotency-Key, NFR-10 sao lưu) vào `CONTRACT_CHANGELOG.md` để sửa SRS hoặc đưa vào backlog sau |
| 2 | Test đồng thời cần PostgreSQL thật | Máy thiếu Docker thì không chạy được BE-005/BE-311 | Cả 3 người cài Docker Desktop trước Ngày 1; CI cũng dùng Testcontainers |
| 3 | Gói NuGet chưa chắc chạy trên `net10.0` | Mất thời gian ở Ngày 1 | BE-001 thử trước; nếu lỗi dùng `net8.0` + gói 8.x, không đổi Contracts |
| 4 | SMTP thật cần App Password | Không thể kiểm email thật | Dev dùng Mailpit; kiểm SMTP thật một lần ở Ngày 9; không commit credential |
| 5 | Schema SQL (`database/scripts/0001`) và migration EF có thể lệch | Hỏng dữ liệu khi triển khai | BE-002 kiểm tự động schema EF khớp script SQL; coi script SQL là chuẩn |
| 6 | FE chưa có `HttpClient` và lớp `Services/Api` | Không thể tích hợp ở Ngày 10 nếu FE chưa sẵn sàng | Việc FE (Task F1 trong handoff) nằm ngoài backlog này; cần người nhận từ Ngày 3 |
| 7 | Thư mục `LIBERO/` ở gốc repo (chưa theo dõi bởi git) có vẻ là bản sao của repo | Dễ sửa nhầm bản | Xác nhận và xóa/di chuyển trước Ngày 1 |
| 8 | Ước lượng chưa qua planning poker | Lệch tiến độ | Rà lại ở họp Ngày 1; xem Ngày 5 là điểm kiểm tra: nếu M1 và M2 chưa xong, cắt Should ngay |

## 8. Phụ lục: ánh xạ 55 endpoint → story

| # | Endpoint | Story | Chủ | Ưu tiên |
|---|---|---|---|---|
| 1 | POST /auth/login | BE-101 | A | Must |
| 2 | POST /auth/register | BE-102 | A | Must |
| 3–5 | POST /auth/forgot-password, verify-otp, reset-password | BE-104 | A | Stretch |
| 6–8 | GET/PUT /me, PUT /me/password | BE-103 | A | Must |
| 9–12 | /admin/users (list, create, update, lock) | BE-105 | A | Must |
| 13, 20 | GET /books/search, GET /categories | BE-201 | B | Must |
| 14 | GET /books/{id} | BE-202 | B | Must |
| 15 | GET /books/lookup | BE-204 | B | Must |
| 16, 17 | POST /books, PUT /books/{id} | BE-203 | B | Must |
| 18, 19, 53 | Import, export, template | BE-209 | B | Could |
| 21–26 | Reservations (6 endpoint) | BE-301 | C | Must |
| 27–29 | Wishlist | BE-207 | B | Stretch |
| 30, 31 | Reviews | BE-208 | B | Stretch |
| 32, 33 | GET /readers/{code}/eligibility, POST /loans | BE-302 | C | Must |
| 34, 35 | GET /loans/by-barcode, POST /loans/{id}/return | BE-303 | C | Must |
| 36, 38 | GET /loans/mine, GET /fines/mine | BE-304 | B | Must |
| 37 | POST /loans/{id}/renew | BE-305 | C | Must |
| 39, 40 | GET /dashboard, GET /reports/summary | BE-307 | C | Stretch |
| 41 | GET /reports/export | BE-308 | C | Could |
| 42 | GET /admin/config | BE-106 | A | Must |
| 43, 44 | PUT /admin/config, POST smtp-test | BE-107 | A | Should |
| 45 | GET /admin/audit-logs | BE-108 | A | Should |
| 46–48 | Notifications (3 endpoint) | BE-111 | A | Stretch |
| 49 | GET /public/opening-hours | BE-110 | A | Stretch |
| 50 | GET /books/inventory/stats | BE-205 | B | Must |
| 51 | GET /books/{id}/loans | BE-206 | B | Stretch |
| 52 | POST /books/{id}/cover | BE-210 | B | Stretch |
| 54, 55 | GET /fines, PUT /fines/{id}/collect | BE-306 | B | Must |

Đối chiếu số lượng: Must 32 endpoint, Should 3 (#43, #44, #45), Stretch 16, Could 4; tổng 55.
Việc không phải endpoint: BE-001…009, BE-309, BE-310, BE-311, BE-401, BE-402.
