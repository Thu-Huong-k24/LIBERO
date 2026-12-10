# LIBERO — Product Backlog Backend theo ngày (10 ngày, 3 người)

Phạm vi: xây `src/LIBERO.Api` (ASP.NET Core + EF Core + PostgreSQL) theo `LIBERO.Contracts` v2.1.0.
Nguồn: `docs/libero-srs/` (SRS v1.0), `docs/api-contracts/CONTRACT_MAPPING.md` (55 endpoint), `ARCHITECTURE_DECISIONS.md`, `PARALLEL_WORK_HANDOFF.md`, `database/scripts/0001_init_schema.sql`.
Quy tắc hoàn thành (bắt buộc có test cho mỗi task): xem `CLAUDE.md` ở gốc repo và §5 bên dưới.
Hiện trạng khi lập backlog: `src/LIBERO.Api` chỉ có `appsettings.Development.json`; chưa có `.csproj`, controller hay service. `LIBERO.sln` và `docker-compose.yml` (PostgreSQL) đã có ở gốc repo.
Hiện trạng WPF (`src/LIBERO`): chạy hoàn toàn bằng `Mock*Service`; interface dịch vụ dùng model riêng trong `LIBERO.Models` (id kiểu `string`, `ServiceResult`); **chưa tham chiếu `LIBERO.Contracts`, chưa có `HttpClient`**; `App.xaml.cs` tạo thẳng `new Mock…Service()`.
Yêu cầu tích hợp: **không làm hết backend rồi mới nối UI một lần.** Mỗi module (lát cắt) gồm endpoint **và** phần nối UI, xong cùng ngày (xem §3.0).

## 1. Tổng quan và khả năng hoàn thành

| Hạng mục | Người-ngày (PD) |
|---|---|
| Năng lực: 3 người × 10 ngày | 30 |
| Khả dụng cho việc mới (trừ Ngày 10 dành cho tích hợp và sửa lỗi) | **27** |
| Nhu cầu: Must + Should (cam kết) | **26,9** |
| Nhu cầu: Stretch (làm nếu dư) | 5,7 |
| Nhu cầu: Could (để sau sprint) | 4,0 |
| **Tổng toàn bộ backend** | **36,6** |
| Nối UI theo lát cắt (`FE-001…FE-501`, ước lượng của tôi, chưa kiểm chứng) | **4,0** |

- **Toàn bộ 55 endpoint trong 10 ngày với 3 người không khả thi** theo ước lượng này (cần 36,6 PD, chỉ có 27 PD).
- **Cam kết:** 35/55 endpoint, cùng job nền, email và Audit Log. Các luồng lõi (đăng nhập, tra cứu, đặt giữ, mượn, trả, gia hạn, phạt, quản lý sách và người dùng) chạy end-to-end trên PostgreSQL.
- **Stretch:** thêm 16 endpoint nếu bám kịp lịch. **Could:** 4 endpoint và hạ tầng, để sau sprint.
- **Nối UI vào từng lát cắt (4,0 PD) chưa nằm trong con số 26,9 ở trên.** Còn dư khoảng 0,1 PD nên 3 người không đủ cho cả backend cam kết lẫn nối UI. Phương án ở rủi ro #9. Cần chốt ở họp Ngày 1.
- PD là người-ngày làm việc tập trung (khoảng 6 giờ), **đã gồm viết test**. Đây là ước lượng của tôi, chưa qua planning poker; nên rà lại ở họp Ngày 1.

**Ưu tiên:** **Must** (bắt buộc xong) · **Should** (cam kết, cắt được nếu trễ) · **Stretch** (làm khi dư) · **Could** (để sau sprint).

## 2. Phân vai

| Người | Vai trò | Thư mục chính (giảm xung đột merge) | Cam kết (PD) | Stretch (PD) |
|---|---|---|---|---|
| **A** | Platform, Identity, Admin | `Data/`, `Auth/`, `Admin/`, `Notifications/`, `Email/` | 9,3 | 1,8 |
| **B** | Catalog, Inventory, đọc dữ liệu của độc giả, hạ tầng test | `Catalog/`, `Inventory/`, `Fines/`, `Middleware/`, `tests/…/Infrastructure` | 8,5 | 2,1 |
| **C** | Circulation (đặt giữ, mượn, trả, gia hạn), job nền | `Reservations/`, `Loans/`, `Domain/`, `Jobs/` | 9,1 | 1,8 |

Cách phối hợp:
- Mỗi người làm trên nhánh riêng `feat/BE-xxx-ten-ngan`, merge vào `master` qua PR có người khác review. Review chéo: A↔B, C review cả hai.
- Không tự đổi DTO, route, mã lỗi hay enum. Cần đổi thì sửa `LIBERO.Contracts` và `CONTRACT_CHANGELOG.md`, tăng version, báo cả nhóm.
- Ghi mã FR/BR/UC vào tên test và commit message.
- Họp đứng 10 phút mỗi sáng: xong gì, bị chặn gì, cần gì từ ai.

## 3. Backlog theo ngày

Ngày 1 là Thứ Sáu 04/12/2026, Ngày 10 là Chủ Nhật 13/12/2026 (tính liên tiếp, kể cả cuối tuần). Mỗi ngày gồm: việc của từng người, cột **Cần xong trước** (phụ thuộc) và **Đầu ra cuối ngày**. Chi tiết yêu cầu của từng story (lỗi cần xử lý, BR liên quan) ở Phụ lục A. Mã story dạng `BE-xxx`; "(phần)" nghĩa là story kéo dài nhiều ngày.

### 3.0 Nguyên tắc: làm theo lát cắt, nối UI ngay khi endpoint xong

