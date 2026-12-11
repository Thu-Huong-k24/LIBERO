# Kế hoạch hoàn thiện phần còn lại (sau Ngày 10)

Cập nhật: 11/12/2026, theo `master` `feece49` (sau PR #35) và nhánh `feat/FE-105-show-user-code` (chưa merge).
Nguồn: `docs/BACKEND_PRODUCT_BACKLOG.md`, `docs/api-contracts/CONTRACT_MAPPING.md`, SRS `docs/libero-srs/`, mã hiện có.

## 1. Hiện trạng

| Nhóm | Xong | Còn |
|---|---|---|
| Must | 33/33 | 0 |
| Should | 5/5 | 0 |
| Stretch | 1/8 (BE-207) | BE-104, BE-307, BE-111, BE-208, BE-210, BE-110, BE-206 |
| Could | 0/4 (BE-401, BE-402 làm một phần) | BE-209, BE-308, phần còn lại của BE-401, BE-402 |
| Endpoint hợp đồng | 38/55 | 17 |
| Chạy tay WPF với API (điều kiện "xong" của M1–M5) | **Chưa ai báo đã chạy** | Toàn bộ |

**Thuận lợi:** `LIBERO.Contracts` v2.1.0 đã có DTO cho mọi phần còn lại (`ForgotPasswordRequest`, `VerifyOtpRequest`, `ResetPasswordRequest`, `NotificationListDto`, `DashboardDto`, `ReportSummaryDto`, `ReviewDto`, `LibraryHoursDto`), và schema đã có bảng `password_reset_otps`, `notifications`, `reviews`. Phần lớn việc còn lại **không cần đổi hợp đồng hay schema**.

## 2. Danh sách việc còn lại

### 2.1. Stretch trong backlog

| Mã | Việc | Ưu tiên SRS | Người | PD backend (backlog) | PD nối UI (ước lượng) | Phía WPF hiện có |
|---|---|---|---|---|---|---|
| **BE-104** | Quên mật khẩu: `forgot-password`, `verify-otp`, `reset-password` (#3–#5) | **High** (FR-AUTH-07, AC-09) | A | 1,0 | 0,3 | Màn Quên mật khẩu đã có; `ApiAuthService` đang trả "chưa kết nối API" |
| **BE-307** | `GET /dashboard`, `GET /reports/summary` (#39, #40) | **High** (FR-RPT-03, FR-RPT-04), FR-RPT-01/02, FR-LOAN-04 | C | 1,8 | 0,8 | Màn Báo cáo và 3 dashboard chạy hoàn toàn bằng `MockReportService` / mock fallback |
| **BE-111** | Thông báo: `GET /notifications`, `PUT …/{id}/read`, `PUT …/read-all` (#46–#48) | Medium (FR-NTF-01/02) | A | 0,5 | 0,5 | Server **đã ghi** thông báo (BE-008); WPF dùng `MockNotificationService`, interface đồng bộ, không có đánh dấu đã đọc |
| **BE-208** | Đánh giá sách: `GET/POST /books/{id}/reviews` (#30, #31) | Medium (FR-REV-01/02) | B | 0,8 | **1,0** | **WPF chưa có giao diện đánh giá** (không có interface, không có màn) |
| **BE-210** | Ảnh bìa `POST /books/{id}/cover` (#52) | Medium (FR-BOOK-04) | B | 0,5 | 0,3 | Form sách đã có phần chọn ảnh bìa |
| **BE-110** | Giờ mở cửa `GET /public/opening-hours` (#49) | Low (FR-AUTH-08) | A | 0,3 | 0,2 | Màn đăng nhập đang đọc giờ từ cấu hình mock |
| **BE-206** | Lịch sử mượn của đầu sách `GET /books/{id}/loans` (#51) | — | B | 0,3 | 0,2 | Chưa rõ màn dùng; kiểm khi làm |

### 2.2. Could trong backlog

| Mã | Việc | Người | PD | Ghi chú |
|---|---|---|---|---|
| BE-308 | Xuất báo cáo PDF/Excel (#41, FR-RPT-05) | C | 1,0 | Cần BE-307 trước; cần thư viện PDF (đề xuất QuestPDF). WPF hiện xuất CSV phía máy khách |
| BE-209 | Import/Export sách (#18, #19, #53) | B | 2,0 | WPF đã có export CSV phía máy khách; import chưa có |
| BE-401 (phần còn lại) | Chuyển HTTP → HTTPS, tệp compose cho API (`restart: always`) | A | 0,3 | Đã có Dockerfile và `/health` |
| BE-402 (phần còn lại) | Lên lịch thật cho `tools/backup/backup-db.sh` (cron 02:00), sao lưu ra máy khác | A | 0,2 | Script đã có |

### 2.3. Ngoài backlog (cần chủ dự án quyết định)

| Việc | Nguồn | Vì sao cần quyết | Đề xuất |
|---|---|---|---|
| **Chế độ Kiosk** (FR-KIO-01…04, AC-11) | SRS | Không có trong backlog, WPF chưa có dòng mã nào. Chỉ làm ở WPF, không cần API | Làm sau sprint, ~1,0 PD FE; hoặc ghi rõ là chưa làm trong báo cáo |
| **Sửa bản sao lẻ** (đổi tình trạng, vị trí) | Hộp thoại Quản lý bản sao | Hợp đồng chưa có route. Khi bật API, hộp thoại vẫn gọi mock nên **không ghi xuống DB** | Ngắn hạn: ẩn/khóa thao tác sửa khi bật `Api:UseBooks`. Dài hạn: thêm `GET/PUT /api/books/{id}/copies` vào Contracts (v2.2.0, ghi `CONTRACT_CHANGELOG.md`) |
| **Số điện thoại khi Admin tạo người dùng** | FE-105 | `CreateUserRequest` không có trường `Phone`, nên số nhập ở form bị bỏ | Thêm `Phone` vào `CreateUserRequest`/`UpdateUserRequest` (đổi Contracts) hoặc ẩn ô nhập |
| **Lọc Audit Log trên server** | Backlog BE-108 vs D-16 | D-16 chốt chỉ phân trang; đang lọc phía máy khách tối đa 5.000 dòng | Giữ như hiện tại; chỉ đổi nếu chủ dự án muốn |
| **Refresh token** (FR-AUTH-09) | SRS vs D-A3 | Hệ thống theo D-A3 (token 480 phút, không refresh) | Giữ D-A3, ghi vào báo cáo |

### 2.4. Việc nhỏ, sửa nhanh (≤ 0,1 PD mỗi việc)

- `ForgotPasswordViewModel.DemoOtpHint` vẫn hiện "mã OTP mẫu" khi bật API. Tự hết khi làm BE-104; nếu không làm BE-104 thì ẩn khi bật `Api:UseAuth`.
- Chú thích cũ ở `src/LIBERO.Api/Notifications/IEmailSender.cs:37` ghi bản mặc định là `LoggingEmailSender`, thực tế là `OutboxEmailSender`.
- Job nền chưa có khóa phân tán: chỉ chạy **một** instance API (đã ghi trong `src/LIBERO.Api/README.md`). Không cần sửa nếu không nhân bản.
- Merge nhánh `feat/FE-105-show-user-code` (hiện mã thẻ và CCCD ở Hồ sơ, Quản lý người dùng; báo mã khi đăng ký).

## 3. Kế hoạch theo ngày

Còn khoảng 2,5 ngày × 3 người ≈ 7 PD. Tổng Stretch còn lại ≈ 5,2 PD backend + 3,3 PD nối UI = 8,5 PD, nên **không đủ cho tất cả**. Thứ tự dưới đây ưu tiên: (1) điều kiện "xong" của sprint, (2) FR ưu tiên High, (3) phần đang hiện dữ liệu mock trên màn hình khi demo.

### Chiều 11/12 (hôm nay)

| Người | Việc | Đầu ra |
|---|---|---|
| Cả nhóm | Review và merge `feat/FE-105-show-user-code` | Mã thẻ hiển thị đúng |
| B | **Chạy tay M1–M5 trên WPF với API và dev-seed** theo kịch bản test tay; ghi lỗi thành issue | Danh sách lỗi; báo "đã chạy tay luồng …" |
| A | Bắt đầu BE-104 (OTP: sinh, băm, hạn 5 phút, 5 lần sai, email qua outbox) | Endpoint #3 chạy |
| C | Bắt đầu BE-307 phần `GET /dashboard` | Dashboard Reader chạy |

### 12/12

| Người | Việc | Đầu ra |
|---|---|---|
| A | Xong **BE-104** (#4, #5, Audit `PASSWORD_RESET`) + nối `ApiAuthService.RequestPasswordResetAsync/VerifyOtpAsync/ResetPasswordAsync`; ẩn gợi ý OTP mẫu | Quên mật khẩu chạy end-to-end, email OTP thấy ở Mailpit; AC-09 có test |
| B | Sửa lỗi từ buổi chạy tay; **BE-210** ảnh bìa + nối form sách; ẩn thao tác sửa trong hộp thoại bản sao khi bật API | Ảnh bìa lưu và hiển thị |
| C | Xong **BE-307** (`/dashboard` cho 3 vai trò, `/reports/summary`) + `ApiReportService`, thay fallback mock ở `ApiLoanService.GetSummaryAsync`, `ApiBookService.GetLowStockBooksAsync`, `GetFeaturedBooksAsync` | Báo cáo và 3 dashboard dùng số liệu thật |

### 13/12 (Ngày 10)

| Người | Việc | Đầu ra |
|---|---|---|
| A | **BE-111** thông báo + `ApiNotificationService` (đổi `INotificationService` sang bất đồng bộ, thêm đánh dấu đã đọc); nếu còn giờ: BE-110 | Chuông thông báo hiện thông báo thật, đếm chưa đọc |
| B | **BE-208** đánh giá (backend trước; giao diện đánh giá mới nếu kịp, nếu không thì để sau sprint) | #30, #31 có test |
| C | Chạy lại toàn bộ test (backend, đồng thời, LogicHarness); hỗ trợ A/B nối UI | Bộ test xanh |
| Cả nhóm (chiều) | **Đóng băng mã**: chạy tay lại M1–M5 + các màn mới; cập nhật `CONTRACT_MAPPING.md`; viết báo cáo phần chưa làm (mục 2.2, 2.3) | Báo cáo bàn giao |

### Sau sprint

BE-308, BE-209, BE-206, BE-110 (nếu chưa làm), Kiosk, endpoint bản sao lẻ (đổi Contracts), phần còn lại của BE-401/402, giao diện đánh giá (nếu 13/12 chưa kịp).

## 4. Điều kiện "xong" cho từng việc (nhắc lại `CLAUDE.md` §1)

Mỗi story chỉ được báo "xong" khi có đủ:
1. Test endpoint: happy path, từng mã lỗi trong `CONTRACT_MAPPING.md`, 401, 403, truy cập chéo nếu dữ liệu theo chủ sở hữu (ví dụ thông báo của người khác ở BE-111).
2. Test BR liên quan: BR-31 (OTP 5 phút, một lần, sai lần thứ 5 vô hiệu) cho BE-104; BR-10, BR-24 cho BE-208; BR-22 (≤ 5 MB, JPG/PNG/WEBP) cho BE-210.
3. Thêm endpoint mới vào `tests/LIBERO.Api.Tests/Security/EndpointAuthorizationMatrix.cs`; nếu quên, test ma trận sẽ fail.
4. Adapter WPF có test trong `tests/LogicHarness`; cờ bật/tắt được.
5. Chạy tay màn hình tương ứng trên WPF và ghi "đã chạy tay luồng …".
6. Cập nhật "Trạng thái BE" trong `CONTRACT_MAPPING.md` (test ma trận sẽ fail nếu lệch).

## 5. Rủi ro

| Rủi ro | Ảnh hưởng | Giảm thiểu |
|---|---|---|
| Đổi `INotificationService` sang bất đồng bộ phải sửa `NotificationDrawerViewModel` | Trái nguyên tắc "ViewModel không sửa vì tích hợp" | Ghi rõ lý do trong PR: interface mock cũ thiếu thao tác đọc/đánh dấu, không phải sửa vì adapter |
| BE-208 cần giao diện mới hoàn toàn | Dễ trễ | Làm backend trước; giao diện để sau sprint nếu cần |
| Chạy tay WPF phát hiện nhiều lỗi | Lấn thời gian Stretch | Ưu tiên sửa lỗi M1–M5 trước Stretch |
| Mailpit đang dùng chung container của project khác trên máy dev | Thư lẫn nhau khi test OTP | Chấp nhận khi dev; lọc theo người nhận ở http://localhost:8025 |
