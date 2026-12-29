# Lab 1 – Test Cases (LIBERO)

Nguồn: `a269ff0b-Lab1.xlsx` — 12 sheet, được chuyển từ Excel sang Markdown.

Ghi chú: hình ảnh nhúng trong workbook không được đưa vào file này.

## Mục lục
- [Cover](#cover)
- [Test case List](#test-case-list)
- [Module1](#module1)
- [Module2](#module2)
- [Module3](#module3)
- [Module4](#module4)
- [Module5](#module5)
- [Module6](#module6)
- [Module7](#module7)
- [Module8](#module8)
- [Module9](#module9)
- [Test Report](#test-report)

## Cover

|  |  | TEST CASE |  |  |  |  |
|---|---|---|---|---|---|---|
| | | | | | | |
|  | Project Name | LIBERO – Hệ thống quản lý thư viện trực tuyến |  |  | Creator | Group 17 |
|  | Project Code | LIBERO-LMS |  |  | Reviewer/Approver | ThS Nguyen Thi Thanh Truc |
|  | Document Code | LIBERO-LMS_Testcase_v2.0 |  |  | Issue Date | 2026-12-18 |
|  |  |  |  |  | Version | 2.0 |
| | | | | | | |
| | | | | | | |
|  | Record of change |  |  |  |  |  |
|  | Effective Date | Version | Change Item | *A,D,M | Change description | Reference |
|  | 2026-11-09 | 1.0 | ALL | A – Thêm mới | Tạo bộ Test Case Lab 1 cho các API Authentication, Book Search, Book Detail và Categories | LIBERO Requirement, API Contracts v1 |
|  | 18/12/2026 | 2.0 | ALL | A, M – Mở rộng & Sửa | Mở rộng bộ Test Case toàn dự án gồm 9 Module (141 ca), bao phủ 20 Use Case, 55 endpoint LIBERO.Contracts v2.2.0, 12 tiêu chí chấp nhận (AC-01..AC-12), job nền, đồng thời và WPF; sửa lỗi chính tả và route /health từ Lab 1. | docs/libero-srs/, CONTRACT_MAPPING.md (v2.2.0), MANUAL_TEST_M1_M5.md |

## Test case List

|  |  |  | TEST CASE LIST |  |  |
|---|---|---|---|---|---|
| | | | | | |
|  | Project Name |  | LIBERO – Hệ thống quản lý thư viện trực tuyến |  |  |
|  | Project Code |  | LIBERO-LMS |  |  |
| | | | | | |
|  | Test Environment Setup Description |  | 1. Server API: ASP.NET Core 10 Web API (LIBERO.Api, net10.0) tại http://localhost:5080<br>2. Client App: WPF Desktop (LIBERO, net8.0-windows) bật đủ 10 cờ Api:Use* trong libero.settings.json<br>3. Contracts: LIBERO.Contracts v2.2.0 (55 endpoint; 50 đã triển khai, 5 chưa triển khai)<br>4. Database & SMTP Dev: PostgreSQL 16-alpine (Docker cổng 5433, seed 0001..0003) + Mailpit (1025/8025)<br>5. Công cụ & Kiểm thử: WPF App, Swagger / curl.exe, psql / pgAdmin 4, xUnit + Testcontainers, LogicHarness |  |  |
|  | Operating System |  | Windows 10/11 (x64) |  |  |
|  | Framework |  | .NET 10 (LIBERO.Api), .NET 8 WPF (LIBERO), LIBERO.Contracts v2.2.0 |  |  |
|  | Execution Environment |  | API chạy cục bộ tại http://localhost:5080 + Ứng dụng WPF LIBERO + Docker Compose |  |  |
|  | Hardware |  | CPU x64 4+ cores, RAM 8GB+ (hỗ trợ chạy Docker Desktop & Visual Studio) |  |  |
| | | | | | |
|  | No | Function Name | Sheet Name | Description | Pre-Condition |
|  | 1.0 | Authentication, Profile & Opening Hours | Module1 | Kiểm tra đăng ký, đăng nhập, quên mật khẩu OTP, hồ sơ cá nhân, giờ mở cửa công khai và chế độ Kiosk | API đang chạy tại http://localhost:5080; PostgreSQL + Mailpit hoạt động; WPF bật cờ UseAuth, UseUsers |
|  | 2.0 | User Management (Admin) | Module2 | Kiểm tra tìm kiếm, tạo mới, sửa thông tin/vai trò và khóa/mở khóa tài khoản người dùng của Admin | Có JWT Admin hợp lệ (admin@gmail.com / AD0001); WPF bật cờ UseAuth, UseUsers |
|  | 3.0 | Book Catalog & Inventory | Module3 | Kiểm tra tìm kiếm, lọc sách, phân trang, chi tiết, tra cứu ISBN/Barcode, nhập/sửa sách, upload ảnh bìa, thống kê kho và import/export | Có JWT Reader/Librarian; PostgreSQL có dữ liệu seed (0001_dev_seed / 0002_extra_books); WPF bật UseCatalog, UseBooks |
|  | 4.0 | Wishlist & Book Reviews | Module4 | Kiểm tra thêm/xóa/xem danh sách yêu thích và xem/viết đánh giá 1–5 sao theo BR-10, BR-24 | Có JWT Reader (22520001) & Librarian (NV0007); WPF bật UseCatalog, UseBooks; API có dữ liệu sách và phiếu mượn đã trả |
|  | 5.0 | Reservations | Module5 | Kiểm tra đặt giữ sách trực tuyến, hủy đơn của độc giả và hàng đợi xác nhận/từ chối của thủ thư | Có JWT Reader (22520001, 22520002), Librarian (NV0007); sách "AI: A Modern Approach" (B003, 2 bản) và "Design Patterns" (B009, 2 bản) |
|  | 6.0 | Loans, Returns, Renewal & Fines | Module6 | Kiểm tra kiểm điều kiện mượn, lập phiếu mượn, trả sách, tính phạt quá hạn/đền bù, gia hạn và thu nợ phạt | Có JWT Librarian (NV0007) & Reader (22520001, 22520002); tham số mặc định MaxBooks=5, LoanDays=14, FineRate=5.000₫/ngày; WPF bật UseLoans, UseCatalog |
|  | 7.0 | Dashboard, Reports & Notifications | Module7 | Kiểm tra Dashboard 3 vai trò, Báo cáo tóm tắt theo kỳ, Xuất báo cáo và Chuông/Ngăn thông báo thời gian thực | Có JWT Reader, Librarian, Admin; WPF bật đủ UseReports, UseNotifications, UseCatalog, UseLoans |
|  | 8.0 | System Config, SMTP & Audit Log | Module8 | Kiểm tra đọc/ghi cấu hình tham số nghiệp vụ, mã hóa/xóa App Password SMTP, gửi email thử và xem Audit Log chỉ đọc | Có JWT Admin (admin@gmail.com); Docker Mailpit đang chạy ở cổng 1025/8025; API có DataEncryption:Key; WPF bật UseConfig |
|  | 9.0 | Health, Security, Jobs & Concurrency | Module9 | Kiểm tra /health, bảo mật JWT/RateLimit/RBAC, 4 job nền lưu thông, Email Outbox, test đồng thời và phục hồi lỗi trên WPF | API + PostgreSQL + Mailpit hoạt động; tham khảo LIBERO.Api.Tests (Concurrency, Jobs, Security) và MANUAL_TEST_M1_M5 §X |

## Module1

| Module Code | Module1 (Authentication, Profile & Opening Hours) |  |  |  |  |  |  |  | Pass |
|---|---|---|---|---|---|---|---|---|---|
| Test requirement | Kiểm tra đăng ký, đăng nhập, quên mật khẩu OTP, hồ sơ cá nhân, xác thực JWT và giờ mở cửa (UC-01, UC-02, UC-03, UC-18) |  |  |  |  |  |  |  | Fail |
| Tester | Group 17 |  |  |  |  |  |  |  | Untested |
| Pass | Fail | Untested | N/A | Number of Test cases |  |  |  |  | N/A |
| 24 | 0 | 0 | 2 | 26 |  |  |  |  |  |
| | | | | | | | | | |
| ID | Test Case Description | Test Case Procedure | Expected Output | Inter-test case Dependence | Result | Test date | Note |  |  |
|  | FUNCTION |  |  |  |  |  |  |  |  |
|  | FUNCTION 1: User Registration (UC-02, #2) |  |  |  |  |  |  |  |  |
| AUTH_01 | Đăng ký tài khoản Độc giả mới với thông tin hợp lệ (API & WPF) | 1. Mở màn hình Đăng nhập WPF → chọn tab Đăng ký (hoặc Swagger POST /api/auth/register).<br>2. Nhập họ tên "Nguyễn Văn Test", Email "reader.new@libero.local", CCCD "079299990001", SĐT "0909123456", Mật khẩu "Password123".<br>3. Nhấn Tạo tài khoản / Execute. | HTTP 201 Created. Server tự sinh mã thẻ UserCode (định dạng 22xxxxxx), Role = Reader, Status = Active. WPF hiển thị toast báo mã thẻ mới tạo. | None | Pass |  | UC-02, BR-26, BR-27 (#2). Đã có unit/integration test trong RegisterEndpointTests & ApiAuthServiceTests. |  |  |
| AUTH_02 | Đăng ký với Email đã tồn tại trong hệ thống | 1. Chọn POST /api/auth/register (hoặc tab Đăng ký WPF).<br>2. Nhập Email "user@gmail.com", CCCD mới "079299990002", Mật khẩu "Password123".<br>3. Gửi yêu cầu. | HTTP 409 Conflict. ApiError có Code = "DUPLICATE_EMAIL" và thông báo tiếng Việt báo email đã được sử dụng. | None | Pass |  | UC-02 [E1], #2. Đã kiểm thử tự động trong RegisterEndpointTests. |  |  |
| AUTH_03 | Đăng ký với số CCCD/Thẻ SV đã được tài khoản khác sử dụng | 1. Chọn POST /api/auth/register (hoặc tab Đăng ký WPF).<br>2. Nhập Email mới "reader.other@libero.local", CCCD trùng "079200000001" (của 22520001), Mật khẩu "Password123".<br>3. Gửi yêu cầu. | HTTP 409 Conflict. ApiError có Code = "DUPLICATE_IDENTITY_NUMBER" và thông báo số CCCD/thẻ sinh viên đã được đăng ký. | None | Pass |  | UC-02, #2, M1-07. Đã kiểm thử trong RegisterEndpointTests. |  |  |
| AUTH_04 | Đăng ký với mật khẩu ngắn hơn 8 ký tự | 1. Gửi POST /api/auth/register với Email hợp lệ, CCCD "079299990003", Password = "1234567" (7 ký tự). | HTTP 400 Bad Request. ApiError có Code = "VALIDATION_FAILED" và FieldErrors chứa khóa "Password". | None | Pass |  | BR-27, BR-45 (#2). |  |  |
| AUTH_05 | Đăng ký bỏ trống hoặc thiếu CCCD/Thẻ sinh viên | 1. Gửi POST /api/auth/register với Email hợp lệ, Password "Password123", IdentityNumber = "". | HTTP 400 Bad Request. Trả về FieldErrors tại trường "IdentityNumber". | None | Pass |  | CONTRACT_MAPPING #2, BR-45. |  |  |
| AUTH_06 | Kiểm tra server bỏ qua Role/UserCode truyền thừa khi tự đăng ký | 1. Gửi POST /api/auth/register kèm JSON có thêm "role": "Admin", "userCode": "AD9999" với email & CCCD mới.<br>2. Kiểm tra UserDto trả về và bản ghi trong bảng users. | HTTP 201 Created. Role luôn là "Reader" và UserCode do server tự sinh theo chuỗi 22xxxxxx, không tạo quyền Admin. | None | Pass |  | BR-26, NFR-06 (#2). |  |  |
|  | FUNCTION 2: User Login & JWT Authorization (UC-01, #1) |  |  |  |  |  |  |  |  |
| AUTH_07 | Đăng nhập thành công bằng Email và mật khẩu hợp lệ | 1. Mở POST /api/auth/login (hoặc màn Đăng nhập WPF).<br>2. Nhập Identifier = "user@gmail.com", Password = "12345678".<br>3. Gửi yêu cầu. | HTTP 200 OK. Trả về LoginResponse gồm AccessToken (JWT HS256, thời hạn 480 phút) và Role = Reader. WPF điều hướng tới Trang chủ Độc giả. | None | Pass |  | UC-01, AC-01, D-A3 (#1), M1-01. |  |  |
| AUTH_08 | Đăng nhập thành công bằng mã người dùng (UserCode) | 1. Đăng xuất phiên hiện tại trên WPF (hoặc gọi POST /api/auth/login).<br>2. Nhập Identifier = "NV0007", Password = "12345678".<br>3. Nhấn Đăng nhập. | HTTP 200 OK. Đăng nhập thành công với vai trò Librarian; trên WPF hiển thị menu Quầy mượn, Quầy trả, Đặt giữ, Kho sách. | None | Pass |  | UC-01, BR-32 (#1), M1-02. |  |  |
| AUTH_09 | Đăng nhập với mật khẩu không chính xác (tài khoản có tồn tại) | 1. Gửi POST /api/auth/login với Identifier = "user@gmail.com", Password = "WrongPassword1". | HTTP 401 Unauthorized. Trả về ApiError Code = "INVALID_CREDENTIALS" và thông báo "Tên đăng nhập hoặc mật khẩu không chính xác."; bộ đếm sai tăng 1. | None | Pass |  | UC-01 [E1], M1-03. Đã sửa từ AUTH_05 của Lab 1. |  |  |
| AUTH_10 | Đăng nhập bằng Email không tồn tại trong hệ thống | 1. Gửi POST /api/auth/login với Identifier = "notfound@libero.local", Password = "12345678". | HTTP 401 Unauthorized. Trả về cùng Code = "INVALID_CREDENTIALS" và thông báo giống AUTH_09, không tiết lộ email có tồn tại hay không. | None | Pass |  | NFR-05 (#1). Đã sửa từ AUTH_06 của Lab 1. |  |  |
| AUTH_11 | Nhập sai mật khẩu 5 lần liên tiếp gây khóa tài khoản và tạo thông báo cho Admin | 1. Dùng tài khoản Reader phụ (ví dụ 22520010), gửi POST /api/auth/login sai mật khẩu 5 lần liên tiếp.<br>2. Ở lần thứ 6, nhập đúng mật khẩu "12345678" để thử đăng nhập lại.<br>3. Đăng nhập bằng Admin kiểm tra chuông thông báo. | 4 lần đầu trả 401 INVALID_CREDENTIALS; lần 5 khóa tài khoản (Locked) và sinh thông báo cho Admin đang hoạt động; lần 6 dù đúng mật khẩu vẫn trả 403 ACCOUNT_LOCKED. | None | Pass |  | UC-01 [E2], BR-28, BR-25 (#1). |  |  |
| AUTH_12 | Đăng nhập bằng tài khoản đang bị khóa (locked@gmail.com) | 1. Gửi POST /api/auth/login với Identifier = "locked@gmail.com", Password = "12345678". | HTTP 403 Forbidden. Trả về Code = "ACCOUNT_LOCKED" cùng thông báo tài khoản đã bị khóa. | None | Pass |  | UC-01 [E3], BR-29 (#1), M1-04. |  |  |
| AUTH_13 | Truy cập endpoint được bảo vệ khi không gửi JWT Bearer Token | 1. Không gắn header Authorization.<br>2. Gửi GET /api/me và GET /api/books/search. | HTTP 401 Unauthorized với ApiError chuẩn BR-41. | None | Pass |  | AC-02, BR-41. |  |  |
| AUTH_14 | Truy cập endpoint bằng JWT sai chữ ký hoặc JWT đã hết hạn | 1. Gửi GET /api/me với header Authorization: Bearer invalid.jwt.token.<br>2. Gửi GET /api/me với một JWT có thời gian exp đã quá hạn. | Cả 2 trường hợp đều trả HTTP 401 Unauthorized kèm thông báo phiên đăng nhập không hợp lệ hoặc đã hết hạn; không trả dữ liệu người dùng. | AUTH_07 | Pass |  | AC-02, BR-41. Đã bổ sung Expected Output cho case AUTH_08 của Lab 1. |  |  |
|  | FUNCTION 3: Forgot Password & OTP Flow (UC-03, #3–#5) |  |  |  |  |  |  |  |  |
| AUTH_15 | Gửi yêu cầu quên mật khẩu cho email hợp lệ và kiểm tra OTP tại Mailpit | 1. Mở màn Quên mật khẩu trên WPF (hoặc POST /api/auth/forgot-password) nhập Email = "user@gmail.com".<br>2. Mở Mailpit tại http://localhost:8025. | HTTP 200 OK. Email chứa mã OTP 6 chữ số (hiệu lực 5 phút) được đẩy qua outbox và hiển thị trong Mailpit. | None | Pass |  | UC-03, BR-31 (#3), PR-44/PR-49. |  |  |
| AUTH_16 | Gửi yêu cầu quên mật khẩu với email không tồn tại trong hệ thống | 1. Gửi POST /api/auth/forgot-password với Email = "unknown@libero.local". | HTTP 404 Not Found theo UC-03 [3a]. WPF hiển thị lỗi ngay dưới ô nhập email. | None | Pass |  | UC-03 3a, CONTRACT_MAPPING #3. |  |  |
| AUTH_17 | Xác thực OTP hợp lệ ở bước Verify OTP | 1. Lấy mã OTP 6 chữ số mới nhất trong Mailpit từ AUTH_15.<br>2. Gửi POST /api/auth/verify-otp với Email = "user@gmail.com" và Otp tương ứng. | HTTP 200 OK. WPF chuyển sang bước nhập mật khẩu mới. | AUTH_15 | Pass |  | UC-03, D-11 (#4), PR-49. |  |  |
| AUTH_18 | Nhập sai OTP 5 lần liên tiếp làm OTP bị vô hiệu hóa | 1. Yêu cầu OTP mới cho "reader2@gmail.com".<br>2. Gửi POST /api/auth/verify-otp với Otp sai ("000000") 5 lần liên tiếp.<br>3. Lần thứ 6 gửi lại đúng mã OTP lấy từ Mailpit. | Các lần sai trả 400 INVALID_OTP (+ FieldErrors.Otp). Sau lần sai thứ 5, OTP bị vô hiệu; lần thứ 6 gửi đúng OTP vẫn trả 400, buộc phải yêu cầu OTP mới. | None | Pass |  | AC-09, D-11 (#4), PR-49. |  |  |
| AUTH_19 | Đặt lại mật khẩu thành công bằng OTP hợp lệ và chặn tái sử dụng OTP | 1. Lấy OTP hợp lệ mới của "reader2@gmail.com", gọi POST /api/auth/reset-password với NewPassword = "NewPass123!".<br>2. Đăng nhập thử bằng mật khẩu mới "NewPass123!".<br>3. Gọi lại POST /api/auth/reset-password một lần nữa với chính OTP đó (sau đó đổi lại về "12345678"). | Bước 1 trả HTTP 200 OK và ghi Audit PASSWORD_RESET. Bước 2 đăng nhập thành công. Bước 3 trả 400 INVALID_OTP vì OTP chỉ dùng một lần. | None | Pass |  | UC-03, BR-27, D-11 (#5). |  |  |
|  | FUNCTION 4: Personal Profile & Change Password (UC-18, #6–#8) |  |  |  |  |  |  |  |  |
| AUTH_20 | Xem thông tin hồ sơ cá nhân của tài khoản đang đăng nhập | 1. Đăng nhập Reader "user@gmail.com" trên WPF → mở màn Tài khoản (hoặc gọi GET /api/me kèm JWT). | HTTP 200 OK. Trả đúng UserCode = "22520001", CCCD = "079200000001", FullName = "Lê Minh Anh", không chứa PasswordHash. | AUTH_07 | Pass |  | UC-18, NFR-05 (#6), M1-08. |  |  |
| AUTH_21 | Cập nhật họ tên và số điện thoại cá nhân thành công | 1. Trên màn Tài khoản WPF (hoặc PUT /api/me), đổi Phone = "0988777666", giữ nguyên Email → Lưu.<br>2. Đăng xuất rồi đăng nhập lại. | HTTP 200 OK. Ghi Audit "Cập nhật hồ sơ". Sau khi đăng nhập lại, số điện thoại mới vẫn được lưu và hiển thị đúng. | AUTH_20 | Pass |  | UC-18, D-09 (#7), M1-09. |  |  |
| AUTH_22 | Cập nhật hồ sơ với Email bị trùng tài khoản khác | 1. Đăng nhập "user@gmail.com", gọi PUT /api/me gửi Email = "reader2@gmail.com". | HTTP 409 Conflict với Code = "DUPLICATE_EMAIL", dữ liệu cũ không bị thay đổi. | AUTH_07 | Pass |  | UC-18, #7. |  |  |
| AUTH_23 | Đổi mật khẩu cá nhân: sai mật khẩu hiện tại vs đổi thành công | 1. Trên màn Tài khoản / Hồ sơ, nhập CurrentPassword sai → Lưu.<br>2. Nhập đúng CurrentPassword = "12345678", NewPassword = "abcd1234" → Lưu.<br>3. Đăng xuất, đăng nhập bằng "abcd1234" rồi đổi lại về "12345678". | Bước 1 trả HTTP 409 WRONG_CURRENT_PASSWORD và ghi Audit thất bại. Bước 2 trả HTTP 200 OK và ghi Audit "Đổi mật khẩu". Bước 3 đăng nhập được bằng mật khẩu mới. | AUTH_07 | Pass |  | UC-18, D-09 (#8), M1-10, M1-11. |  |  |
|  | FUNCTION 5: Public Opening Hours & Kiosk Mode (FR-AUTH-08, FR-KIO-01..04) |  |  |  |  |  |  |  |  |
| AUTH_24 | Lấy giờ mở cửa thư viện công khai không cần JWT và hiển thị trên màn Đăng nhập | 1. Gửi GET /api/public/opening-hours không có header Authorization.<br>2. Mở màn hình Đăng nhập WPF ở chế độ bật cờ API. | HTTP 200 OK. Trả LibraryHoursDto mặc định 07:30–20:00, OpenDays = [1..6] (Thứ 2–Thứ 7), tính IsOpenNow đúng theo giờ địa phương. WPF hiển thị trạng thái "Đang mở cửa" / "Đang đóng cửa". | None | Pass |  | FR-AUTH-08, BR-37 (#49), PR-51. |  |  |
| AUTH_25 | Chế độ Kiosk: chỉ cho phép Reader đăng nhập và ẩn "Ghi nhớ đăng nhập" | 1. Khởi chạy WPF với tham số chế độ Kiosk.<br>2. Kiểm tra màn hình Đăng nhập và thử đăng nhập bằng Librarian (NV0007) rồi Reader (22520001). | Chặn tài khoản Librarian/Admin ở chế độ Kiosk, ẩn checkbox Ghi nhớ đăng nhập, chỉ hiển thị menu Reader. | None | N/A |  | FR-KIO-02, FR-KIO-04. Chưa triển khai (ngoài backlog, xem REMAINING_WORK_PLAN §2.3). |  |  |
| AUTH_26 | Chế độ Kiosk: tự động đăng xuất và xóa dữ liệu phiên sau KioskIdleMinutes không thao tác | 1. Đăng nhập Reader trên màn hình Kiosk.<br>2. Không thao tác chuột/bàn phím trong KioskIdleMinutes (mặc định 5 phút). | Hiển thị cảnh báo đếm ngược, tự đăng xuất về màn Đăng nhập, xóa token, form và cache trang. | AUTH_25 | N/A |  | FR-KIO-01, FR-KIO-03, AC-11. Chưa triển khai (ngoài backlog). |  |  |

## Module2

| Module Code | Module2 (User Management (Admin)) |  |  |  |  |  |  |  | Pass |
|---|---|---|---|---|---|---|---|---|---|
| Test requirement | Kiểm tra quản lý tài khoản người dùng dành cho Admin (UC-04, #9–#12, BR-30, BR-32, BR-33, BR-34) |  |  |  |  |  |  |  | Fail |
| Tester | Group 17 |  |  |  |  |  |  |  | Untested |
| Pass | Fail | Untested | N/A | Number of Test cases |  |  |  |  | N/A |
| 14 | 0 | 0 | 0 | 14 |  |  |  |  |  |
| | | | | | | | | | |
| ID | Test Case Description | Test Case Procedure | Expected Output | Inter-test case Dependence | Result | Test date | Note |  |  |
|  | FUNCTION |  |  |  |  |  |  |  |  |
|  | FUNCTION 1: Search & Filter Users (UC-04, #9) |  |  |  |  |  |  |  |  |
| USER_01 | Lấy danh sách người dùng mặc định (phân trang server) | 1. Đăng nhập Admin trên WPF → mở Quản lý người dùng (hoặc gọi GET /api/admin/users kèm JWT Admin). | HTTP 200 OK. Trả PagedResult<AdminUserDto> (Page=1, PageSize=8), sắp xếp theo UserId tăng dần, có đủ mã thẻ UserCode và CCCD/Thẻ SV. | None | Pass |  | UC-04, NFR-04 (#9), AdminUsersEndpointTests. |  |  |
| USER_02 | Tìm kiếm người dùng theo mã thẻ và từ khóa không dấu, lọc theo Role/Status | 1. Gọi GET /api/admin/users?query=2252&role=Reader.<br>2. Gọi GET /api/admin/users?query=le minh anh&status=Active. | HTTP 200 OK. Trả chính xác tài khoản 22520001 (Lê Minh Anh); tìm kiếm không phân biệt hoa thường/dấu tiếng Việt. | USER_01 | Pass |  | UC-04 (#9), M4-07. |  |  |
| USER_03 | Phân quyền: Reader hoặc Librarian gọi API quản trị người dùng | 1. Dùng JWT của Reader (22520001) hoặc Librarian (NV0007) gọi GET /api/admin/users. | HTTP 403 Forbidden. Không lộ danh sách người dùng. | None | Pass |  | BR-32, AC-02, EndpointAuthorizationMatrix. |  |  |
|  | FUNCTION 2: Create User (UC-04, #10) |  |  |  |  |  |  |  |  |
| USER_04 | Admin tạo tài khoản Thủ thư mới thành công kèm email kích hoạt | 1. Trong Quản lý người dùng WPF, bấm Thêm người dùng (hoặc POST /api/admin/users).<br>2. Nhập Họ tên "Trần Thủ Thư", Email "staff.new@libero.local", Role = Librarian, Mật khẩu tạm "TempPass123", tích SendActivationEmail = true.<br>3. Lưu → kiểm tra Mailpit và thử đăng nhập bằng tài khoản mới. | HTTP 201 Created. Server tự sinh mã NVxxxx, ghi Audit "Tạo tài khoản", xếp email kích hoạt vào outbox (không chứa mật khẩu tạm). Tài khoản mới đăng nhập được với vai trò Thủ thư. | USER_01 | Pass |  | UC-04, BR-33, D-15, D-29 (#10), M4-08. |  |  |
| USER_05 | Admin tạo tài khoản với Email đã tồn tại | 1. Gửi POST /api/admin/users với Email = "user@gmail.com", Role = Reader, TemporaryPassword = "TempPass123". | HTTP 409 Conflict với Code = "DUPLICATE_EMAIL". | USER_01 | Pass |  | UC-04 (#10). |  |  |
| USER_06 | Admin tạo tài khoản với mật khẩu tạm dưới 8 ký tự | 1. Gửi POST /api/admin/users với Email mới, TemporaryPassword = "1234567". | HTTP 400 Bad Request với FieldErrors.TemporaryPassword. | USER_01 | Pass |  | BR-27, BR-45 (#10). |  |  |
|  | FUNCTION 3: Update User & Change Role (UC-04, #11) |  |  |  |  |  |  |  |  |
| USER_07 | Admin cập nhật họ tên và email cho người dùng khác | 1. Chọn tài khoản tạo ở USER_04, gửi PUT /api/admin/users/{id} đổi FullName thành "Trần Thủ Thư B", giữ nguyên Role = Librarian. | HTTP 200 OK. Thông tin cập nhật thành công; không đổi Role thì không vô hiệu JWT cũ của user đó. | USER_04 | Pass |  | UC-04 (#11). |  |  |
| USER_08 | Admin đổi vai trò người dùng sạch (không có giao dịch mở) làm token cũ mất hiệu lực | 1. Đăng nhập tài khoản Thủ thư mới tạo ở cửa sổ WPF hoặc lấy sẵn JWT.<br>2. Admin gọi PUT /api/admin/users/{id} đổi Role từ Librarian → Reader.<br>3. Dùng JWT cũ gọi GET /api/me. | PUT trả HTTP 200 OK và ghi Audit "Đổi vai trò" (before/after). Request tiếp theo dùng JWT cũ bị HTTP 401 Unauthorized (WPF tự đăng xuất); đăng nhập lại nhận menu Reader. | USER_04 | Pass |  | BR-34, BR-36 (#11), X-02. |  |  |
| USER_09 | Admin cố gắng tự đổi vai trò của chính mình | 1. Admin đang đăng nhập (AD0001) gọi PUT /api/admin/users/{selfId} với Role = Librarian. | HTTP 400 Bad Request kèm FieldErrors.Role báo không thể tự đổi vai trò của chính mình. | USER_01 | Pass |  | D-13, CONTRACT_MAPPING #11. |  |  |
| USER_10 | Admin đổi vai trò Độc giả đang còn phiếu mượn, đơn giữ hoặc nợ phạt chưa thu | 1. Đảm bảo Độc giả A (22520001) có ít nhất 1 phiếu đang mượn / đơn đặt giữ / khoản phạt chưa thu.<br>2. Admin chọn 22520001 → sửa Role thành Librarian → Lưu. | HTTP 400 Bad Request kèm FieldErrors.Role chặn đổi vai trò; dữ liệu DB giữ nguyên Role = Reader. | None | Pass |  | D-14, CONTRACT_MAPPING #11, M4-12. |  |  |
|  | FUNCTION 4: Lock & Unlock User (UC-04, #12) |  |  |  |  |  |  |  |  |
| USER_11 | Admin khóa tài khoản kèm lý do và kiểm tra hiệu lực tức thì lên token đang sống | 1. Lấy JWT đang hoạt động của tài khoản Độc giả B (22520002).<br>2. Admin gọi PUT /api/admin/users/{idB}/lock với IsLocked = true, Reason = "Vi phạm nội quy".<br>3. Dùng JWT của B gọi GET /api/me, và thử đăng nhập lại bằng B. | PUT trả 200 OK, ghi Audit. Request bằng JWT đang sống trả 403 ACCOUNT_LOCKED (D-27); đăng nhập lại cũng trả 403 ACCOUNT_LOCKED. | None | Pass |  | BR-29, BR-30, D-27 (#12), M4-09. |  |  |
| USER_12 | Admin mở khóa tài khoản đã bị khóa (đặt lại bộ đếm đăng nhập sai) | 1. Admin gọi PUT /api/admin/users/{idB}/lock với IsLocked = false.<br>2. Tài khoản B đăng nhập lại với mật khẩu đúng "12345678". | PUT trả 200 OK, Status = Active, FailedLoginAttempts = 0, ghi Audit. Tài khoản B đăng nhập thành công. | USER_11 | Pass |  | BR-28, BR-36 (#12), M4-10. |  |  |
| USER_13 | Admin khóa tài khoản bỏ trống lý do hoặc tự khóa chính mình | 1. Gửi PUT /api/admin/users/{idB}/lock với IsLocked = true, Reason = "".<br>2. Gửi PUT /api/admin/users/{selfAdminId}/lock với IsLocked = true, Reason = "Test". | Case 1 trả HTTP 400 Bad Request (FieldErrors.Reason). Case 2 trả HTTP 409 Conflict với Code = "CANNOT_LOCK_SELF". | USER_01 | Pass |  | BR-30 (#12), M4-11. |  |  |
| USER_14 | Khóa lại tài khoản đã khóa hoặc mở khóa tài khoản đang Active (idempotent) | 1. Gọi PUT /api/admin/users/{lockedId}/lock với IsLocked = true, Reason = "Lý do mới".<br>2. Kiểm tra Audit Log và LockReason của tài khoản đó. | HTTP 200 OK, giữ nguyên lý do khóa ban đầu và không ghi trùng Audit Log. | None | Pass |  | CONTRACT_MAPPING #12. |  |  |

## Module3

| Module Code | Module3 (Book Catalog & Inventory) |  |  |  |  |  |  |  | Pass |
|---|---|---|---|---|---|---|---|---|---|
| Test requirement | Kiểm tra tra cứu danh mục sách, chi tiết, quản lý kho, ảnh bìa và thống kê tồn kho (UC-05, UC-13, #13–#20, #50–#53) |  |  |  |  |  |  |  | Fail |
| Tester | Group 17 |  |  |  |  |  |  |  | Untested |
| Pass | Fail | Untested | N/A | Number of Test cases |  |  |  |  | N/A |
| 20 | 0 | 0 | 4 | 24 |  |  |  |  |  |
| | | | | | | | | | |
| ID | Test Case Description | Test Case Procedure | Expected Output | Inter-test case Dependence | Result | Test date | Note |  |  |
|  | FUNCTION |  |  |  |  |  |  |  |  |
|  | FUNCTION 1: Book Search & Pagination (UC-05, #13) |  |  |  |  |  |  |  |  |
| BOOK_01 | Lấy danh sách sách không có điều kiện lọc (mặc định Page=1, PageSize=8) | 1. Xác thực bằng JWT Reader (hoặc Librarian).<br>2. Gọi GET /api/books/search không truyền tham số lọc. | HTTP 200 OK. Trả PagedResult<BookSummaryDto> với Page = 1, PageSize = 8, tối đa 8 đầu sách trang đầu và TotalCount khớp tổng đầu sách đang hoạt động. | None | Pass |  | UC-05, NFR-04 (#13). |  |  |
| BOOK_02 | Tìm kiếm sách tiếng Việt không dấu và có dấu / viết hoa | 1. Gọi GET /api/books/search?query=nha gia kim.<br>2. Gọi GET /api/books/search?query=NHÀ GIẢ KIM. | Cả 2 lần trả HTTP 200 OK và đều có đầu sách "Nhà giả kim" (B012) trong kết quả. | None | Pass |  | FR-CAT-01, D-30 (#13), M1-12. |  |  |
| BOOK_03 | Tìm kiếm sách theo tên tác giả và theo ISBN có dấu gạch / không dấu gạch | 1. Gọi GET /api/books/search?query=Robert C. Martin (hoặc tên tác giả không dấu).<br>2. Lần lượt tìm "9780134494166" và "978-0-134-49416-6". | HTTP 200 OK. Cả tìm theo tác giả và 2 dạng ISBN đều trả đúng đầu sách "Clean Architecture". | None | Pass |  | UC-05 (#13), M1-13. |  |  |
| BOOK_04 | Tìm kiếm với từ khóa không tồn tại trong hệ thống | 1. Gọi GET /api/books/search?query=khong_ton_tai_xyz_999. | HTTP 200 OK. Danh sách Items rỗng và TotalCount = 0. | None | Pass |  | UC-05 (#13). |  |  |
| BOOK_05 | Lọc sách theo Thể loại (CategoryId) và xóa bộ lọc | 1. Gọi GET /api/books/search?categoryId=1 (hoặc trên WPF chọn thể loại "Công nghệ phần mềm").<br>2. Bỏ lọc thể loại để tải lại toàn bộ. | Bước 1 trả đúng các đầu sách thuộc thể loại đã chọn; bước 2 khôi phục lại tổng danh sách ban đầu. | None | Pass |  | UC-05 (#13), M1-14. |  |  |
| BOOK_06 | Lọc sách theo trạng thái sẵn có: Available (>3), Limited (1–3), Unavailable (0) | 1. Lần lượt gọi GET /api/books/search với Status = Available, Limited, Unavailable. | HTTP 200 OK. Mọi sách trả về có AvailableCopies và Status khớp quy tắc BR-08 (>3: Available; 1..3: Limited; 0: Unavailable). | None | Pass |  | BR-08 (#13). Đã bao gồm đầy đủ cả 3 trạng thái thay vì Untested như Lab 1. |  |  |
| BOOK_07 | Phân trang hợp lệ (trang 1, trang 2) và trang vượt quá tổng số trang | 1. Gọi GET /api/books/search?page=1&pageSize=2.<br>2. Gọi GET /api/books/search?page=2&pageSize=2.<br>3. Gọi GET /api/books/search?page=9999&pageSize=8. | Trang 1 và 2 trả mỗi trang 2 sách không trùng lặp; trang 9999 trả HTTP 200 OK với Items rỗng nhưng giữ TotalCount thật. | BOOK_01 | Pass |  | NFR-04, Paging.cs (#13). |  |  |
| BOOK_08 | Kiểm tra giá trị biên phân trang: Page=0/-1/abc và PageSize=0/-1/100/101/abc | 1. Gọi GET /api/books/search?pageSize=100.<br>2. Lần lượt gọi với Page=0, Page=-1, Page=abc, PageSize=0, PageSize=-1, PageSize=101, PageSize=abc. | PageSize=100 trả 200 OK (giới hạn MaxPageSize = 100). Tất cả các case ngoài biên 1..100 hoặc sai kiểu trả HTTP 400 Bad Request kèm FieldErrors. | None | Pass |  | Paging.MaxPageSize = 100, BR-45 (#13). |  |  |
|  | FUNCTION 2: Book Detail, Lookup & Categories (#14, #15, #20) |  |  |  |  |  |  |  |  |
| BOOK_09 | Xem chi tiết sách tồn tại bằng Reader và bằng Librarian | 1. Gọi GET /api/books/{id} (ví dụ Clean Architecture) bằng JWT Reader.<br>2. Gọi lại chính URL đó bằng JWT Librarian. | HTTP 200 OK. Trả đúng BookDetailDto (tác giả, ISBN, kệ, TotalCopies, AvailableCopies, RatingAverage). Reader nhận IsWishlisted & CanReview có giá trị bool; Librarian nhận null cho 2 trường này. | None | Pass |  | UC-06, D-22 (#14), M1-15. |  |  |
| BOOK_10 | Kiểm tra ID tại giới hạn số nguyên lớn nhất | 1. Lần lượt gọi GET /api/books/{id} với id = 2147483647. | HTTP 404 Not Found. Hệ thống thông báo không tìm thấy đầu sách. | None | Pass |  | BR-43 (#14). |  |  |
| BOOK_11 | Xem chi tiết sách với ID không tồn tại hoặc ID sai định dạng (0, -1, abc, vượt int32) | 1. Lần lượt gọi GET /api/books/{id} với id = 999999, 0, -1, abc, 2147483648. | Đều trả HTTP 404 Not Found (id không tồn tại trả ApiError 404; id không khớp {id:int} trả 404 chuẩn StatusCodePages). | None | Pass |  | BR-43 (#14). |  |  |
| BOOK_12 | Tra cứu sách theo ISBN hoặc Barcode (chế độ nhập sách vs chế độ quầy mượn) | 1. Thủ thư gọi GET /api/books/lookup?isbn=9786041000128.<br>2. Thủ thư gọi GET /api/books/lookup?barcode=LB-B002-1.<br>3. Thử gọi với sách đã hết bản khả dụng và tham số ForCheckout=true&UserCode=22520001. | Bước 1 & 2 trả 200 OK BookLookupResultDto. Bước 3 trả 409 Conflict với Code = "BOOK_UNAVAILABLE". | None | Pass |  | D-03, D-05 (#15), M4-06. |  |  |
| BOOK_13 | Lấy danh sách đầy đủ thể loại sách và đối chiếu với PostgreSQL | 1. Gọi GET /api/categories kèm JWT Reader hoặc Librarian.<br>2. Đối chiếu với SELECT count(*), category_name FROM categories. | HTTP 200 OK. Trả đầy đủ các thể loại đang hoạt động, mã và tên khớp chính xác PostgreSQL (reference seed chèn 5 thể loại; nạp thêm dev-seed `0002_extra_books.sql` thì nhiều hơn). | None | Pass |  | D-06 (#20), 0002_seed_reference_data.sql. |  |  |
| BOOK_14 | Phân quyền: Admin gọi /api/books/search hoặc Reader gọi /api/books/lookup | 1. Admin gọi GET /api/books/search.<br>2. Reader gọi GET /api/books/lookup?isbn=9786041000128. | Cả 2 đều trả HTTP 403 Forbidden theo ma trận phân quyền BR-32. | None | Pass |  | BR-32, EndpointAuthorizationMatrix. |  |  |
|  | FUNCTION 3: Book Admin CRUD, Cover Upload & Inventory Stats (UC-13, #16, #17, #50, #52) |  |  |  |  |  |  |  |  |
| BOOK_15 | Thủ thư thêm đầu sách mới hợp lệ, tự sinh bản sao liên tiếp và ghi Audit | 1. Trên Kho sách WPF (hoặc POST /api/books), nhập ISBN mới "978-6-049-99999-1", Tên "Giải tích ứng dụng", Tác giả mới, Thể loại "Toán học", CopyCount = 2, StartBarcode = "LB-T001-1".<br>2. Lưu và tra cứu lại sách vừa tạo. | HTTP 201 Created. Sinh 2 bản sao mã "LB-T001-1" và "LB-T001-2", TotalCopies=2, AvailableCopies=2, cập nhật search_text và ghi Audit "Nhập kho". | None | Pass |  | UC-13, BR-19, D-06 (#16), M4-02. |  |  |
| BOOK_16 | Thêm đầu sách bị trùng ISBN hoặc trùng mã vạch bắt đầu | 1. Gửi POST /api/books với ISBN đã tồn tại "978-0-134-49416-6".<br>2. Gửi POST /api/books với ISBN mới nhưng StartBarcode trùng "LB-B002-1". | Lần lượt trả HTTP 409 Conflict với Code = "DUPLICATE_ISBN" và "DUPLICATE_BARCODE". | None | Pass |  | BR-19 (#16), M4-03. |  |  |
| BOOK_17 | Cập nhật đầu sách và nhập thêm bản sao (kiểm tra trùng barcode & ngừng lưu hành IsActive=false) | 1. Gửi PUT /api/books/{id} (sách ở BOOK_15) nhập thêm AdditionalCopies = 1, StartBarcode = "LB-T001-3".<br>2. Thử nhập thêm với mã vạch trùng "LB-B002-2".<br>3. Sửa IsActive = false rồi dùng JWT Reader tra cứu sách này. | Bước 1 trả 200 OK, tổng bản tăng lên 3. Bước 2 trả 409 DUPLICATE_BARCODE. Bước 3 Reader không thấy sách trong search và bị 404 ở GET /api/books/{id}; Librarian vẫn thấy. | BOOK_15 | Pass |  | UC-13, BR-21 (#17), M4-04, M4-05. |  |  |
| BOOK_18 | Tải lên ảnh bìa sách hợp lệ (JPG/PNG/WEBP <= 5 MB) và hiển thị trên WPF | 1. Chọn đầu sách trên form Sửa sách WPF (hoặc POST /api/books/{id}/cover multipart field "file").<br>2. Chọn ảnh PNG/JPG hợp lệ kích thước 200 KB → Lưu.<br>3. Tải lại trang Chi tiết sách & Tra cứu sách. | HTTP 200 OK trả BookDetailDto có CoverUrl mới. Ảnh bìa hiển thị đúng trên cả Kho sách và màn Độc giả (PR-48). | BOOK_15 | Pass |  | BE-210, BR-22, D-08 (#52), PR-48. |  |  |
| BOOK_19 | Tải lên ảnh bìa vượt quá 5 MB hoặc sai định dạng tệp / sai phân quyền | 1. Gửi POST /api/books/{id}/cover với file JPG dung lượng > 5 MB.<br>2. Gửi file .txt hoặc .exe đổi đuôi.<br>3. Reader thử gọi POST /api/books/{id}/cover. | Quá 5 MB trả HTTP 400 ("Ảnh vượt quá 5 MB"); sai định dạng trả 400; Reader gọi trả 403 Forbidden. | BOOK_15 | Pass |  | BE-210, BR-22 (#52), PR-48. |  |  |
| BOOK_20 | Xem thống kê toàn kho sách của Thủ thư (5 chỉ số) | 1. Đăng nhập Thủ thư mở Kho sách WPF (hoặc gọi GET /api/books/inventory/stats). | HTTP 200 OK. Trả InventoryStatsDto gồm Total, Available, BorrowedAndReserved, Damaged, Lost khớp đúng thực tế trong bảng book_copies. | None | Pass |  | D-07 (#50), PR-47, M4-01. |  |  |
|  | FUNCTION 4: Out-of-Scope / Unimplemented Book Features (N/A) |  |  |  |  |  |  |  |  |
| BOOK_21 | Tải file mẫu nhập sách (.xlsx) — GET /api/books/import/template | 1. Thủ thư gọi GET /api/books/import/template. | Tải về file .xlsx mẫu gồm 5 cột bắt buộc và cột Mã vạch bắt đầu. | None | N/A |  | BE-209 (#53). Chưa triển khai (backlog Could). |  |  |
| BOOK_22 | Import danh mục sách từ Excel/CSV (preview & commit) — POST /api/books/import | 1. Chọn file .xlsx/.csv <= 10 MB xem trước các dòng hợp lệ/lỗi rồi xác nhận nhập. | mode=preview trả BookImportPreviewDto; mode=commit nhập dòng hợp lệ + sinh barcode + Audit; file > 10 MB trả 413. | None | N/A |  | BE-209, BR-23 (#18). Chưa triển khai (backlog Could). |  |  |
| BOOK_23 | Xuất dữ liệu kho sách phía server — GET /api/books/export | 1. Thủ thư gọi GET /api/books/export với định dạng Excel/CSV và bộ lọc. | Trả file tải xuống từ server (hiện WPF đang dùng CsvBookExportService phía client). | None | N/A |  | BE-209 (#19). Chưa triển khai (backlog Could). |  |  |
| BOOK_24 | Xem lịch sử mượn của một đầu sách & Sửa bản sao lẻ trên DB qua API | 1. Gọi GET /api/books/{id}/loans.<br>2. Mở hộp thoại Quản lý bản sao lẻ khi bật cờ UseBooks để sửa vị trí/tình trạng. | Endpoint #51 chưa triển khai; thao tác sửa bản sao lẻ trên WPF đã được khóa có chủ đích ở PR-48 vì Contracts v2.2.0 chưa có route. | None | N/A |  | BE-206 (#51) & PR-48. Chưa triển khai / ngoài Contracts v2.2.0. |  |  |

## Module4

| Module Code | Module4 (Wishlist & Book Reviews) |  |  |  |  |  |  |  | Pass |
|---|---|---|---|---|---|---|---|---|---|
| Test requirement | Kiểm tra danh sách yêu thích và đánh giá nhận xét sách (UC-08, UC-09, #27–#31, BR-10, BR-24, BR-40) |  |  |  |  |  |  |  | Fail |
| Tester | Group 17 |  |  |  |  |  |  |  | Untested |
| Pass | Fail | Untested | N/A | Number of Test cases |  |  |  |  | N/A |
| 13 | 0 | 0 | 0 | 13 |  |  |  |  |  |
| | | | | | | | | | |
| ID | Test Case Description | Test Case Procedure | Expected Output | Inter-test case Dependence | Result | Test date | Note |  |  |
|  | FUNCTION |  |  |  |  |  |  |  |  |
|  | FUNCTION 1: Wishlist Management (UC-08, #27–#29) |  |  |  |  |  |  |  |  |
| REV_01 | Độc giả thêm sách vào danh sách yêu thích và kiểm tra cờ IsWishlisted | 1. Đăng nhập Reader (22520001), mở chi tiết "Clean Architecture" trên WPF → bấm Yêu thích (hoặc POST /api/wishlist/{bookId}).<br>2. Mở danh sách Yêu thích (GET /api/wishlist) và gọi lại GET /api/books/{bookId}. | POST trả HTTP 200/204; sách xuất hiện trong GET /api/wishlist và BookDetailDto.IsWishlisted = true. | None | Pass |  | UC-08, BE-207 (#27, #29, #14), M1-16. |  |  |
| REV_02 | Thêm trùng sách đã có trong danh sách yêu thích (idempotent) | 1. Gọi lại POST /api/wishlist/{bookId} cho cuốn sách đã thêm ở REV_01.<br>2. Kiểm tra DB bảng wishlists. | HTTP 200/204 thành công không báo lỗi; không tạo bản ghi trùng lặp (ràng buộc duy nhất UserId + BookId). | REV_01 | Pass |  | UC-08 [E2], BR-40 (#27). |  |  |
| REV_03 | Xóa sách khỏi danh sách yêu thích và xóa sách không có trong yêu thích | 1. Gọi DELETE /api/wishlist/{bookId} cho sách vừa thêm.<br>2. Gọi lại DELETE /api/wishlist/{bookId} lần thứ hai.<br>3. Kiểm tra GET /api/books/{bookId}. | Cả 2 lần DELETE đều trả HTTP 200/204 (lần 2 trả 204 không lỗi). BookDetailDto.IsWishlisted = false. | REV_01 | Pass |  | UC-08 (#28), M1-16. |  |  |
| REV_04 | Thao tác yêu thích với đầu sách không tồn tại và kiểm tra phân quyền Librarian | 1. Reader gọi POST /api/wishlist/999999.<br>2. Librarian gọi GET /api/wishlist. | Case 1 trả HTTP 404 Not Found. Case 2 trả HTTP 403 Forbidden (Wishlist chỉ dành cho Reader). | None | Pass |  | BR-32, BR-43 (#27, #29). |  |  |
|  | FUNCTION 2: Book Reviews & Rating (UC-09, #30–#31) |  |  |  |  |  |  |  |  |
| REV_05 | Xem danh sách đánh giá của đầu sách sắp xếp mới nhất trước và ẩn thông tin nhạy cảm | 1. Đăng nhập Reader hoặc Librarian, gọi GET /api/books/{bookId}/reviews?page=1&pageSize=8 (dùng sách "Nhà giả kim" hoặc sách seed trong 0003_demo_reviews.sql). | HTTP 200 OK. Trả PagedResult<ReviewDto> sắp xếp mới nhất trước; mỗi mục chỉ gồm ReviewId, BookId, ReaderName, Rating, Comment, CreatedAt (không có Email/CCCD). | None | Pass |  | UC-09, BE-208 (#30), PR-52, PR-53. |  |  |
| REV_06 | Độc giả chưa từng mượn sách gửi đánh giá bị từ chối theo BR-10 | 1. Đăng nhập Reader chưa từng mượn "Nhà giả kim" (ví dụ 22520001).<br>2. Mở chi tiết sách trên WPF (kiểm tra CanReview) và thử gửi POST /api/books/{id}/reviews với Rating = 5, Comment = "Sách hay". | BookDetailDto.CanReview = false; trên WPF ẩn/khóa biểu mẫu và hiện lý do BR-10. Gọi thẳng API POST trả HTTP 409 Conflict với Code = "REVIEW_NOT_ALLOWED". | None | Pass |  | BR-10, UC-09 (#14, #31), PR-52. |  |  |
| REV_07 | Độc giả đang mượn sách (chưa trả) gửi đánh giá vẫn bị từ chối | 1. Lập phiếu mượn "Nhà giả kim" cho Reader (status = Borrowed, chưa trả).<br>2. Reader gọi POST /api/books/{id}/reviews với Rating = 5, Comment = "Đang đọc". | HTTP 409 Conflict với Code = "REVIEW_NOT_ALLOWED" (chỉ cho phép sau khi trả thành công). | None | Pass |  | BR-10 (#31), BookReviewEndpointsTests. |  |  |
| REV_08 | Độc giả đã mượn và trả thành công sách gửi đánh giá 1–5 sao và cập nhật điểm trung bình | 1. Thực hiện trả phiếu mượn "Nhà giả kim" của Reader tại quầy.<br>2. Reader mở lại Chi tiết sách WPF → chọn 5 sao, nhập "Nội dung rất ý nghĩa" → Gửi đánh giá (POST /api/books/{id}/reviews).<br>3. Đối chiếu RatingAverage và CanReview trên GET /api/books/{id}. | POST trả HTTP 201 Created kèm ReviewDto. Book.RatingAverage cập nhật bằng AVG(rating) làm tròn 2 chữ số; CanReview đổi từ true sang false; danh sách đánh giá hiện mục mới ở trên cùng. | REV_07 | Pass |  | UC-09, BR-10, BR-24 (#31), PR-52. |  |  |
| REV_09 | Độc giả gửi đánh giá lần thứ 2 cho cùng một đầu sách bị chặn (1 đánh giá/độc giả/sách) | 1. Sau REV_08, dùng cùng tài khoản Reader gọi tiếp POST /api/books/{id}/reviews cho "Nhà giả kim". | HTTP 409 Conflict với Code = "REVIEW_NOT_ALLOWED". Bảng reviews vẫn chỉ giữ duy nhất 1 dòng của (UserId, BookId). | REV_08 | Pass |  | BR-10, uq_reviews_user_book (#31), PR-52. |  |  |
| REV_10 | Kiểm tra tính lại điểm trung bình chính xác qua nhiều độc giả đánh giá | 1. Cho Độc giả thứ 2 mượn rồi trả "Nhà giả kim".<br>2. Độc giả thứ 2 gửi đánh giá 2 sao trên "Nhà giả kim" (trước đó có 1 đánh giá 5 sao).<br>3. Kiểm tra RatingAverage trên WPF và DB. | Điểm trung bình hiển thị 3.5 / 5 (AVG(5, 2) = 3.50), danh sách hiển thị đánh giá mới nhất trước. | REV_08 | Pass |  | BR-24 (#30, #31), PR-52 manual check. |  |  |
| REV_11 | Validation đánh giá: Rating ngoài khoảng 1..5 (0 hoặc 6) | 1. Gửi POST /api/books/{id}/reviews với Rating = 0 và Rating = 6, Comment = "Test". | HTTP 400 Bad Request với FieldErrors.Rating. | None | Pass |  | BR-24, BR-45 (#31). |  |  |
| REV_12 | Validation đánh giá: Comment rỗng / chỉ khoảng trắng hoặc vượt quá 1.000 ký tự | 1. Gửi POST /api/books/{id}/reviews với Rating = 4, Comment = "   ".<br>2. Gửi Comment dài 1.001 ký tự. | Đều trả HTTP 400 Bad Request với FieldErrors.Comment (BR-24 yêu cầu nhận xét bắt buộc 1..1000 ký tự). | None | Pass |  | UC-09 [E2], BR-24, BR-45 (#31). |  |  |
| REV_13 | Phân quyền & xử lý sách không tồn tại / ngừng lưu hành ở endpoint Reviews | 1. Librarian gọi POST /api/books/{id}/reviews.<br>2. Reader gọi GET /api/books/999999/reviews và GET cho sách có IsActive = false. | Librarian POST bị HTTP 403 Forbidden. Reader GET sách không tồn tại hoặc IsActive = false bị HTTP 404 Not Found. | None | Pass |  | BR-32, BR-21, BR-43 (#30, #31). |  |  |

## Module5

| Module Code | Module5 (Reservations) |  |  |  |  |  |  |  | Pass |
|---|---|---|---|---|---|---|---|---|---|
| Test requirement | Kiểm tra luồng đặt giữ online và xử lý đơn đặt giữ tại quầy (UC-06, UC-07, UC-16, #21–#26) |  |  |  |  |  |  |  | Fail |
| Tester | Group 17 |  |  |  |  |  |  |  | Untested |
| Pass | Fail | Untested | N/A | Number of Test cases |  |  |  |  | N/A |
| 13 | 0 | 0 | 0 | 13 |  |  |  |  |  |
| | | | | | | | | | |
| ID | Test Case Description | Test Case Procedure | Expected Output | Inter-test case Dependence | Result | Test date | Note |  |  |
|  | FUNCTION |  |  |  |  |  |  |  |  |
|  | FUNCTION 1: Reader Create Reservation (UC-06, #21) |  |  |  |  |  |  |  |  |
| RES_01 | Độc giả A đặt giữ sách khả dụng thành công, giữ 1 bản sao và đẩy email outbox | 1. Đăng nhập Reader A (22520001), mở chi tiết "AI: A Modern Approach" (Available = 2) → bấm Đặt giữ (POST /api/reservations).<br>2. Kiểm tra tồn kho sách và bảng email_outbox / Mailpit. | HTTP 201 Created. Sinh mã RS-xxxx, Status = Pending, ExpirationDate = ReservedAt + 72h; bản sao chuyển Reserved và AvailableCopies giảm còn 1; tạo thông báo & xếp email xác nhận đặt giữ. | None | Pass |  | UC-06, BR-04, BR-09, BR-11, BR-15 (#21), M2-01. |  |  |
| RES_02 | Độc giả A đặt giữ trùng đầu sách đã có đơn Pending/Confirmed | 1. Xem lại chi tiết "AI: A Modern Approach" bằng Độc giả A trên WPF.<br>2. Thử gọi thẳng POST /api/reservations cho cùng đầu sách đó. | WPF khóa nút và hiển thị "Đã đặt giữ". Gọi thẳng API trả HTTP 409 Conflict với Code = "DUPLICATE_RESERVATION"; AvailableCopies giữ nguyên là 1. | RES_01 | Pass |  | AC-10 (#21), M2-02. |  |  |
| RES_03 | Độc giả B đặt giữ bản sao cuối cùng, sau đó độc giả thứ 3 đặt giữ khi hết sách | 1. Độc giả B (22520002) đặt giữ "AI: A Modern Approach" (còn 1 bản).<br>2. Độc giả khác (22520010) xem chi tiết và gọi POST /api/reservations cho cùng sách. | Độc giả B nhận 201 Created, AvailableCopies = 0 ("Hết sách"). Độc giả thứ 3 thấy nút bị khóa hoặc API trả 409 BOOK_UNAVAILABLE; AvailableCopies không âm. | RES_01 | Pass |  | AC-04, BR-09 (#21), M2-03, M2-04. |  |  |
| RES_04 | Độc giả đang nợ phạt hoặc có phiếu quá hạn đặt giữ sách bị từ chối | 1. Tạo trạng thái độc giả có khoản phạt Unpaid (hoặc phiếu quá hạn).<br>2. Độc giả đó gọi POST /api/reservations cho một sách còn khả dụng. | HTTP 409 Conflict với Code = "READER_HAS_UNPAID_FINES" (hoặc mã vi phạm điều kiện mượn/giữ tương ứng), không giữ bản sao. | None | Pass |  | AC-03, BR-07 (#21). |  |  |
| RES_05 | Đặt giữ sách không tồn tại hoặc sách đã ngừng lưu hành (IsActive=false) | 1. Reader gọi POST /api/reservations với BookId = 999999 hoặc BookId có IsActive = false. | HTTP 404 Not Found. | None | Pass |  | BR-21, BR-43 (#21). |  |  |
|  | FUNCTION 2: View My Reservations & Cancel (UC-07, #22–#23) |  |  |  |  |  |  |  |  |
| RES_06 | Độc giả xem danh sách đơn đặt giữ của riêng mình (cô lập người dùng) | 1. Đăng nhập Độc giả A → mở "Đơn giữ của tôi" (GET /api/reservations/mine). | HTTP 200 OK. Chỉ trả đơn của Độc giả A (kèm thời gian còn lại và trạng thái), không lẫn đơn của Độc giả B. | RES_03 | Pass |  | UC-07, NFR-06 (#22), M2-05. |  |  |
| RES_07 | Độc giả B hủy đơn đặt giữ Pending/Confirmed và hoàn trả tồn kho | 1. Độc giả B bấm Hủy đơn trên "AI: A Modern Approach" (DELETE /api/reservations/{idB}/cancel).<br>2. Kiểm tra trạng thái đơn, trạng thái bản sao và AvailableCopies. | HTTP 200 OK. Đơn chuyển thành Cancelled, bản sao chuyển từ Reserved về Available, AvailableCopies tăng +1 (từ 0 lên 1). | RES_03 | Pass |  | UC-07, BR-04, BR-09 (#23), M2-06. |  |  |
| RES_08 | Độc giả B cố gắng hủy đơn đặt giữ của Độc giả A | 1. Dùng JWT Độc giả B gọi DELETE /api/reservations/{idA}/cancel. | HTTP 403 Forbidden. Đơn của Độc giả A không bị thay đổi. | RES_01 | Pass |  | BR-32, D-10 (#23). |  |  |
| RES_09 | Hủy lại đơn đã chuyển sang Cancelled / Rejected / Completed / Expired | 1. Gọi lại DELETE /api/reservations/{idB}/cancel cho đơn đã hủy ở RES_07. | HTTP 409 Conflict với Code = "RESERVATION_NOT_ACTIONABLE". Không cộng trùng AvailableCopies. | RES_07 | Pass |  | AC-04, CONTRACT_MAPPING #23. |  |  |
|  | FUNCTION 3: Librarian Reservation Queue (UC-16, #24–#26) |  |  |  |  |  |  |  |  |
| RES_10 | Thủ thư xem hàng đợi đặt giữ và lọc theo Status (Reader bị chặn 403) | 1. Thủ thư gọi GET /api/reservations?status=Pending.<br>2. Reader gọi GET /api/reservations. | Thủ thư nhận HTTP 200 OK sắp xếp mới nhất trước. Reader nhận HTTP 403 Forbidden. | RES_01 | Pass |  | UC-16, BR-32 (#24). |  |  |
| RES_11 | Thủ thư xác nhận đơn đặt giữ Pending → Confirmed và thông báo cho Độc giả | 1. Thủ thư chọn đơn của Độc giả A trên màn Đặt giữ → bấm Xác nhận (PUT /api/reservations/{idA}/confirm).<br>2. Kiểm tra lại đơn trên tài khoản Độc giả A. | HTTP 200 OK. Đơn chuyển thành Confirmed (giữ nguyên bản sao Reserved), tạo thông báo in-app cho Độc giả A. | RES_01 | Pass |  | UC-16, BR-14, BR-25 (#25), M2-07. |  |  |
| RES_12 | Thủ thư từ chối đơn đặt giữ Pending → Rejected, hoàn tồn kho và thông báo Độc giả | 1. Độc giả B đặt giữ "Design Patterns" (Available = 2 → 1).<br>2. Thủ thư bấm Từ chối đơn đó (PUT /api/reservations/{id}/reject). | HTTP 200 OK. Đơn chuyển Rejected, bản sao trả về Available và AvailableCopies quay về 2; Độc giả B nhận thông báo bị từ chối. | None | Pass |  | UC-16, BR-09, BR-14 (#26), M2-08. |  |  |
| RES_13 | Thủ thư xác nhận/từ chối lại đơn đã kết thúc (Rejected/Cancelled/Completed) | 1. Gọi PUT /api/reservations/{id}/confirm trên đơn đã từ chối ở RES_12. | HTTP 409 Conflict với Code = "RESERVATION_NOT_ACTIONABLE". Tồn kho giữ nguyên. | RES_12 | Pass |  | CONTRACT_MAPPING §5 (#25), M2-09. |  |  |

## Module6

| Module Code | Module6 (Loans, Returns, Renewal & Fines) |  |  |  |  |  |  |  | Pass |
|---|---|---|---|---|---|---|---|---|---|
| Test requirement | Kiểm tra quy trình mượn trả, gia hạn và thu phạt tại quầy & online (UC-10, UC-11, UC-12, UC-19, #32–#38, #54–#55) |  |  |  |  |  |  |  | Fail |
| Tester | Group 17 |  |  |  |  |  |  |  | Untested |
| Pass | Fail | Untested | N/A | Number of Test cases |  |  |  |  | N/A |
| 19 | 0 | 0 | 0 | 19 |  |  |  |  |  |
| | | | | | | | | | |
| ID | Test Case Description | Test Case Procedure | Expected Output | Inter-test case Dependence | Result | Test date | Note |  |  |
|  | FUNCTION |  |  |  |  |  |  |  |  |
|  | FUNCTION 1: Borrow Eligibility & Counter Checkout (UC-10, #32–#33) |  |  |  |  |  |  |  |  |
| LOAN_01 | Thủ thư kiểm tra điều kiện mượn của độc giả hợp lệ (22520001) | 1. Mở Quầy mượn trên WPF → nhập mã thẻ "22520001" → Kiểm tra thẻ (GET /api/readers/22520001/eligibility). | HTTP 200 OK. Trả ReaderEligibilityDto: IsEligible = true, ActiveLoans = 0, MaxLoans = 5, UnpaidFineTotal = 0. | None | Pass |  | UC-10, BR-07, D-04 (#32), M3-01. |  |  |
| LOAN_02 | Kiểm tra điều kiện mượn của tài khoản bị khóa (22520003) và mã thẻ không tồn tại | 1. Kiểm tra thẻ "22520003" trên Quầy mượn (GET /api/readers/22520003/eligibility).<br>2. Kiểm tra thẻ không tồn tại "99999999". | Thẻ bị khóa trả HTTP 409 Conflict với Code = "ACCOUNT_LOCKED". Thẻ không tồn tại trả HTTP 404 Not Found. Mã trống > 20 ký tự trả 400. | None | Pass |  | BR-07, BR-29 (#32), M3-02. |  |  |
| LOAN_03 | Thủ thư kiểm tra thẻ độc giả đang có nợ phạt — hiển thị nút Thu tiền mặt và ẩn số 0/5 giả trên WPF | 1. Cho Độc giả A có khoản phạt Unpaid (sau LOAN_09).<br>2. Trên Quầy mượn WPF, nhập "22520001" → Kiểm tra thẻ. | API #32 trả HTTP 409 READER_HAS_UNPAID_FINES; ApiLoanService gọi #54 lấy UnpaidFines. WPF hiển thị thẻ độc giả, tổng nợ, nút "Thu tiền mặt", và hiện "—" cho số đang mượn (không hiện "0 / 5" giả). | None | Pass |  | D-04, BR-07, BR-16 (#32, #54), PR-47, PR-50, M3-13. |  |  |
| LOAN_04 | Lập phiếu mượn tại quầy cho nhiều bản sao cùng lúc thành công | 1. Trên Quầy mượn (thẻ 22520001), quét "LB-B002-1" (Clean Architecture) và "LB-B009-1" (Design Patterns) → Xác nhận mượn (POST /api/loans). | HTTP 201 Created. Sinh phiếu mã TX-xxxx cho mỗi bản sao với DueDate = hôm nay + 14 ngày; bản sao chuyển Borrowed, AvailableCopies giảm 1 tương ứng, ghi Audit. | LOAN_01 | Pass |  | UC-10, BR-02, BR-09, BR-38 (#33), M3-03. |  |  |
| LOAN_05 | Lập phiếu mượn từ bản sao đang được giữ (Confirmed) cho đúng độc giả — hoàn tất đơn và không trừ tồn lần 2 | 1. Lấy barcode bản sao đang ở trạng thái Reserved từ đơn Confirmed của Độc giả A (vd "AI: A Modern Approach").<br>2. Quầy mượn thẻ 22520001 quét barcode đó → Xác nhận mượn. | HTTP 201 Created. Đơn đặt giữ chuyển từ Confirmed → Completed; bản sao chuyển từ Reserved → Borrowed; AvailableCopies KHÔNG bị trừ thêm lần 2. | None | Pass |  | BR-09, BR-13, D-03 (#33), M3-04. |  |  |
| LOAN_06 | Quét bản sao đang được người khác mượn hoặc lập phiếu khi vượt hạn mức MaxBooks | 1. Với thẻ 22520002, quét "LB-B002-1" đang ở trạng thái Borrowed → gửi POST /api/loans.<br>2. Đặt MaxBooks = 2, cho 22520002 mượn giỏ gồm 3 bản sao khác đầu sách ("LB-B005-1", "LB-B009-1", "LB-B012-1"). | Case 1 trả HTTP 409 COPY_NOT_AVAILABLE. Case 2 trả HTTP 409 LOAN_LIMIT_EXCEEDED; cả giao dịch rollback hoàn toàn (không mượn lọt bản nào). | LOAN_04 | Pass |  | BR-01, BR-38, AC-03 (#33), M3-05, M5-05. |  |  |
|  | FUNCTION 2: Counter Return & Fine Calculation (UC-11, #34–#35) |  |  |  |  |  |  |  |  |
| LOAN_07 | Xem trước thông tin trả sách theo mã vạch bản sao và trả đúng hạn tình trạng Tốt | 1. Trên Quầy trả WPF, quét "LB-B009-1" (GET /api/loans/by-barcode/LB-B009-1).<br>2. Chọn tình trạng Good → Xác nhận trả sách (POST /api/loans/{id}/return). | Preview hiện đúng độc giả, hạn trả, OverdueDays = 0, phạt 0 ₫. Trả thành công (200 OK): phiếu chuyển Returned, bản sao chuyển Available, AvailableCopies của Design Patterns tăng +1 về 2. | LOAN_04 | Pass |  | UC-11, AC-08, BR-09 (#34, #35), M3-08. |  |  |
| LOAN_08 | Trả sách trễ đúng 1 ngày lịch (kiểm tra biên ngày lịch UTC+7 theo AC-08) | 1. Đẩy DueDate của phiếu đang mở lùi lại đúng 1 ngày lịch Việt Nam (UTC+7).<br>2. Quét barcode trên Quầy trả và xác nhận trả Good. | OverdueDays = 1; phát sinh khoản phạt quá hạn = 1 × 5.000 ₫ = 5.000 ₫ (trả trong chính ngày DueDate thì phạt = 0 ₫). | None | Pass |  | AC-08, BR-05, BR-17 (#34, #35). |  |  |
| LOAN_09 | Trả sách trễ 3 ngày với tình trạng Hỏng (Damaged) và KHÔNG thu tiền mặt ngay | 1. Đẩy phiếu "LB-B002-1" (Clean Architecture, giá 380.000 ₫) quá hạn 3 ngày lịch.<br>2. Quét "LB-B002-1", chọn tình trạng Damaged, bỏ tích CashCollected → Xác nhận trả. | HTTP 200 OK. Tạo 2 khoản phạt Unpaid: quá hạn 15.000 ₫ (3 × 5.000) + đền bù 400.000 ₫ (380.000 + 20.000) = tổng 415.000 ₫. Bản sao chuyển Withdrawn, AvailableCopies KHÔNG cộng lại. | LOAN_04 | Pass |  | AC-06, BR-05, BR-06, BR-16, BR-18 (#34, #35), M3-09, M3-10. |  |  |
| LOAN_10 | Trả sách Mất (Lost) có thu tiền mặt ngay tại quầy (CashCollected = true) | 1. Mượn 1 bản sách mới rồi gọi POST /api/loans/{id}/return với Condition = Lost, CashCollected = true. | HTTP 200 OK. Bản sao chuyển Withdrawn; khoản phạt đền bù (100% giá + 20.000 ₫) tạo thẳng ở trạng thái Paid kèm PaidAt, CollectedBy và Audit "Thu phạt". | None | Pass |  | BR-06, BR-16, BR-18, BR-36 (#35). |  |  |
| LOAN_11 | Trả lại một phiếu đã trả trước đó hoặc quét barcode không có phiếu đang mở | 1. Gọi POST /api/loans/{returnedLoanId}/return cho phiếu đã trả ở LOAN_07.<br>2. Gọi GET /api/loans/by-barcode/LB-B009-1 khi bản sao đã trả về kho. | Case 1 trả HTTP 409 Conflict với Code = "LOAN_ALREADY_RETURNED". Case 2 trả HTTP 404 Not Found. | LOAN_07 | Pass |  | CONTRACT_MAPPING #34, #35. |  |  |
|  | FUNCTION 3: Reader Loans, Overdue Preview & Renewal (UC-12, UC-19, #36–#37) |  |  |  |  |  |  |  |  |
| LOAN_12 | Độc giả xem danh sách sách đang mượn & lịch sử (cô lập theo JWT, lọc OnlyActive) | 1. Độc giả A mở màn "Sách của tôi" WPF (gọi GET /api/loans/mine?onlyActive=true và false). | HTTP 200 OK. Chỉ trả phiếu của Độc giả A; phiếu Overdue chưa trả hiển thị OverdueDays & FineAmount tạm tính đúng nhưng bảng fines chưa có bản ghi. | LOAN_04 | Pass |  | UC-19, AC-12, NFR-06 (#36), M3-06. |  |  |
| LOAN_13 | Độc giả gia hạn phiếu mượn hợp lệ lần 1 và kiểm tra chặn gia hạn lần 2 | 1. Độc giả A không có nợ phạt & chưa quá hạn gọi POST /api/loans/{loanId}/renew (lần 1).<br>2. Bấm Gia hạn lần thứ 2 cho chính phiếu đó. | Lần 1 trả 200 OK: DueDate tăng thêm +7 ngày, RenewCount = 1, CanRenew = false. Lần 2 trả 409 RENEWAL_LIMIT_REACHED. | None | Pass |  | UC-12, BR-03 (#37), M3-07, M5-03. |  |  |
| LOAN_14 | Chặn gia hạn khi phiếu đã quá hạn, độc giả đang nợ phạt hoặc sách có người đặt giữ | 1. Thử gia hạn phiếu đang quá hạn.<br>2. Thử gia hạn phiếu còn hạn khi độc giả đang nợ phạt Unpaid (như M3-12).<br>3. Thử gia hạn phiếu còn hạn của đầu sách đang có đơn đặt giữ hợp lệ của độc giả khác. | Lần lượt trả HTTP 409 Conflict với Code: "LOAN_OVERDUE", "READER_HAS_UNPAID_FINES", "BOOK_RESERVED_BY_OTHERS". WPF khóa nút Gia hạn kèm tooltip giải thích. | LOAN_09 | Pass |  | BR-03, BR-17 (#37), M3-12. |  |  |
| LOAN_15 | Độc giả gia hạn phiếu thuộc sở hữu của độc giả khác | 1. Dùng JWT Độc giả B gọi POST /api/loans/{loanIdOfReaderA}/renew. | HTTP 403 Forbidden. Phiếu của Độc giả A không đổi. | None | Pass |  | BR-32 (#37). |  |  |
|  | FUNCTION 4: Fines View & Counter Collection (#38, #54, #55) |  |  |  |  |  |  |  |  |
| LOAN_16 | Độc giả xem chi tiết từng khoản phạt trong tab Khoản phạt (tách quá hạn & đền bù) | 1. Sau LOAN_09 (trả trễ 3 ngày + hỏng), Độc giả A mở tab "Khoản phạt" trên màn Sách của tôi (GET /api/fines/mine). | HTTP 200 OK. Hiển thị tách biệt 2 dòng Unpaid: 1 khoản phạt quá hạn 15.000 ₫ và 1 khoản đền bù 400.000 ₫ kèm mã phiếu TX-xxxx. | LOAN_09 | Pass |  | UC-19, PR-47 (#38), M3-11. |  |  |
| LOAN_17 | Thủ thư tra cứu khoản phạt theo UserCode và Status (Reader bị chặn 403) | 1. Thủ thư gọi GET /api/fines?userCode=22520001&status=Unpaid.<br>2. Reader gọi GET /api/fines. | Thủ thư nhận 200 OK gồm 2 khoản Unpaid của 22520001. Reader nhận 403 Forbidden. | LOAN_09 | Pass |  | BE-306, BR-32, D-01 (#54). |  |  |
| LOAN_18 | Thủ thư thu đủ nợ phạt tại quầy, ghi Audit và mở khóa lại quyền mượn/gia hạn cho Độc giả | 1. Trên Quầy mượn thẻ 22520001, bấm "Thu tiền mặt" (PUT /api/fines/{id}/collect cho từng khoản Unpaid).<br>2. Kiểm tra lại thẻ 22520001, gọi gia hạn phiếu còn hạn của 22520001, và thử gọi collect lại cùng fineId. | PUT trả 200 OK, FineStatus đổi Unpaid → Paid, ghi CollectedBy + Audit "Thu phạt". Kiểm tra lại thẻ báo nợ 0 ₫, Độc giả A gia hạn lại được. Thu trùng trả 409 FINE_ALREADY_PAID. | LOAN_16 | Pass |  | BE-306, BR-16, BR-36, D-01 (#55), M5-01, M5-02, M5-03. |  |  |
| LOAN_19 | Thu khoản phạt không tồn tại hoặc Reader tự gọi API thu phạt | 1. Thủ thư gọi PUT /api/fines/999999/collect.<br>2. Reader gọi PUT /api/fines/{id}/collect. | Case 1 trả HTTP 404 Not Found. Case 2 trả HTTP 403 Forbidden. | None | Pass |  | BR-32, BR-43 (#55). |  |  |

## Module7

| Module Code | Module7 (Dashboard, Reports & Notifications) |  |  |  |  |  |  |  | Pass |
|---|---|---|---|---|---|---|---|---|---|
| Test requirement | Kiểm tra Dashboard theo vai trò, Báo cáo thống kê và Hệ thống thông báo in-app (UC-14, UC-17, #39–#41, #46–#48) |  |  |  |  |  |  |  | Fail |
| Tester | Group 17 |  |  |  |  |  |  |  | Untested |
| Pass | Fail | Untested | N/A | Number of Test cases |  |  |  |  | N/A |
| 10 | 0 | 0 | 1 | 11 |  |  |  |  |  |
| | | | | | | | | | |
| ID | Test Case Description | Test Case Procedure | Expected Output | Inter-test case Dependence | Result | Test date | Note |  |  |
|  | FUNCTION |  |  |  |  |  |  |  |  |
|  | FUNCTION 1: Role-Based Dashboard (UC-14, #39) |  |  |  |  |  |  |  |  |
| RPT_01 | Lấy Dashboard theo đúng vai trò trong JWT (Reader / Librarian / Admin) | 1. Lần lượt gọi GET /api/dashboard bằng JWT Reader, Librarian và Admin.<br>2. Đối chiếu các KPI, "Sách sắp hết" và "Sách nổi bật/mới" trên 3 dashboard WPF. | HTTP 200 OK. Mỗi vai trò chỉ nhận duy nhất nhánh DTO của mình (Reader nhận BorrowingCount/MaxLoans/FeaturedBooks; Librarian nhận chỉ số quầy/LowStock; Admin nhận xu hướng & tổng quan, 2 nhánh còn lại null). | None | Pass |  | UC-14, BE-307 (#39), PR-36, PR-45, PR-46. |  |  |
|  | FUNCTION 2: Summary Reports & Export (UC-14, #40–#41) |  |  |  |  |  |  |  |  |
| RPT_02 | Xem báo cáo tóm tắt theo các kỳ Last3Months, Last6Months, ThisYear | 1. Đăng nhập Admin hoặc Thủ thư, mở màn Báo cáo WPF → lần lượt đổi bộ lọc kỳ sang 3 tháng gần nhất, 6 tháng gần nhất, Năm nay (GET /api/reports/summary?range=...). | HTTP 200 OK. Trả đúng 3 KpiDto (Borrows, OverdueBooks, FineRevenue từ khoản Paid so với kỳ liền trước), BorrowReturnTrend, TopBooks (tối đa 5), OverdueLoans và FineRevenueTrend. | None | Pass |  | UC-14, BE-307, D-14 (#40), ReportSummaryEndpointsTests. |  |  |
| RPT_03 | Báo cáo trong kỳ không có dữ liệu và phân quyền Reader gọi Reports API | 1. Gọi GET /api/reports/summary trên dữ liệu kỳ rỗng.<br>2. Dùng JWT Reader gọi GET /api/reports/summary?range=Last3Months. | Kỳ rỗng trả HTTP 200 OK với KPI Current = 0 và 4 danh sách rỗng (UC-14 [E1]). Reader gọi trả HTTP 403 Forbidden. | None | Pass |  | UC-14 [E1], BR-32 (#40). |  |  |
| RPT_04 | Xuất báo cáo định dạng PDF / Excel từ server — GET /api/reports/export | 1. Thủ thư hoặc Admin gọi GET /api/reports/export?format=Pdf&range=Last6Months&includeCharts=true... | Trả file tải xuống PDF/Excel theo 4 cờ Include* và ghi Audit Export (hiện WPF dùng CsvReportExportService phía client). | RPT_02 | N/A |  | BE-308, FR-RPT-05 (#41). Chưa triển khai (backlog Could). |  |  |
|  | FUNCTION 3: In-App Notifications (UC-17, #46–#48) |  |  |  |  |  |  |  |  |
| NTF_01 | Tải danh sách thông báo của người dùng đang đăng nhập (mới nhất trước, cô lập người dùng) | 1. Thực hiện thao tác sinh thông báo cho Độc giả A (vd xác nhận đơn đặt giữ hoặc khóa tài khoản báo Admin).<br>2. Mở chuông thông báo trên WPF hoặc gọi GET /api/notifications bằng JWT Độc giả A.<br>3. Gọi GET /api/notifications bằng JWT Độc giả B. | HTTP 200 OK. Trả NotificationListDto sắp xếp mới nhất trước kèm UnreadCount chính xác; Độc giả B không thấy thông báo của Độc giả A. | None | Pass |  | UC-17, BE-111, FR-NTF-01 (#46), PR-51. |  |  |
| NTF_02 | Lọc thông báo chưa đọc (UnreadOnly=true) nhưng vẫn giữ đúng tổng UnreadCount | 1. Khi user có cả thông báo đã đọc và chưa đọc, chọn tab/lọc "Chưa đọc" (GET /api/notifications?unreadOnly=true). | HTTP 200 OK. Items chỉ chứa thông báo IsRead = false; UnreadCount vẫn phản ánh đúng tổng số thông báo chưa đọc của user. | NTF_01 | Pass |  | FR-NTF-02 (#46), NotificationEndpointsTests. |  |  |
| NTF_03 | Đánh dấu đã đọc một thông báo, tính idempotent và điều hướng tới màn hình đích | 1. Trên Ngăn thông báo WPF, bấm vào 1 thông báo chưa đọc có TargetScreen/TargetTab (hoặc gọi PUT /api/notifications/{id}/read).<br>2. Gọi lại PUT /api/notifications/{id}/read lần thứ 2. | Cả 2 lần trả HTTP 200 OK (idempotent). UnreadCount giảm 1 ở lần đầu và không đổi ở lần 2; WPF điều hướng tới đúng màn/tab tương ứng. | NTF_01 | Pass |  | FR-NTF-02, D-17 (#47), PR-51. |  |  |
| NTF_04 | Đánh dấu đã đọc thông báo không tồn tại hoặc thuộc sở hữu của người dùng khác | 1. Dùng JWT Độc giả B gọi PUT /api/notifications/{idOfReaderA}/read.<br>2. Gọi PUT /api/notifications/999999/read. | Cả 2 trường hợp đều trả HTTP 404 Not Found; thông báo của Độc giả A vẫn giữ nguyên IsRead = false. | NTF_01 | Pass |  | BR-32, BR-43 (#47), NotificationEndpointsTests. |  |  |
| NTF_05 | Đánh dấu "Đọc tất cả" thông báo của chính mình (không ảnh hưởng người khác) | 1. Bấm nút "Đọc tất cả" trên Ngăn thông báo WPF (PUT /api/notifications/read-all).<br>2. Kiểm tra lại GET /api/notifications của chính mình và của tài khoản khác. | HTTP 200 OK (idempotent khi gọi lại). Toàn bộ thông báo của user hiện tại có IsRead = true, UnreadCount = 0; thông báo của user khác không đổi. | NTF_01 | Pass |  | FR-NTF-02 (#48), PR-51. |  |  |
| NTF_06 | Kiểm tra WPF không gọi GET /api/notifications gây lỗi 401 khi ở màn Đăng nhập và xử lý mất kết nối / thử lại | 1. Mở app WPF khi chưa đăng nhập (bật UseNotifications = true), quan sát log API.<br>2. Đăng nhập thành công, tạm tắt API, mở Ngăn thông báo → bật lại API → bấm "Thử lại". | Lúc chưa đăng nhập không bắn request 401. Lúc mất kết nối hiện trạng thái lỗi + nút Thử lại trong ngăn thông báo; bật API và bấm Thử lại nạp thành công. | None | Pass |  | BR-41, ApiNotificationServiceTests, PR-51. |  |  |
| NTF_07 | Validation phân trang ở GET /api/notifications (Page=0, PageSize=101) | 1. Gửi GET /api/notifications?page=0 và GET /api/notifications?pageSize=101. | HTTP 400 Bad Request với FieldErrors.Page / FieldErrors.PageSize. | None | Pass |  | BR-45 (#46), NotificationEndpointsTests. |  |  |

## Module8

| Module Code | Module8 (System Config, SMTP & Audit Log) |  |  |  |  |  |  |  | Pass |
|---|---|---|---|---|---|---|---|---|---|
| Test requirement | Kiểm tra cấu hình tham số hệ thống, SMTP và Nhật ký kiểm toán Audit Log (UC-15, #42–#45, BR-35, BR-36, NFR-05) |  |  |  |  |  |  |  | Fail |
| Tester | Group 17 |  |  |  |  |  |  |  | Untested |
| Pass | Fail | Untested | N/A | Number of Test cases |  |  |  |  | N/A |
| 8 | 0 | 0 | 0 | 8 |  |  |  |  |  |
| | | | | | | | | | |
| ID | Test Case Description | Test Case Procedure | Expected Output | Inter-test case Dependence | Result | Test date | Note |  |  |
|  | FUNCTION |  |  |  |  |  |  |  |  |
|  | FUNCTION 1: System Config Read & Write (UC-15, #42–#43) |  |  |  |  |  |  |  |  |
| CFG_01 | Admin đọc cấu hình hệ thống hiện tại và xác nhận không lộ App Password | 1. Đăng nhập Admin → mở màn Cấu hình WPF (hoặc GET /api/admin/config). | HTTP 200 OK. Trả Business (5/14/5000/72 hoặc giá trị đã lưu) và Smtp; DTO chỉ có IsAppPasswordSet (bool), tuyệt đối không trả AppPassword; nếu đã đặt thì ô WPF hiện "********". | None | Pass |  | UC-15, NFR-05 (#42), M5-06. |  |  |
| CFG_02 | Thay đổi tham số nghiệp vụ (MaxBooks: 5 → 2) có hiệu lực ngay cho giao dịch mới, không hồi tố | 1. Admin sửa MaxBooks từ 5 thành 2 → Lưu (PUT /api/admin/config).<br>2. Không khởi động lại API, kiểm tra lại khả năng mượn 3 cuốn của độc giả 22520002 (các phiếu đã mượn trước đó vẫn giữ DueDate cũ).<br>3. Sau khi test xong đổi lại MaxBooks = 5. | PUT trả 200 OK, ghi Audit "Đổi cấu hình" ({before, after}). Giao dịch mới áp dụng ngay hạn mức 2 cuốn (BR-35/AC-07); giao dịch cũ không bị hồi tố. | CFG_01 | Pass |  | AC-07, BR-35, BR-36 (#43), M5-04, M5-05. |  |  |
| CFG_03 | Validation tham số nghiệp vụ & payload rỗng ở PUT /api/admin/config | 1. Gửi PUT /api/admin/config với Business = null, Smtp = null.<br>2. Lần lượt gửi MaxBooks = 0, MaxBooks = 51, LoanDays = 0, ReserveHours = 169, FineRate = 0. | Đều trả HTTP 400 Bad Request kèm FieldErrors tương ứng (MaxBooks 1..50, LoanDays 1..90, ReserveHours 1..168, FineRate > 0). | None | Pass |  | BR-45, CONTRACT_MAPPING #43. |  |  |
| CFG_04 | Lưu App Password SMTP mã hóa AES-GCM, giữ nguyên khi để trống và xóa khi ClearAppPassword=true | 1. Gửi PUT Smtp với AppPassword = "secret-app-pw" → kiểm tra DB system_configs và Audit Log.<br>2. Gửi PUT Smtp đổi Port nhưng giữ nguyên "********" / null → kiểm tra IsAppPasswordSet.<br>3. Thử gửi đồng thời ClearAppPassword = true và AppPassword = "abc"; sau đó gửi đúng ClearAppPassword = true, AppPassword = null. | Bước 1 mã hóa AES-GCM lưu vào SmtpPasswordEncrypted, không ghi mật khẩu vào Audit. Bước 2 giữ nguyên mật khẩu cũ. Bước 3 gửi đồng thời trả 400; xóa riêng trả 200 và IsAppPasswordSet = false. | None | Pass |  | NFR-05, D-19, Contracts v2.2.0 (#43), PR-47, M5-06. |  |  |
|  | FUNCTION 2: SMTP Test Email (UC-15, #44) |  |  |  |  |  |  |  |  |
| CFG_05 | Cấu hình SMTP trỏ tới Mailpit (localhost:1025) và gửi email thử thành công | 1. Lưu cấu hình SMTP: Server = "localhost", Port = 1025, SenderEmail = "admin@gmail.com", EnableSsl = false, xóa hoặc nhập AppPassword.<br>2. Bấm "Gửi email thử" (POST /api/admin/config/smtp-test không body).<br>3. Kiểm tra Mailpit tại http://localhost:8025 và Audit Log. | HTTP 200 OK. Mailpit nhận được email gửi tới email của Admin đang đăng nhập bằng cấu hình đã lưu; ghi Audit "Gửi email thử". | CFG_04 | Pass |  | UC-15, D-15 (#44), M5-06. |  |  |
| CFG_06 | Gửi email thử khi SMTP chưa cấu hình hoặc sai máy chủ/cổng trả 502 SMTP_TEST_FAILED | 1. Lưu SMTP Server = "localhost", Port = 59999 (cổng không tồn tại).<br>2. Gọi POST /api/admin/config/smtp-test.<br>3. Kiểm tra phản hồi và Audit Log (sau đó khôi phục cổng 1025). | HTTP 502 Bad Gateway với Code = "SMTP_TEST_FAILED" kèm thông báo lý do; ghi Audit "Gửi email thử" trạng thái thất bại. | None | Pass |  | CONTRACT_MAPPING #44, PR-29. |  |  |
|  | FUNCTION 3: Read-Only Audit Log (UC-15, #45) |  |  |  |  |  |  |  |  |
| CFG_07 | Admin xem nhật ký Audit Log (mới nhất trước, đủ các hành động nghiệp vụ, lọc trên WPF) | 1. Sau khi chạy các luồng tạo/khóa user, đổi cấu hình, nhập kho, thu phạt, gửi email thử, mở tab Audit log trên Cấu hình WPF (GET /api/admin/audit-logs).<br>2. Thử gõ từ khóa tìm kiếm hoặc lọc theo nhóm/kết quả trên WPF. | HTTP 200 OK. Các bản ghi sắp xếp CreatedAt DESC, AuditId DESC; hiển thị đầy đủ mã người thực hiện, hành động, đối tượng, chi tiết before → after không chứa bí mật. | CFG_05 | Pass |  | UC-15, BE-108, BR-36, D-16 (#45), M5-08. |  |  |
| CFG_08 | Kiểm tra Audit Log chỉ đọc (từ chối sửa/xóa) và phân quyền non-Admin | 1. Gọi POST/PUT/DELETE tới /api/admin/audit-logs.<br>2. Thử chạy UPDATE/DELETE trực tiếp trên bảng audit_logs trong PostgreSQL (kiểm tra trigger DB).<br>3. Reader/Librarian gọi GET /api/admin/config và GET /api/admin/audit-logs. | API POST/PUT/DELETE trả 405 Method Not Allowed; trigger PostgreSQL chặn sửa/xóa bảng audit_logs (BR-36); Reader/Librarian nhận 403 Forbidden. | None | Pass |  | BR-32, BR-36 (#42–#45). |  |  |

## Module9

| Module Code | Module9 (Health, Security, Jobs & Concurrency) |  |  |  |  |  |  |  | Pass |
|---|---|---|---|---|---|---|---|---|---|
| Test requirement | Kiểm tra tình trạng hệ thống, bảo mật chéo, job nền, đồng thời và chịu lỗi WPF (UC-20, BR-32, BR-38, BR-39, NFR-08) |  |  |  |  |  |  |  | Fail |
| Tester | Group 17 |  |  |  |  |  |  |  | Untested |
| Pass | Fail | Untested | N/A | Number of Test cases |  |  |  |  | N/A |
| 13 | 0 | 0 | 0 | 13 |  |  |  |  |  |
| | | | | | | | | | |
| ID | Test Case Description | Test Case Procedure | Expected Output | Inter-test case Dependence | Result | Test date | Note |  |  |
|  | FUNCTION |  |  |  |  |  |  |  |  |
|  | FUNCTION 1: API Health & Database Consistency |  |  |  |  |  |  |  |  |
| SYS_01 | Kiểm tra endpoint sức khỏe API công khai GET /health | 1. Mở PowerShell gửi curl.exe -i http://localhost:5080/health (không cần JWT). | HTTP 200 OK với nội dung {"status":"ok","contractVersion":"2.2.0"}. (Lưu ý: route thực tế của LIBERO.Api là /health, không phải /api/health như Lab 1). | None | Pass |  | BE-401, Program.cs:51. Đã cập nhật đúng route thực tế so với Lab 1. |  |  |
| SYS_02 | Kiểm tra khớp schema PostgreSQL (0001_init_schema.sql ↔ EF Migration) và ràng buộc dữ liệu (9001_validate_data.sql) | 1. Chạy database/scripts/9001_validate_data.sql trên PostgreSQL sau chuỗi test tay.<br>2. Chạy dotnet test tests/LIBERO.Api.Tests --filter SchemaParityTests. | 9001_validate_data.sql (C1–C10) trả 0 dòng lỗi (0 <= AvailableCopies <= TotalCopies); SchemaParityTests pass 100%. | None | Pass |  | BE-002, DR-04, PR-53. |  |  |
|  | FUNCTION 2: Security, Fallback Policy & Rate Limiting (BR-32, D-31) |  |  |  |  |  |  |  |  |
| SYS_03 | Kiểm tra Fallback Policy: route không tồn tại không có JWT trả 401, có JWT trả 404 | 1. Gọi GET /api/route-khong-ton-tai không có header Authorization.<br>2. Gọi lại chính URL đó kèm JWT hợp lệ. | Không token trả HTTP 401 Unauthorized (không lộ danh sách route); có token trả HTTP 404 Not Found. | None | Pass |  | BE-003, BR-41. |  |  |
| SYS_04 | Giới hạn tần suất (Rate Limiting) cho nhóm endpoint xác thực công khai public-auth | 1. Gửi liên tiếp > 10 request POST /api/auth/login (hoặc forgot-password) trong vòng 60 giây từ cùng IP. | Từ request vượt ngưỡng (mặc định > 10 req/60s), API trả HTTP 429 Too Many Requests với ApiError (không Code) kèm header Retry-After. | None | Pass |  | D-31, CONTRACT_MAPPING §3, RateLimitingExtensions. |  |  |
| SYS_05 | Kiểm tra toàn diện ma trận phân quyền RBAC trên 50 endpoint đã triển khai | 1. Chạy dotnet test tests/LIBERO.Api.Tests --filter EndpointAuthorizationMatrix.<br>2. Xác minh mỗi endpoint: không token (401), token sai vai trò (403), token tài khoản Locked (403 ACCOUNT_LOCKED), token đúng vai trò (không 5xx). | Toàn bộ ca trong EndpointAuthorizationMatrixTests và EndpointAuthorizationAllowedRoleTests đạt 100%, khớp CONTRACT_MAPPING.md. | None | Pass |  | BR-32, AC-02, EndpointAuthorizationMatrix.cs. |  |  |
|  | FUNCTION 3: Background Jobs & Email Outbox (UC-20, BE-309, BE-009) |  |  |  |  |  |  |  |  |
| SYS_06 | Job hết hạn đơn đặt giữ (ExpireReservationsAsync) hủy đơn quá hạn, hoàn tồn kho và xếp email | 1. Độc giả B đặt giữ "Nhà giả kim".<br>2. Chạy SQL B đặt expiration_date lùi 1 giờ trước.<br>3. Đợi job chạy (khởi động API / chu kỳ 10 phút) hoặc mở "Đơn giữ của tôi", kiểm tra Mailpit. | Đơn chuyển thành Expired, bản sao trả về Available (+1 tồn kho), tạo thông báo hết hạn và đẩy email reservation-expired:{code} sang Mailpit. | None | Pass |  | UC-20, BE-309, BR-04, BR-09, M5-07. |  |  |
| SYS_07 | Job đánh dấu quá hạn phiếu mượn (MarkOverdueLoansAsync) và nhắc hạn trả (SendDueRemindersAsync) | 1. Thiết lập phiếu Borrowed có DueDate lùi quá 1 ngày lịch VN hoặc nằm trong cửa sổ 0..2 ngày tới hạn.<br>2. Chạy CirculationJobsTests trên Docker PostgreSQL. | MarkOverdueLoansAsync chuyển Borrowed → Overdue, tạo thông báo & email quá hạn cho Độc giả + 1 thông báo tổng hợp cho Thủ thư; SendDueRemindersAsync nhắc 1 lần không gửi trùng nhờ DedupeKey. | None | Pass |  | UC-20, BE-309, BR-17, CirculationJobsTests. |  |  |
| SYS_08 | EmailOutboxWorker xử lý lỗi cấu hình SMTP mà không làm hỏng giao dịch và không đốt lượt thử | 1. Chạy các test trong EmailOutboxDispatcherTests và NotificationServiceTests: xếp email trong transaction (hủy transaction thì không có dòng outbox), lỗi tạm thời tăng attempts theo lịch 1/5/15/60 phút, lỗi cấu hình dừng lượt không tăng attempts, gửi xong xóa body. | Tất cả kịch bản outbox pass 100%; gửi xong xóa trường body (bảo vệ OTP); lỗi SMTP không làm rollback thao tác đặt giữ/tạo user. | None | Pass |  | BE-009, D-29, NFR-05, PR-30. |  |  |
|  | FUNCTION 4: Concurrency & Deadlock Prevention (BE-311, BR-38, BR-39, AC-05) |  |  |  |  |  |  |  |  |
| SYS_09 | Hai độc giả đặt giữ đồng thời bản sao cuối cùng (Reservation Concurrency) | 1. Dùng Concurrent.SendTogetherAsync (ReservationConcurrencyTests) bắn 2 hoặc 6 request POST /api/reservations cùng lúc cho sách chỉ còn 1 bản Available. | Đúng 1 request nhận HTTP 201 Created; các request còn lại nhận HTTP 409 Conflict (CONCURRENCY_CONFLICT / BOOK_UNAVAILABLE); AvailableCopies = 0, không âm. | None | Pass |  | AC-05, BR-38, BR-39, BE-311, ReservationConcurrencyTests. |  |  |
| SYS_10 | Hai thủ thư lập phiếu mượn cùng tập bản sao theo thứ tự ngược nhau không gây deadlock | 1. Chạy LoanConcurrencyTests: hai request POST /api/loans gửi cùng tập [copyA, copyB] và [copyB, copyA] song song trên PostgreSQL. | Hệ thống khóa theo thứ tự BookCopyId tăng dần; không deadlock; đúng 1 phiếu 201 và 1 phiếu 409; tồn kho nhất quán. | None | Pass |  | BR-38, BR-39, NFR-08, LoanConcurrencyTests. |  |  |
| SYS_11 | Thu cùng một khoản phạt đồng thời và gia hạn song song trả sách / đặt giữ | 1. Chạy test tranh chấp PUT /api/fines/{id}/collect × 2 request song song, và gia hạn song song trả sách / đặt giữ trong LoanConcurrencyTests. | Thu phạt: đúng 1 request 200 OK và 1 request 409 FINE_ALREADY_PAID. Gia hạn song song trả sách/đặt giữ không tạo trạng thái mâu thuẫn. | None | Pass |  | BE-311, BR-38, PR-35. |  |  |
|  | FUNCTION 5: WPF Resilience & Offline Mock Mode (§X) |  |  |  |  |  |  |  |  |
| SYS_12 | Mất kết nối API khi đang dùng WPF — hiển thị lỗi kết nối + nút Thử lại, không crash | 1. Đăng nhập WPF ở chế độ bật đủ cờ API.<br>2. Tắt tiến trình LIBERO.Api → bấm tải lại danh sách sách/phiếu mượn.<br>3. Bật lại LIBERO.Api → bấm nút "Thử lại" trên màn hình WPF. | Khi API tắt: WPF báo lỗi kết nối thân thiện kèm nút Thử lại, ứng dụng không bị crash đóng. Khi bật lại và bấm Thử lại: tải dữ liệu thành công. | None | Pass |  | ApiClient, AsyncPageViewModelBase, X-01. |  |  |
| SYS_13 | Chuyển toàn bộ cờ Api:Use* sang false để chạy chế độ Mock độc lập | 1. Đặt tất cả 10 cờ Use* trong src/LIBERO/libero.settings.json thành false.<br>2. Chạy ứng dụng WPF không cần khởi động LIBERO.Api hay PostgreSQL. | Ứng dụng chạy mượt bằng dữ liệu mock (MockClock, MockDataSeed), không gọi HTTP ra ngoài và không phát sinh ngoại lệ. (Nhớ bật lại cờ sau khi test). | None | Pass |  | ServiceSelector, X-03. |  |  |

## Test Report

|  | TEST REPORT |  |  |  |  |  |  |
|---|---|---|---|---|---|---|---|
| | | | | | | | |
|  | Project Name | Báo cáo kết quả kiểm thử LIBERO (v2.0) |  | Creator |  |  | Group 17 |
|  | Project Code | LIBERO-LMS |  | Reviewer/Approver |  |  | ThS Nguyen Thi Thanh Truc |
|  | Document Code | LIBERO-LMS_Test Report_v2.0 |  | Issue Date |  |  | 2026-12-18 |
|  | Notes | Bộ Test Case toàn dự án gồm 9 Module (UC-01..UC-20, 55 endpoint v2.2.0, AC-01..AC-12, Job nền & Đồng thời). Các mục chưa triển khai đánh dấu N/A. |  |  |  |  |  |
| | | | | | | | |
| | | | | | | | |
| | | | | | | | |
|  | No | Module code | Pass | Fail | Untested | N/A | Number of test cases |
|  | 1.0 | Module1 – Authentication, Profile & Opening Hours | 24 | 0 | 0 | 2 | 26 |
|  | 2.0 | Module2 – User Management (Admin) | 14 | 0 | 0 | 0 | 14 |
|  | 3.0 | Module3 – Book Catalog & Inventory | 20 | 0 | 0 | 4 | 24 |
|  | 4.0 | Module4 – Wishlist & Book Reviews | 13 | 0 | 0 | 0 | 13 |
|  | 5.0 | Module5 – Reservations | 13 | 0 | 0 | 0 | 13 |
|  | 6.0 | Module6 – Loans, Returns, Renewal & Fines | 19 | 0 | 0 | 0 | 19 |
|  | 7.0 | Module7 – Dashboard, Reports & Notifications | 10 | 0 | 0 | 1 | 11 |
|  | 8.0 | Module8 – System Config, SMTP & Audit Log | 8 | 0 | 0 | 0 | 8 |
|  | 9.0 | Module9 – Health, Security, Jobs & Concurrency | 13 | 0 | 0 | 0 | 13 |
|  |  | Sub total | 134 | 0 | 0 | 7 | 141 |
| | | | | | | | |
|  |  | Test coverage |  | 100 | % |  |  |
|  |  | Test successful coverage |  | 100 | % |  |  |