- **Một lát cắt = endpoint backend (có test) + `ApiXxxService` ở WPF + bật cờ + chạy tay trên màn hình thật.** Người làm endpoint nào thì làm luôn phần nối UI của endpoint đó (các story `FE-xxx`, Phụ lục A, EP-F). Không có giai đoạn "tích hợp một lần" ở cuối.
- **Nối bằng cách thêm `ApiXxxService` implement đúng interface UI đang dùng** (ví dụ `IReservationService`), đổi DTO của Contracts sang `LIBERO.Models` trong adapter. ViewModel và View không phải sửa. Id ở UI là `string`, Contracts dùng `int`: adapter chuyển đổi.
- **Cờ cấu hình theo nhóm** (`Api:BaseUrl`, `Api:UseAuth`, `Api:UseCatalog`, `Api:UseReservations`, …): nhóm nào đạt thì bật, nhóm còn lại tiếp tục dùng mock. Nhờ vậy lát cắt chưa xong không làm hỏng UI đang chạy.
- **Nền dùng chung `FE-001` làm một lần ở Ngày 2:** tham chiếu Contracts, `ApiClient` (`HttpClient`, gắn Bearer, đọc `ApiError`), xử lý lỗi dùng chung theo `CLAUDE.md` §5, nơi chọn mock/API trong `App.xaml.cs`.
- **Mốc M1–M5 đạt khi** endpoint đạt tiêu chí **và** luồng tương ứng chạy trên WPF với API thật (cờ bật), không chỉ khi endpoint pass test.
- **Giới hạn kiểm chứng:** bộ `LogicHarness` kiểm được adapter và ánh xạ lỗi, không kiểm được XAML. Phần màn hình phải chạy tay và báo rõ "đã chạy tay luồng X" hoặc "chưa chạy WPF".

### Ngày 1 — Thứ Sáu 04/12: Dựng khung

| Người | Việc | Cần xong trước | Đầu ra cuối ngày |
|---|---|---|---|
| A | **BE-001** skeleton `LIBERO.Api`, thêm vào sln, tham chiếu Contracts, thử gói trên `net10.0` (lùi `net8.0` nếu thiếu gói), CI chạy 3 lệnh build. **BE-002** (phần 1) bắt đầu entity | Docker Desktop đã chạy PostgreSQL | Skeleton build được, **đẩy lên `master` trước trưa** để B và C dùng |
| B | **BE-004** middleware lỗi → `ApiError`, `FieldErrors`, quy ước JSON. **BE-003** (phần 1) JWT | BE-001 (skeleton, trước trưa) | Middleware lỗi có test |
| C | **BE-310** domain thuần: ngày trễ theo ngày lịch Asia/Ho_Chi_Minh, phạt trễ, đền bù, điều kiện gia hạn. **BE-301** (phần logic) đặt giữ trên repository giả | – (không cần DB) | Unit test domain đã pass |

Chặn người khác: **BE-001** chặn cả ba. Ngày 1 chưa có mốc.

### Ngày 2 — Thứ Bảy 05/12: Cơ sở dữ liệu và xác thực

| Người | Việc | Cần xong trước | Đầu ra cuối ngày |
|---|---|---|---|
| A | **BE-002** (phần 2) hoàn thành entity cho 15 bảng, cấu hình EF, migration, helper `SELECT … FOR UPDATE` khóa theo `BookCopyId` tăng dần; kiểm schema EF khớp `0001_init_schema.sql` | BE-001 | `DbContext` + migration chạy được trên PostgreSQL, **đẩy lên `master`** |
| B | **BE-003** hoàn thành: JWT HS256, policy theo vai trò, hook kiểm `UserStatus` mỗi request. **BE-005** (phần 1) test harness. **FE-001** nền tích hợp WPF (Contracts, `ApiClient`, xử lý lỗi, cờ mock/API; đề xuất B làm vì nắm hình dạng `ApiError`) | BE-001; BE-002 cho phần harness | JWT/RBAC có test 401/403; WPF dựng được `ApiClient` có test ánh xạ lỗi |
| C | **BE-310** hoàn thành. **BE-301** (phần logic) tiếp tục; **BE-302** (phần logic) kiểm tra điều kiện mượn trên repository giả | – | Logic đặt giữ và mượn có unit test |

Chặn người khác: **BE-002** (DbContext) chặn mọi story có truy cập DB từ Ngày 3.

### Ngày 3 — Chủ Nhật 06/12: Cổng G1

| Người | Việc | Cần xong trước | Đầu ra cuối ngày |
|---|---|---|---|
| A | **BE-008** dịch vụ tạo thông báo và `IEmailSender` bản log/no-op. **BE-006** dịch vụ Audit Log | BE-002 | Hai dịch vụ dùng được cho story khác |
| B | **BE-005** hoàn thành: `WebApplicationFactory` + Testcontainers, builder dữ liệu, helper token theo vai trò, helper chạy 2 request đồng thời. **BE-201** (phần 1) categories + search | BE-002, BE-003 | `dotnet test` chạy được không cần WPF |
| C | **BE-301** (phần DB) `POST /reservations` có khóa bản sao, hạn = `ReserveHours`, mã RS-xxxx. **BE-303** (phần logic) trả sách và phạt | BE-002, BE-005 | Đặt giữ chạy trên PostgreSQL |

**Mốc G1 (giữa ngày):** DbContext, migration, JWT/RBAC, middleware lỗi, test harness đã nằm trên `master`. Nếu chưa đạt thì dừng việc mới, xử lý G1 trước.

### Ngày 4 — Thứ Hai 07/12

| Người | Việc | Cần xong trước | Đầu ra cuối ngày |
|---|---|---|---|
| A | **BE-101** `POST /auth/login`: BCrypt, khóa sau 5 lần sai, reset bộ đếm, thông báo Admin, lỗi `INVALID_CREDENTIALS`/`ACCOUNT_LOCKED`. **FE-101** (phần 1) `ApiAuthService.SignInAsync`, giữ token trong phiên | BE-003, BE-008, FE-001 | Đăng nhập chạy, có test khóa tài khoản; **WPF đăng nhập được bằng API thật** |
| B | **BE-201** hoàn thành: tìm không phân biệt dấu/hoa thường, ISBN có/không gạch, lọc trạng thái BR-08, phân trang; đo < 2 giây. **FE-201** (phần 1) `ApiBookService` search và categories | BE-005, FE-001 | `GET /books/search`, `GET /categories` đạt tiêu chí endpoint; **màn Tra cứu sách chạy trên API thật** |
| C | **BE-301** (phần DB) `GET /reservations/mine`, `DELETE /reservations/{id}/cancel`, `GET /reservations`, `PUT …/confirm`, `PUT …/reject`. **BE-303** (phần logic) hoàn thành. **FE-301** `ApiReservationService` (độc giả và thủ thư) | BE-301 (create), FE-001 | 6 endpoint đặt giữ chạy; **WPF đặt giữ, hủy, xác nhận, từ chối trên API thật** |

### Ngày 5 — Thứ Ba 08/12: Mốc M1 và M2

| Người | Việc | Cần xong trước | Đầu ra cuối ngày |
|---|---|---|---|
| A | **BE-103** `GET/PUT /me`, `PUT /me/password`. **BE-007** bootstrap Admin từ biến môi trường và script `database/dev-seed` | BE-101 | Có dữ liệu seed và tài khoản demo để WPF đăng nhập. **FE-101** hoàn thành (`/me`, đổi mật khẩu) |
| B | **BE-202** `GET /books/{id}`. **BE-203** (phần 1) bắt đầu `POST /books`. **FE-201** hoàn thành (chi tiết sách) | BE-201 | Chi tiết sách đạt tiêu chí endpoint và hiển thị trên WPF |
| C | **BE-311** (phần 1) test đồng thời đặt giữ bản cuối: một thành công, một 409, tồn kho không âm. **BE-302** (phần DB) `GET /readers/{code}/eligibility` | BE-301 | AC-05 có test pass |

**Mốc M1 (cuối ngày):** login, `/me`, search, detail, categories + dev-seed đạt tiêu chí **và** WPF đã bật cờ Auth + Catalog, đăng nhập và tra cứu bằng API thật.
**Mốc M2 (cuối ngày):** 6 endpoint đặt giữ + test đồng thời **và** WPF đã bật cờ Reservations, đặt giữ/hủy/xác nhận/từ chối bằng API thật.
**Kiểm tra giữa sprint:** nếu M1 hoặc M2 chưa xong, cắt Should ngay (xem §4).

### Ngày 6 — Thứ Tư 09/12

| Người | Việc | Cần xong trước | Đầu ra cuối ngày |
|---|---|---|---|
| A | **BE-102** `POST /auth/register` (UserCode do server sinh, chặn trùng). **BE-105** (phần 1) danh sách người dùng, tạo tài khoản | BE-103, BE-006 | Đăng ký chạy; admin list/create chạy |
| B | **BE-203** (phần 2) `POST/PUT /books`: sinh mã vạch liên tiếp, tìm-hoặc-tạo tác giả và thể loại, chặn ISBN/barcode trùng, nhập thêm bản sao | BE-006, BE-202 | Thêm/sửa sách chạy |
| C | **BE-302** (phần DB) `POST /loans`: một transaction cho cả phiếu, khóa bản sao tăng dần, hoàn tất đơn giữ của đúng độc giả. **FE-302** (phần 1) `ApiLoanService`: eligibility và tạo phiếu mượn | BE-301, BE-203 (có bản sao) hoặc dữ liệu seed, FE-001 | Mượn nhiều sách trong một transaction; **màn Mượn sách chạy trên API thật** |

### Ngày 7 — Thứ Năm 10/12

| Người | Việc | Cần xong trước | Đầu ra cuối ngày |
|---|---|---|---|
| A | **BE-105** (phần 2) sửa người dùng và đổi vai trò (Audit), khóa/mở khóa kèm lý do, chặn tự khóa. **FE-105** `ApiUserService` (danh sách, tạo, sửa, khóa/mở khóa) | BE-105 (phần 1), FE-001 | 4 endpoint admin users đạt tiêu chí; **màn Quản lý người dùng chạy trên API thật** |
| B | **BE-203** hoàn thành + **BE-204** `GET /books/lookup` (theo ISBN hoặc barcode, `ForCheckout` chọn bản sao). **FE-203** `ApiBookService` phphvn quản lý (thêm/sửa, lookup, thống kê; hoàn thành Ngày 8 cùng BE-205) | BE-203, FE-201 | Lookup dùng được cho quầy mượn; **màn Thêm/sửa sách chạy trên API thật** |
| C | **BE-303** (phần DB) `GET /loans/by-barcode/{barcode}` và bắt đầu `POST /loans/{id}/return` | BE-302 | Xem phiếu theo barcode, phạt tạm tính đúng |

### Ngày 8 — Thứ Sáu 11/12: Mốc M3 và M4

| Người | Việc | Cần xong trước | Đầu ra cuối ngày |
|---|---|---|---|
| A | **BE-106** `GET /admin/config` (không trả App Password). **BE-009** (phần 1) dịch vụ email MailKit | BE-008 | Config đọc được; email gửi qua Mailpit |
| B | **BE-205** `GET /books/inventory/stats`. **BE-304** `GET /loans/mine` (có `CanRenew`), `GET /fines/mine` | BE-203; dữ liệu phiếu từ BE-302 | Độc giả xem được sách đang mượn và phạt |
| C | **BE-303** hoàn thành (trả sách: Good → `Available` và +1; Damaged/Lost → `Withdrawn`; tạo Fine; thu tiền mặt tại quầy). **BE-305** `POST /loans/{id}/renew`. **BE-311** (phần 2) test đồng thời mượn/trả. **FE-302** hoàn thành (trả sách, gia hạn, phiếu và phạt của độc giả) | BE-302 | Luồng mượn–trả–gia hạn chạy **trên WPF với API thật** |

**Mốc M3 (cuối ngày):** eligibility, `POST /loans`, return, renew, loans/fines của độc giả **và** WPF bật cờ Loans, Loan Desk chạy bằng API thật.
**Mốc M4 (cuối ngày):** `POST/PUT /books`, lookup, stats, admin users, config GET **và** WPF bật cờ Books và Users (`FE-203`, `FE-105`).

### Ngày 9 — Thứ Bảy 12/12: Mốc M5

| Người | Việc | Cần xong trước | Đầu ra cuối ngày |
|---|---|---|---|
| A | **BE-009** hoàn thành (SMTP đọc từ `system_configs`, App Password mã hóa, lỗi SMTP không làm hỏng giao dịch). **BE-107** `PUT /admin/config` và `POST /admin/config/smtp-test` | BE-106, BE-008 | Cấu hình ghi có Audit; gửi thử email |
| B | **BE-306** `GET /fines` và `PUT /fines/{id}/collect`. Stretch: **BE-207** wishlist | BE-303 | Thu phạt chạy; **FE-501** nối thu phạt và cấu hình trên WPF |
| C | **BE-309** job nền: hết hạn đặt giữ mỗi 15 phút, đánh dấu Overdue, nhắc trả, nhắc đơn giữ sắp hết hạn | BE-301, BE-009 | Job có test, mỗi lần chạy trong transaction có khóa |

**Mốc M5 (cuối ngày):** job nền, email, config ghi, thu phạt chạy được, thu phạt và cấu hình đã nối WPF.

### Ngày 10 — Chủ Nhật 13/12: Tích hợp và bàn giao

| Người | Việc |
|---|---|
| A | **BE-108** `GET /admin/audit-logs`. Chạy lại toàn bộ luồng M1–M5 trên WPF thật, sửa lỗi (không phải lần tích hợp đầu). Stretch nếu dư: BE-104 (OTP), BE-110, BE-111 |
| B | Chạy lại luồng, sửa lỗi, rà test 401/403 từng endpoint. Stretch nếu dư: BE-208, BE-206, BE-210 |
| C | Chạy lại luồng, sửa lỗi, chạy lại toàn bộ test đồng thời. Stretch nếu dư: BE-307 |
| Cả nhóm | Chạy WPF thật trên DB seed cho các luồng M1–M4. Cập nhật "Đã triển khai" trong `CONTRACT_MAPPING.md` cho các endpoint đã có test pass. Viết báo cáo phần chưa làm. |

## 4. Backlog chưa xếp ngày (Stretch và Could) và cách cắt

**Stretch** (làm khi một người xong việc của mình sớm), thứ tự ưu tiên:
1. BE-104 OTP quên mật khẩu (SRS ưu tiên High; cần BE-009)
2. BE-307 dashboard và báo cáo tóm tắt
3. BE-208 reviews, BE-207 wishlist
4. BE-111 thông báo, BE-210 ảnh bìa, BE-110 giờ mở cửa, BE-206 lịch sử đầu sách

**Could** (sau sprint): BE-209 import/export sách, BE-308 xuất báo cáo PDF/Excel, BE-401 Docker API/HTTPS, BE-402 backup 02:00.

**Cắt khi trễ** (sau kiểm tra Ngày 5): bỏ từ dưới lên trong nhóm Should: BE-108 → BE-107 → BE-309 → BE-009. **Không cắt Must**: đặc biệt BE-311 (test đồng thời) là điều kiện chấp nhận AC-05.

## 5. Definition of Done

Chi tiết và các loại test tối thiểu: `CLAUDE.md` §1.

**Mỗi story chỉ xong khi** có test đi kèm, test đã chạy và pass, build sạch, và báo cáo trung thực phần chưa kiểm chứng.

**Mỗi endpoint đạt khi:**
1. Route, method, quyền, request, response đúng `CONTRACT_MAPPING.md`, kiểm bằng test dùng chính DTO của Contracts.
2. Mọi trạng thái lỗi liệt kê trả `ApiError` đúng HTTP và `Code`; 400 có `FieldErrors`.
3. Có test 401 (không token) và 403 (sai vai trò); nếu dữ liệu theo chủ sở hữu thì có test truy cập chéo.
4. Mỗi quy tắc nghiệp vụ nêu ở §2 của mapping có ít nhất một test.
5. Không trả trường bí mật; build sạch, không thêm cảnh báo nullable.
6. Cập nhật "Trạng thái BE" trong `CONTRACT_MAPPING.md` thành "Đã triển khai" trong cùng PR, chỉ khi test đã pass.

**Mỗi lát cắt (module) chỉ xong khi** ngoài các điều trên còn đủ:
1. Có `ApiXxxService` implement đúng interface UI đang dùng; ViewModel và View không phải sửa vì lý do tích hợp.
2. Có test ở `LogicHarness` cho adapter: DTO → model UI, id `int` ↔ `string`, `ApiError` (401/403/400/409/500/mất mạng) → kết quả cho UI.
3. Cờ nhóm trong cấu hình bật được và tắt được; tắt thì UI quay về mock mà không lỗi.
4. Đã chạy tay luồng chính trên WPF với API và dev-seed; báo cáo ghi "đã chạy tay luồng X". Chưa chạy thì ghi "chưa chạy WPF", không báo "đã tích hợp".
5. `LIBERO` (WPF) build xanh.

**Mỗi thao tác tranh chấp** (đặt giữ, mượn, trả, hủy, từ chối, hết hạn, thu phạt, gia hạn): một transaction, khóa `BookCopy` tăng dần rồi mới khóa `Book`, có test đồng thời.

**Mỗi PR:** `LIBERO.Contracts`, `LIBERO.Api`, `LIBERO` (WPF) build xanh; `dotnet test` pass; có người khác review; không có secret trong repo.

## 6. Rủi ro và điểm cần chốt trước Ngày 1

| # | Vấn đề | Tác động | Mặc định tôi đề xuất |
|---|---|---|---|
| 1 | **SRS và Contracts mâu thuẫn:** SRS ghi tiền tố `/api/v1`, envelope `{data, meta}`, đường dẫn khác, refresh token 7 ngày, `Idempotency-Key`. Contracts v2.1.0 dùng `/api/...`, trả DTO trực tiếp, không refresh token (D-A3), không idempotency. | FE và BE làm lệch nhau | **Theo Contracts v2.1.0** (handoff ghi đây là hợp đồng duy nhất có hiệu lực). Ghi các điểm lệch vào `CONTRACT_CHANGELOG.md` |
| 2 | Test đồng thời cần PostgreSQL thật | Máy thiếu Docker thì không chạy BE-005/BE-311 | Cả 3 người cài và bật Docker Desktop trước Ngày 1 |
| 3 | Gói NuGet chưa chắc chạy trên `net10.0` | Mất thời gian Ngày 1 | BE-001 thử trước; nếu lỗi dùng `net8.0` + gói 8.x, không đổi Contracts |
| 4 | SMTP thật cần App Password | Không thể kiểm email thật | Dev dùng Mailpit (`docker compose --profile mail up -d`); kiểm SMTP thật một lần ở Ngày 9; không commit credential |
| 5 | Schema SQL và migration EF có thể lệch | Hỏng dữ liệu khi triển khai | BE-002 kiểm tự động; coi script SQL là chuẩn |
| 6 | WPF chưa có `HttpClient` và lớp `Services/Api`; interface UI dùng model riêng, không dùng DTO Contracts | Không nối UI được nếu thiếu nền | **Đã đưa vào backlog:** `FE-001` ở Ngày 2, `FE-xxx` theo từng lát cắt (EP-F). Cần chốt người làm `FE-001` trước Ngày 2 |
| 7 | Thư mục `LIBERO/` ở gốc repo (chưa theo dõi bởi git) có vẻ là bản sao của repo | Dễ sửa nhầm bản | Xác nhận và xóa/di chuyển trước Ngày 1 |
| 8 | Ước lượng chưa qua planning poker | Lệch tiến độ | Rà lại ở họp Ngày 1; kiểm tra tiến độ ở cuối Ngày 5 |
| 9 | **Công sức nối UI chưa nằm trong ước lượng 26,9 PD** (xem §1) | Thiếu khoảng 4 PD nếu không thêm người | Chọn một: (a) thêm một người FE, (b) cắt Should theo §4 và dùng Ngày 10 làm đệm, (c) chỉ nối UI cho M1–M3 trong sprint này |

---

## Phụ lục A. Chi tiết story

Cột **Ngày** cho biết story làm ở ngày nào. "Contract #" là số thứ tự endpoint trong `CONTRACT_MAPPING.md` §1.

### EP-0. Nền tảng

| ID | Story | Contract # / FR / BR | PD | Chủ | Ưu tiên | Ngày | Phụ thuộc |
|---|---|---|---|---|---|---|---|
| BE-001 | Tạo project `LIBERO.Api`, thêm vào `LIBERO.sln`, tham chiếu `LIBERO.Contracts`. Thử restore/build EF Core + Npgsql + JwtBearer + BCrypt trên `net10.0`, nếu thiếu gói thì lùi `net8.0` (D-A2). user-secrets, CI chạy 3 lệnh build riêng. | NFR-13 | 0,5 | A | Must | 1 | – |
| BE-002 | `DbContext`, entity và cấu hình EF khớp `database/scripts/0001_init_schema.sql` (15 bảng). Migration đầu, kiểm schema EF khớp script SQL. Helper `SELECT … FOR UPDATE`, khóa theo `BookCopyId` tăng dần. Thời gian `timestamptz` UTC. | DR, BR-38, BR-39 | 1,5 | A | Must | 1–2 | BE-001 |
| BE-003 | JWT HS256 (claim `sub`, `role`, `jti`; thời hạn từ cấu hình, mặc định 480 phút theo D-A3). Policy phân quyền theo vai trò (BR-32). Hook `OnTokenValidated` kiểm `UserStatus == Active` (D-27). Accessor lấy người dùng hiện tại. | AC-01, AC-02, NFR-06, BR-32, BR-41, BR-42 | 1,0 | B | Must | 1–2 | BE-001 |
| BE-004 | Middleware lỗi → `ApiError`. `InvalidModelStateResponseFactory` → `FieldErrors`. JSON camelCase, enum dạng chuỗi PascalCase. Dạng 401/403/404/409. | BR-41…45 | 0,5 | B | Must | 1 | BE-001 |
| BE-005 | Test harness: `WebApplicationFactory` + Testcontainers PostgreSQL, builder dữ liệu, helper token theo vai trò, helper chạy 2 request đồng thời. `dotnet test` chạy không cần WPF. | PARALLEL §3.3 | 1,0 | B | Must | 2–3 | BE-002, BE-003 |
| BE-006 | Dịch vụ Audit Log, ghi từ Phase 1 (hành động, đối tượng, người thực hiện). | BR-36 | 0,5 | A | Must | 3 | BE-002 |
| BE-007 | Bootstrap Admin từ biến môi trường `LIBERO_BOOTSTRAP_ADMIN_EMAIL/PASSWORD` (D-A5). Script `database/dev-seed`: sách, 30 thể loại, người dùng demo mỗi vai trò, chỉ cho Development. | D-A5 | 0,5 | A | Must | 5 | BE-002 |
| BE-008 | Dịch vụ tạo thông báo (ghi bảng `notifications`, gắn `NotificationTargets`). `IEmailSender` có bản log/no-op để story khác gọi trước khi có email thật. | BR-25 | 0,5 | A | Must | 3 | BE-002 |
| BE-009 | Dịch vụ email: MailKit STARTTLS, đọc SMTP từ `system_configs`, App Password mã hóa khi lưu, lỗi SMTP chỉ ghi nhận và gửi lại lượt sau, không làm hỏng transaction nghiệp vụ. Dev dùng Mailpit. | FR-NTF-03, BR-11, NFR-05 | 1,0 | A | Should | 8–9 | BE-008 |

### EP-1. Identity và Admin (A)

| ID | Story | Contract # / FR / BR | PD | Chủ | Ưu tiên | Ngày | Phụ thuộc |
|---|---|---|---|---|---|---|---|
| BE-101 | `POST /auth/login` bằng email hoặc UserCode. BCrypt (work factor 12). Sai 5 lần liên tiếp thì khóa và thông báo Admin, đăng nhập thành công reset bộ đếm. Lỗi `INVALID_CREDENTIALS` (401), `ACCOUNT_LOCKED` (403). | #1; FR-AUTH-01/02/03; BR-28, BR-29 | 1,0 | A | Must | 4 | BE-003, BE-008 |
| BE-102 | `POST /auth/register`: vai trò Reader, UserCode do server sinh, chặn trùng Email và IdentityNumber. | #2; FR-AUTH-06; BR-26, BR-27 | 0,5 | A | Must | 6 | BE-002 |
| BE-103 | `GET/PUT /me`, `PUT /me/password` (kiểm mật khẩu hiện tại, `WRONG_CURRENT_PASSWORD`). | #6, #7, #8; FR-ACC-01/02 | 0,5 | A | Must | 5 | BE-101 |
| BE-105 | Admin users: danh sách phân trang phía server (lọc Role, Status, tìm theo mã/tên/email), tạo (UserCode theo tiền tố), sửa và đổi vai trò (Audit), khóa/mở khóa kèm lý do, chặn tự khóa. | #9–#12; FR-USER-01…04; BR-30, BR-33, BR-34 | 1,5 | A | Must | 6–7 | BE-006 |
| BE-106 | `GET /admin/config` (không trả App Password, chỉ `IsAppPasswordSet`). Mặc định MaxBooks, LoanDays, FineRate, ReserveHours. | #42; FR-CFG-01 | 0,3 | A | Must | 8 | BE-002 |
| BE-107 | `PUT /admin/config` (hiệu lực cho giao dịch sau, không hồi tố; Audit `CONFIG_CHANGE`) và `POST /admin/config/smtp-test`. | #43, #44; FR-CFG-01/02; BR-35 | 0,7 | A | Should | 9 | BE-009 |
| BE-108 | `GET /admin/audit-logs` chỉ đọc, mới nhất trước, lọc theo thời gian/người dùng/hành động. | #45; FR-CFG-03; BR-36 | 0,3 | A | Should | 10 | BE-006 |
| BE-104 | Quên mật khẩu: `forgot-password`, `verify-otp`, `reset-password`. OTP 6 số, hiệu lực 5 phút, dùng một lần, sai lần thứ 5 thì vô hiệu. Audit `PASSWORD_RESET`. | #3, #4, #5; FR-AUTH-07; BR-31; AC-09 | 1,0 | A | Stretch | – | BE-009 |
| BE-110 | `GET /public/opening-hours` (Đang mở/Đóng cửa, T2–T7 07:30–20:00). | #49; FR-AUTH-08; BR-37 | 0,3 | A | Stretch | – | BE-002 |
| BE-111 | Notifications: `GET /notifications` (lọc chưa đọc, `UnreadCount`), `PUT …/{id}/read`, `PUT …/read-all`. | #46–#48; FR-NTF-01/02 | 0,5 | A | Stretch | – | BE-008 |

### EP-2. Catalog và Inventory (B)

| ID | Story | Contract # / FR / BR | PD | Chủ | Ưu tiên | Ngày | Phụ thuộc |
|---|---|---|---|---|---|---|---|
| BE-201 | `GET /categories`; `GET /books/search`: không phân biệt hoa/thường và dấu tiếng Việt (cột `search_text` chuẩn hóa + GIN index), ISBN có/không gạch, lọc thể loại và trạng thái BR-08 (N > 3, 1–3, 0), phân trang. Ẩn sách `IsActive=false` với Reader. Mục tiêu < 2 giây (NFR-02). | #13, #20; FR-CAT-01/02/03/05; BR-08; NFR-02 | 1,5 | B | Must | 3–4 | BE-005 |
| BE-202 | `GET /books/{id}`: chi tiết đầy đủ; `IsWishlisted` và `CanReview` để null cho tới khi có BE-207/208. | #14; FR-CAT-04 | 0,5 | B | Must | 5 | BE-201 |
| BE-203 | `POST /books` và `PUT /books/{id}`: sinh `CopyCount` mã vạch liên tiếp từ `StartBarcode`, tìm-hoặc-tạo tác giả và thể loại, chặn ISBN/barcode trùng, nhập thêm bản sao, `IsActive=false` thay cho xóa cứng, Audit "Nhập kho". | #16, #17; FR-BOOK-02/03/08; BR-19, BR-20, BR-21 | 2,0 | B | Must | 5–7 | BE-006, BE-202 |
| BE-204 | `GET /books/lookup?isbn=`: tra theo ISBN hoặc Barcode. Với `ForCheckout` + `UserCode` chọn bản sao cho mượn, ưu tiên bản đã giữ cho đúng độc giả. `BOOK_UNAVAILABLE` (409). | #15; FR-DESK-02; BR-13 | 0,7 | B | Must | 7–8 | BE-203 |
| BE-205 | `GET /books/inventory/stats`: Total, Available, Borrowed+Reserved, Damaged, Lost. | #50; FR-BOOK-01 | 0,3 | B | Must | 8 | BE-203 |
| BE-304 | `GET /loans/mine` (`OnlyActive`, `CanRenew` theo BR-03) và `GET /fines/mine`; chỉ trả dữ liệu của người trong token. | #36, #38; FR-LOAN-01/02/03 | 0,5 | B | Must | 8 | BE-310 (có thể dùng dữ liệu seed) |
| BE-306 | `GET /fines` (lọc UserCode, Status) và `PUT /fines/{id}/collect` (Unpaid → Paid, ghi `PaidAt` và `CollectedBy`, Audit "Thu phạt", `FINE_ALREADY_PAID`). | #54, #55; FR-DESK-07; BR-16 | 0,5 | B | Must | 9 | BE-303 |
| BE-206 | `GET /books/{id}/loans` lịch sử mượn của một đầu sách. | #51 | 0,3 | B | Stretch | – | BE-310 |
| BE-207 | Wishlist: `POST/DELETE /wishlist/{bookId}` (thêm trùng bỏ qua, xóa không có = 204) và `GET /wishlist`. Điền `IsWishlisted`. | #27–#29; FR-WISH-01/02; BR-40 | 0,5 | B | Stretch | 9 (nếu dư) | BE-202 |
| BE-208 | Reviews: `GET/POST /books/{id}/reviews`. Rating 1–5, nhận xét bắt buộc ≤ 1.000 ký tự, chỉ khi đã mượn và trả (BR-10), cập nhật `RatingAverage`. Điền `CanReview`. | #30, #31; FR-REV-01/02; BR-10, BR-24 | 0,8 | B | Stretch | – | BE-303 |
| BE-210 | `POST /books/{id}/cover`: JPG/PNG/WEBP ≤ 5 MB, lưu file, trả `BookDetailDto`. | #52; FR-BOOK-04; BR-22 | 0,5 | B | Stretch | – | BE-203 |
| BE-209 | Import/Export: `POST /books/import` (preview/commit, ≤ 10 MB, kiểm từng dòng), `GET /books/import/template`, `GET /books/export` (Excel/CSV, chọn cột). Cần thư viện Excel (đề xuất ClosedXML). | #18, #19, #53; FR-BOOK-06/07; BR-23 | 2,0 | B | Could | – | BE-203 |

### EP-3. Circulation (C)

Logic nghiệp vụ đã có bản mock ở client (`src/LIBERO/Models/LoanPolicy.cs`, `Services/Data/MockLoanService.cs`) để tham khảo. Khác biệt cần chú ý: số ngày trễ phải tính theo **ngày lịch giờ Asia/Ho_Chi_Minh** (D-05), trong khi server lưu UTC.

| ID | Story | Contract # / FR / BR | PD | Chủ | Ưu tiên | Ngày | Phụ thuộc |
|---|---|---|---|---|---|---|---|
| BE-310 | Tầng domain thuần (không DB) kèm unit test: ngày trễ theo ngày lịch, phạt trễ `OverdueDays × FineRate`, đền bù `100% giá + 20.000 ₫`, điều kiện gia hạn BR-03, máy trạng thái bản sao/đơn giữ/phiếu mượn. Làm Ngày 1–2 khi chờ DbContext; BE-301/302/303 chỉ còn phần truy cập DB và API. | FR-DESK-05/06; BR-03, BR-05, BR-06, BR-09, BR-13, BR-18; AC-06, AC-08 | 0,8 | C | Must | 1–2 | – |
| BE-301 | Reservations: `POST /reservations` (transaction + khóa bản sao, hạn = `ReserveHours`, mã RS-xxxx, `DUPLICATE_RESERVATION`, `READER_HAS_UNPAID_FINES`, `BOOK_UNAVAILABLE`, `CONCURRENCY_CONFLICT`, gọi `IEmailSender`), `GET /reservations/mine`, `DELETE /reservations/{id}/cancel` (chỉ chủ đơn, Pending/Confirmed, hoàn tồn). Hàng đợi thủ thư: `GET /reservations`, `PUT …/confirm`, `PUT …/reject` (hoàn tồn +1, thông báo). | #21–#26; FR-RES-01…05; BR-04, BR-09, BR-14, BR-15, BR-39; AC-04, AC-05, AC-10 | 2,2 | C | Must | 1–4 | BE-002, BE-005, BE-310 |
| BE-302 | `GET /readers/{code}/eligibility` (kiểm theo thứ tự: khóa → nợ phạt → quá hạn → hạn mức) và `POST /loans` (một transaction cho cả phiếu, khóa bản sao tăng dần, bản `Reserved` của đúng độc giả thì hoàn tất đơn, hạn = nay + `LoanDays`, Audit). Lỗi `LOAN_LIMIT_EXCEEDED`, `COPY_NOT_AVAILABLE`, `READER_HAS_UNPAID_FINES`, `ACCOUNT_LOCKED`. | #32, #33; FR-DESK-01/02/03; BR-02, BR-07, BR-12, BR-13, BR-38; AC-03 | 1,8 | C | Must | 2, 5–6 | BE-301 |
| BE-303 | `GET /loans/by-barcode/{barcode}` (phiếu đang mở, phạt tạm tính, đền bù) và `POST /loans/{id}/return`: Good → bản sao `Available` và +1 tồn; Damaged/Lost → `Withdrawn` và không cộng lại; tạo Fine quá hạn và/hoặc đền bù; `CashCollected=true` thì Fine `Paid`. `LOAN_ALREADY_RETURNED`. | #34, #35; FR-DESK-04…07; BR-05, BR-06, BR-16, BR-17, BR-18; AC-06, AC-08 | 2,1 | C | Must | 3–4, 7–8 | BE-302 |
| BE-305 | `POST /loans/{id}/renew`: +7 ngày, tối đa 1 lần, 4 điều kiện BR-03. Lỗi `RENEWAL_LIMIT_REACHED`, `LOAN_OVERDUE`, `READER_HAS_UNPAID_FINES`, `BOOK_RESERVED_BY_OTHERS`. | #37; FR-REN-01; BR-03 | 0,5 | C | Must | 8 | BE-302 |
| BE-311 | Bộ test đồng thời trên PostgreSQL thật: hai request đặt giữ bản cuối; hai phiếu mượn cùng tập sách theo thứ tự khác nhau (không deadlock); hủy và xác nhận song song cùng một đơn. Tồn kho không âm sau mọi kịch bản. | AC-04, AC-05; BR-38, BR-39; NFR-08 | 0,7 | C | Must | 5, 8 | BE-301, BE-302 |
| BE-309 | Job nền (`BackgroundService`): hết hạn đặt giữ mỗi 15 phút (hoàn tồn, thông báo), đánh dấu phiếu Overdue, nhắc trả trước 2 ngày, nhắc đơn giữ sắp hết hạn 12 giờ. Mỗi lần chạy trong transaction có khóa. | FR-RES-06, FR-NTF-03, FR-JOB-01; BR-04, BR-09, BR-17; UC-20 | 1,0 | C | Should | 9 | BE-301, BE-009 |
| BE-307 | `GET /dashboard` (một phần theo vai trò trong token) và `GET /reports/summary` (Last3Months/Last6Months/ThisYear, KPI so với kỳ trước, xu hướng, top sách, danh sách quá hạn, doanh thu phạt, kỳ rỗng trả KPI 0). | #39, #40; FR-RPT-01…04, FR-LOAN-04; UC-14 | 1,8 | C | Stretch | – | BE-303 |
| BE-308 | `GET /reports/export` (PDF/Excel theo cờ `Include*`, Audit "Export"). Cần thư viện PDF (đề xuất QuestPDF). | #41; FR-RPT-05 | 1,0 | C | Could | – | BE-307 |

### EP-F. Nối UI WPF theo lát cắt (người làm endpoint làm luôn phần này)

Nguyên tắc ở §3.0. Mỗi story tạo `ApiXxxService` trong `src/LIBERO/Services/Api/`, implement interface hiện có, thêm adapter và test ở `tests/LogicHarness`, thêm cờ cấu hình. Ước lượng PD của tôi, chưa qua planning poker.

| ID | Story | Interface UI / Contract # | PD | Chủ | Ưu tiên | Ngày | Phụ thuộc |
|---|---|---|---|---|---|---|---|
| FE-001 | Nền: `ProjectReference` tới `LIBERO.Contracts`; `ApiClient` (`HttpClient`, handler gắn Bearer, đọc `ApiError`); xử lý lỗi dùng chung theo `CLAUDE.md` §5 (401 về đăng nhập, 403 `ACCOUNT_LOCKED` thì báo rồi đăng xuất, 400 hiện `FieldErrors`, 409 toast theo `Code`); quy ước đổi id `int` ↔ `string`; nơi chọn mock/API trong `App.xaml.cs` và cờ `Api:*`. Test: gắn Bearer, ánh xạ từng loại lỗi, cờ chọn đúng service. | `App.xaml.cs`, mọi service | 0,5 | B (đề xuất) | Must | 2 | BE-001, BE-004 |
| FE-101 | `ApiAuthService` (`SignInAsync`, `RegisterAsync`; giữ token trong `ISessionContext`), tài khoản và đổi mật khẩu. | `IAuthService`; #1, #2, #6–#8 | 0,5 | A | Must | 4–5 | FE-001, BE-101, BE-103 |
| FE-201 | `ApiBookService` phần đọc: search, categories, chi tiết sách. | `IBookService`; #13, #14, #20 | 0,5 | B | Must | 4–5 | FE-001, BE-201, BE-202 |
| FE-301 | `ApiReservationService`: đặt giữ, hủy, danh sách của độc giả, hàng đợi thủ thư, xác nhận, từ chối. | `IReservationService`; #21–#26 | 0,4 | C | Must | 4–5 | FE-001, BE-301 |
| FE-302 | `ApiLoanService`: eligibility, tạo phiếu mượn (Ngày 6); trả sách, gia hạn, phiếu và phạt của độc giả (Ngày 8). | `ILoanService`; #32–#38 | 0,8 | C | Must | 6, 8 | FE-001, BE-302, BE-303, BE-305 |
| FE-203 | `ApiBookService` phần quản lý: thêm/sửa sách, lookup, thống kê tồn. | `IBookService`; #15–#17, #50 | 0,5 | B | Must | 7–8 | FE-201, BE-203, BE-204, BE-205 |
| FE-105 | `ApiUserService`: danh sách, tạo, sửa, đổi vai trò, khóa/mở khóa. | `IUserService`; #9–#12 | 0,4 | A | Must | 7–8 | FE-001, BE-105 |
| FE-501 | Thu phạt, cấu hình hệ thống (đọc/ghi). Nhóm khác của M5 nối theo cùng quy tắc nếu còn thời gian. | `ILoanService`, `ISystemSettingsService`; #42–#43, #54–#55 | 0,4 | B | Should | 9 | FE-001, BE-306, BE-107 |

### EP-4. Phi chức năng và vận hành (Could, không có phụ thuộc)

| ID | Story | FR / NFR | PD | Chủ | Ưu tiên |
|---|---|---|---|---|---|
| BE-401 | Dockerfile API, health check, `restart: always`, chuyển HTTP → HTTPS (308). | NFR-07, NFR-09 | 0,5 | A | Could |
| BE-402 | `BackupJob`: `pg_dump` hằng ngày 02:00, giữ 7 bản. | NFR-10 | 0,5 | A | Could |

## Phụ lục B. Ánh xạ 55 endpoint → story → ngày

| # | Endpoint | Story | Chủ | Ưu tiên | Ngày |
|---|---|---|---|---|---|
| 1 | POST /auth/login | BE-101 | A | Must | 4 |
| 2 | POST /auth/register | BE-102 | A | Must | 6 |
| 3–5 | POST /auth/forgot-password, verify-otp, reset-password | BE-104 | A | Stretch | – |
| 6–8 | GET/PUT /me, PUT /me/password | BE-103 | A | Must | 5 |
| 9–12 | /admin/users (list, create, update, lock) | BE-105 | A | Must | 6–7 |
| 13, 20 | GET /books/search, GET /categories | BE-201 | B | Must | 3–4 |
| 14 | GET /books/{id} | BE-202 | B | Must | 5 |
| 15 | GET /books/lookup | BE-204 | B | Must | 7–8 |
| 16, 17 | POST /books, PUT /books/{id} | BE-203 | B | Must | 5–7 |
| 18, 19, 53 | Import, export, template | BE-209 | B | Could | – |
| 21–26 | Reservations (6 endpoint) | BE-301 | C | Must | 3–4 |
| 27–29 | Wishlist | BE-207 | B | Stretch | – |
| 30, 31 | Reviews | BE-208 | B | Stretch | – |
| 32, 33 | GET /readers/{code}/eligibility, POST /loans | BE-302 | C | Must | 5–6 |
| 34, 35 | GET /loans/by-barcode, POST /loans/{id}/return | BE-303 | C | Must | 7–8 |
| 36, 38 | GET /loans/mine, GET /fines/mine | BE-304 | B | Must | 8 |
| 37 | POST /loans/{id}/renew | BE-305 | C | Must | 8 |
| 39, 40 | GET /dashboard, GET /reports/summary | BE-307 | C | Stretch | – |
| 41 | GET /reports/export | BE-308 | C | Could | – |
| 42 | GET /admin/config | BE-106 | A | Must | 8 |
| 43, 44 | PUT /admin/config, POST smtp-test | BE-107 | A | Should | 9 |
| 45 | GET /admin/audit-logs | BE-108 | A | Should | 10 |
| 46–48 | Notifications (3 endpoint) | BE-111 | A | Stretch | – |
| 49 | GET /public/opening-hours | BE-110 | A | Stretch | – |
| 50 | GET /books/inventory/stats | BE-205 | B | Must | 8 |
| 51 | GET /books/{id}/loans | BE-206 | B | Stretch | – |
| 52 | POST /books/{id}/cover | BE-210 | B | Stretch | – |
| 54, 55 | GET /fines, PUT /fines/{id}/collect | BE-306 | B | Must | 9 |

Đối chiếu số lượng: Must 32 endpoint, Should 3 (#43, #44, #45), Stretch 16, Could 4; tổng 55.
Việc không phải endpoint: BE-001…009, BE-309, BE-310, BE-311, BE-401, BE-402.
