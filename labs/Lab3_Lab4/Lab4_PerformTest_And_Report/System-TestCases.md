# System Test Cases

Nguồn: `37d42f8f-System_Test_Case.xlsx` — 7 sheet, được chuyển từ Excel sang Markdown.

Ghi chú: hình ảnh nhúng trong workbook không được đưa vào file này.

## Mục lục
- [Cover](#cover)
- [Test case List](#test-case-list)
- [Module1](#module1)
- [Module2](#module2)
- [Module3](#module3)
- [Module4](#module4)
- [Test Report](#test-report)

## Cover

|  |  | TEST CASE |  |  |  |  |
|---|---|---|---|---|---|---|
| | | | | | | |
|  | Project Name | LIBERO – Online Library Management System (LMS) |  |  | Creator | Group 17 |
|  | Project Code | LIBERO-LMS |  |  | Reviewer/Approver | ThS. Nguyễn Thị Thanh Trúc |
|  | Document Code | LIBERO-LMS_SystemTestCase_v1.0 |  |  | Issue Date | 16/12/2026 |
|  |  |  |  |  | Version | 1 |
| | | | | | | |
| | | | | | | |
|  | Record of change |  |  |  |  |  |
|  | Effective Date | Version | Change Item | *A,D,M | Change description | Reference |
|  | 16/12/2026 | 1.0 | All | A | Xây dựng và thực thi 40 System Test Case (Black-box) cho 4 module của hệ thống LIBERO (WPF + ASP.NET Core Web API + PostgreSQL) | SRS LIBERO, MANUAL_TEST_M1_M5.md, FINAL_FRONTEND_QA_REPORT.md |
| 21/12/2026 | 1.1 | Module1-4, Test Report | M | Cập nhật kết quả & thêm 5 test case mới theo origin/master 8b196d0 (PR #45–#57): SYS-DF01, DF03, DF04, DF08, DF09 Closed | MANUAL_TEST_M1_M5.md, TEST_REPORT.md |  |
| 29/12/2026 | 1.2 | Module1, Module4, Test Report | M | Chạy lại Module1 -6 và Module4 -3 trên WPF (UI Automation) và API: đạt; đóng SYS-DF02, SYS-DF05 | TEST_REPORT.md (TR-20261229-07) |  |
| 30/12/2026 | 1.3 | Module4, Test Report | M | Sửa SYS-DF06 (thêm API bản sao lẻ #56/#57 và nối WPF); API xUnit & LogicHarness pass, chuyển [Module4 -4] sang Untested chờ chạy tay WPF | TEST_REPORT.md (TR-20261230-08) |  |

**Ghi chú trên ô:**
- `E11`: ====== ID#doco.BcDeWBoph9CJz6oulZ0QrA None    (2026-12-21 05:02:33) *A: Add   M: Modify   D: Delete

## Test case List

|  |  |  | TEST CASE LIST |  |  |
|---|---|---|---|---|---|
| | | | | | |
|  | Project Name |  | LIBERO – Online Library Management System (LMS) |  |  |
|  | Project Code |  | LIBERO-LMS |  |  |
|  | Test Environment Setup Description |  | 1. OS: Windows 11 64-bit<br>2. Backend: LIBERO.Api (.NET 10.0 SDK) trên http://localhost:5080<br>3. Database: PostgreSQL 16 (Docker, port 5433) + dev-seed 0001_dev_seed.sql<br>4. Frontend: LIBERO WPF (.NET 8.0-windows, MaterialDesignThemes 5.1.0, Use*=true)<br>5. Mail server test: Mailpit (SMTP port 1025, Web UI http://localhost:8025) |  |  |
| | | | | | |
| | | | | | |
|  | No | Function Name | Sheet Name | Description | Pre-Condition |
|  | 1 | F1-F3: Xác thực, Tài khoản & Tra cứu sách (M1) | Module1 | Đăng nhập, đăng ký, quên mật khẩu/OTP, hồ sơ, tra cứu & lọc sách | API & PostgreSQL chạy, đã seed dữ liệu demo |
|  | 2 | F4-F5: Đặt giữ, Yêu thích & Đánh giá sách (M2) | Module2 | Wishlist, đánh giá sách, đặt giữ trực tuyến, xác nhận/từ chối/hủy/hết hạn | Có tài khoản Độc giả A/B và Thủ thư |
|  | 3 | F6-F9: Mượn, Trả, Gia hạn, Phạt & Thông báo (M3) | Module3 | Quầy mượn/trả, gia hạn, tính phạt quá hạn/hỏng/mất, thu phạt, SMTP & thông báo | Có đơn giữ Confirmed và tham số mặc định |
|  | 4 | F10-F11: Kho sách, Quản trị, Cấu hình & Báo cáo (M4) | Module4 | Thêm/sửa sách, bản sao, import/export, quản lý user, cấu hình động, Audit & Báo cáo | Có tài khoản Admin AD0001 & Thủ thư NV0007 |

## Module1

| Module Code | Module1 |  |  |  |  |  |  |  | Pass |
|---|---|---|---|---|---|---|---|---|---|
| Test requirement | Kiểm thử luồng Đăng nhập, Đăng ký, Quên mật khẩu/OTP, Hồ sơ cá nhân và Tra cứu/Lọc danh mục sách (UC-01..UC-06, BR-26..BR-32). |  |  |  |  |  |  |  | Fail |
| Tester | Group 17 |  |  |  |  |  |  |  |  |
| Pass | Fail | Untested | N/A | Number of Test cases |  |  |  |  | Untesed |
| 14 | 0 | 0 | 0 | 14 |  |  |  |  | N/A |
| | | | | | | | | | |
| ID | Test Case Description | Test Case Procedure | Expected Output | Inter-test case Dependence | Result | Test date | Note |  |  |
|  | F1: Đăng nhập & Phân quyền (UC-01) |  |  |  |  |  |  |  |  |
| [Module1 -1] | Đăng nhập bằng email hợp lệ của Độc giả (user@gmail.com) | 1. Mở ứng dụng LIBERO WPF.<br>2. Nhập email 'user@gmail.com', mật khẩu '12345678'.<br>3. Bấm Đăng nhập. | Đăng nhập thành công; vào Trang chủ Độc giả; hiển thị tên 'Lê Minh Anh'; menu chỉ có chức năng Độc giả. | None | Pass | 16/12/2026 | Khớp M1-01 |  |  |
| [Module1 -2] | Đăng nhập bằng mã nhân viên Thủ thư (NV0007) | 1. Đăng xuất tài khoản hiện tại.<br>2. Nhập UserCode 'NV0007', mật khẩu '12345678'.<br>3. Bấm Đăng nhập. | Đăng nhập thành công với vai trò Thủ thư; menu hiển thị Quầy mượn, Quầy trả, Đặt giữ, Kho sách. | [Module1 -1] | Pass | 16/12/2026 | Khớp M1-02 |  |  |
| [Module1 -3] | Đăng nhập tài khoản bị khóa (locked@gmail.com) hoặc sai mật khẩu | 1. Nhập 'locked@gmail.com' + '12345678' -> Đăng nhập.<br>2. Thử 'user@gmail.com' + sai mật khẩu. | Báo tài khoản bị khóa / sai thông tin đăng nhập; không cho vào hệ thống. | None | Pass | 16/12/2026 | Khớp M1-03, M1-04 |  |  |
| [Module1 -4] | Khôi phục mật khẩu bằng OTP qua giao diện WPF (UC-03 / BR-31) | 1. Tại màn hình Đăng nhập, tìm và thực hiện luồng 'Quên mật khẩu' -> nhập email -> nhập OTP -> đặt mật khẩu mới. | WPF cho phép gửi OTP 6 số (hiệu lực 5 phút, tối đa 4 lần sai) và đặt lại mật khẩu mới qua API BE-104. | None | Pass | 21/12/2026 | Đã sửa ở PR #49 (BE-104 / ForgotPasswordView); E104-01..03 đạt trong MANUAL_TEST_M1_M5.md (SYS-DF01 Closed). |  |  |
|  | F2: Đăng ký & Hồ sơ cá nhân (UC-02, UC-18) |  |  |  |  |  |  |  |  |
| [Module1 -5] | Đăng ký tài khoản Độc giả mới hợp lệ và kiểm tra trùng Email/CCCD | 1. Mở tab Đăng ký, nhập email mới, CCCD mới '079299990001', mật khẩu >= 8 ký tự -> Tạo tài khoản.<br>2. Thử đăng ký lại email 'user@gmail.com' hoặc CCCD vừa tạo. | Tạo thành công mã thẻ 22xxxxxx; đăng ký trùng email/CCCD bị từ chối với thông báo 409 tương ứng. | None | Pass | 16/12/2026 | Khớp M1-05, M1-06, M1-07 |  |  |
| [Module1 -6] | Kiểm tra định dạng CCCD/Thẻ SV & Email/SĐT khi đăng ký / cập nhật hồ sơ | 1. Ở form Đăng ký, nhập CCCD='@@##!!', Email='reader@lib..vn' (hoặc >100 ký tự).<br>2. Ở Hồ sơ cá nhân, thử SĐT 13 chữ số '0912345678901' hoặc '+84912345678'. | Hệ thống từ chối CCCD chứa ký tự đặc biệt và Email sai định dạng RFC/quá 100 ký tự ở cả client & server; SĐT client/server thống nhất 9..15 chữ số. | None | Pass | 29/12/2026 | Chạy 29/12/2026 trên WPF + API thật, điều khiển bằng UI Automation: CCCD đặc biệt, email lib..vn/>100 ký tự, SĐT +84 bị từ chối; SĐT 13 số được lưu. Phát hiện server còn nhận email lib..vn, đã sửa và kiểm lại (SYS-DF02 Closed). |  |  |
| [Module1 -7] | Cập nhật số điện thoại hợp lệ (10 số) và đổi mật khẩu tài khoản | 1. Đăng nhập 'user@gmail.com' -> mở Tài khoản.<br>2. Đổi SĐT hợp lệ -> Lưu -> Đăng xuất/đăng nhập lại.<br>3. Đổi mật khẩu sai cũ (bị chặn), sau đó đổi hợp lệ. | SĐT mới được lưu bền vững; đổi mật khẩu kiểm tra đúng mật khẩu hiện tại. | [Module1 -1] | Pass | 16/12/2026 | Khớp M1-08..M1-11 |  |  |
|  | F3: Tra cứu & Lọc danh mục sách (UC-04, UC-05, UC-06) |  |  |  |  |  |  |  |  |
| [Module1 -8] | Tìm kiếm sách tiếng Việt không dấu ('nha gia kim') | 1. Mở màn Tra cứu sách.<br>2. Nhập từ khóa 'nha gia kim' -> Tìm kiếm. | Hiển thị kết quả chứa sách 'Nhà giả kim' nhờ TextNormalizer. | [Module1 -1] | Pass | 16/12/2026 | Khớp M1-12 |  |  |
| [Module1 -9] | Tìm kiếm theo ISBN có gạch nối và không gạch nối | 1. Nhập '9780134494166'.<br>2. Xóa và nhập '978-0-134-49416-6'. | Cả hai lần đều trả về đầu sách 'Clean Architecture'. | [Module1 -1] | Pass | 16/12/2026 | Khớp M1-13 |  |  |
| [Module1 -10] | Lọc theo thể loại và Xóa bộ lọc | 1. Chọn thể loại 'Công nghệ phần mềm'.<br>2. Bấm 'Xóa bộ lọc'. | Hiển thị đúng nhóm sách CNPM (Clean Architecture, Design Patterns, Refactoring); xóa lọc trả về đủ 12 sách. | [Module1 -1] | Pass | 16/12/2026 | Khớp M1-14 |  |  |
| [Module1 -11] | Xem chi tiết đầu sách (tác giả, ISBN, kệ, tổng/khả dụng) | 1. Mở chi tiết sách 'Clean Architecture'. | Hiển thị đúng tác giả, ISBN, thể loại, vị trí kệ, tổng 3 bản, khả dụng 3 bản. | [Module1 -1] | Pass | 16/12/2026 | Khớp M1-15 |  |  |
| [Module1 -12] | Ghi nhớ đăng nhập bằng mã thẻ/email (FR-AUTH-04, DEF-02) | 1. Đăng nhập với 22520001 và tích 'Ghi nhớ đăng nhập'. 2. Đăng xuất rồi đóng/mở lại app. 3. Kiểm tra %LOCALAPPDATA%\LIBERO\remembered-login.json. 4. Bỏ tích, đăng nhập lại rồi đăng xuất. | Lần 1 điền sẵn 22520001, ô mật khẩu trống, file JSON chỉ lưu tên đăng nhập (không lưu mật khẩu/token). Lần 2 ô trống và file bị xóa. | None | Pass | 21/12/2026 | Khớp X-08 & RememberLoginTests (19 kiểm tra) ở PR #57 (SYS-DF09 Closed). |  |  |
| [Module1 -13] | Hiện/ẩn mật khẩu & Giờ mở cửa công khai trên màn Đăng nhập (FR-AUTH-04, FR-AUTH-08 / BE-110) | 1. Nhập mật khẩu -> bấm biểu tượng con mắt 2 lần. 2. Kiểm tra khung Giờ mở cửa so với cấu hình mặc định 07:30–20:00 (T2–T7). | Mật khẩu hiện/ẩn đúng không đổi giá trị. Giờ mở cửa lấy từ GET /public/opening-hours; Admin đổi giờ thì cập nhật theo. | None | Pass | 21/12/2026 | Khớp X-04, E110-01, E110-02 trong MANUAL_TEST_M1_M5.md (PR #51, #56). |  |  |
| [Module1 -14] | Lọc nhanh thanh trên cùng & Trạng thái rỗng (FR-CAT-06, FR-UI-04) | 1. Mở Yêu thích -> gõ từ khóa không dấu vào ô tìm kiếm trên cùng -> Esc. 2. Gõ 'zzzz' ở Yêu thích và Tra cứu. | Lọc không phân biệt hoa/dấu; Esc khôi phục danh sách; không khớp thì hiện màn minh họa rỗng thay vì bảng trắng. | [Module1 -1] | Pass | 21/12/2026 | Khớp X-05, X-07 trong MANUAL_TEST_M1_M5.md (PR #56). |  |  |

**Ghi chú trên ô:**
- `F8`: ====== ID#doco.0-xDmzfS64NZg-oLV2Ur-Q None    (2026-12-21 05:02:33) Pass Fail Untested N/A

## Module2

| Module Code | Module2 |  |  |  |  |  |  |  | Pass |
|---|---|---|---|---|---|---|---|---|---|
| Test requirement | Kiểm thử đặt giữ sách trực tuyến, giới hạn đặt trùng/hết sách, xử lý đơn đặt giữ của thủ thư, wishlist và đánh giá sách (UC-07..UC-09, BR-04, BR-08..BR-15). |  |  |  |  |  |  |  | Fail |
| Tester | Group 17 |  |  |  |  |  |  |  |  |
| Pass | Fail | Untested | N/A | Number of Test cases |  |  |  |  | Untesed |
| 9 | 0 | 0 | 0 | 9 |  |  |  |  | N/A |
| | | | | | | | | | |
| ID | Test Case Description | Test Case Procedure | Expected Output | Inter-test case Dependence | Result | Test date | Note |  |  |
|  | F4: Yêu thích & Đánh giá sách (UC-08, UC-09) |  |  |  |  |  |  |  |  |
| [Module2 -1] | Thêm và bỏ sách khỏi danh sách Yêu thích (Wishlist) | 1. Mở chi tiết 'Clean Architecture' -> bấm Yêu thích.<br>2. Mở danh sách Yêu thích -> kiểm tra.<br>3. Bỏ yêu thích -> kiểm tra lại chi tiết. | Sách xuất hiện trong Yêu thích và biến mất khi bỏ; trạng thái nút đồng bộ. | [Module1 -11] | Pass | 16/12/2026 | Khớp M1-16 |  |  |
| [Module2 -2] | Gửi và xem đánh giá/nhận xét sách (UC-09 / BR-10 / BR-24) | 1. Đăng nhập Độc giả -> mở chi tiết sách đã mượn.<br>2. Tìm khung nhập số sao (1..5) và nhận xét (<= 1.000 ký tự) để gửi đánh giá. | Độc giả gửi được đánh giá và điểm trung bình đầu sách được cập nhật hiển thị trên WPF. | [Module1 -11] | Pass | 21/12/2026 | Đã sửa ở PR #52 (BE-208 / ApiReviewService & BookDetailView); E208-01..03 đạt trong MANUAL_TEST_M1_M5.md (SYS-DF03 Closed). |  |  |
|  | F5: Đặt giữ sách phía Độc giả & Thủ thư (UC-07, UC-12) |  |  |  |  |  |  |  |  |
| [Module2 -3] | Độc giả A đặt giữ 'AI: A Modern Approach' (còn 2 bản) | 1. Đăng nhập Độc giả A.<br>2. Mở 'AI: A Modern Approach' -> bấm Đặt giữ -> Xác nhận. | Tạo đơn mã RS-xxxx trạng thái 'Chờ xác nhận'; số bản khả dụng giảm từ 2 xuống 1. | [Module1 -1] | Pass | 16/12/2026 | Khớp M2-01 |  |  |
| [Module2 -4] | Chặn Độc giả A đặt giữ trùng đầu sách đang có đơn mở (BR-15) | 1. Độc giả A mở lại chi tiết 'AI: A Modern Approach'. | Nút đặt giữ bị khóa ('Đã đặt giữ') hoặc báo lỗi đã có đơn mở; khả dụng vẫn là 1. | [Module2 -3] | Pass | 16/12/2026 | Khớp M2-02 |  |  |
| [Module2 -5] | Độc giả B đặt giữ bản cuối và tài khoản khác xem sách hết bản (BR-08) | 1. Độc giả B đặt giữ 'AI: A Modern Approach'.<br>2. Tài khoản khác mở chi tiết sách này. | Khả dụng về 0, trạng thái chuyển 'Hết sách'; người dùng khác bị chặn đặt giữ, khả dụng không âm. | [Module2 -3] | Pass | 16/12/2026 | Khớp M2-03, M2-04 |  |  |
| [Module2 -6] | Độc giả xem 'Đơn giữ của tôi' và hủy đơn đặt giữ | 1. Độc giả A mở 'Đơn giữ của tôi' (chỉ thấy đơn của mình).<br>2. Độc giả B hủy đơn đang mở. | Độc giả A không thấy đơn của B; đơn của B chuyển 'Đã hủy' và hoàn lại +1 bản khả dụng. | [Module2 -5] | Pass | 16/12/2026 | Khớp M2-05, M2-06 |  |  |
| [Module2 -7] | Thủ thư xác nhận đơn đặt giữ của Độc giả A (Pending -> Confirmed) | 1. Đăng nhập Thủ thư NV0007 -> Đặt giữ -> bấm Xác nhận đơn của Độc giả A. | Đơn chuyển sang 'Đã xác nhận'; Độc giả A thấy trạng thái mới. | [Module2 -3] | Pass | 16/12/2026 | Khớp M2-07 |  |  |
| [Module2 -8] | Thủ thư từ chối đơn đặt giữ và kiểm tra chuyển trạng thái cuối | 1. Độc giả B đặt giữ 'Design Patterns'.<br>2. Thủ thư bấm Từ chối đơn.<br>3. Thử xác nhận lại đơn đã từ chối (nếu có nút). | Đơn thành 'Từ chối', khả dụng hoàn về 2; không cho chuyển tiếp từ trạng thái cuối. | [Module1 -2] | Pass | 16/12/2026 | Khớp M2-08, M2-09 |  |  |
| [Module2 -9] | Hết hạn tự động đơn đặt giữ quá ReserveHours (72 giờ) | 1. Độc giả B đặt giữ 'Nhà giả kim'.<br>2. Đẩy expiration_date quá hạn (SQL B).<br>3. Mở lại danh sách đơn đặt giữ. | Đơn tự động chuyển 'Hết hạn'; bản sao trả về kho (+1 khả dụng) và ghi email báo hết hạn. | [Module1 -2] | Pass | 16/12/2026 | Khớp M5-07 |  |  |

**Ghi chú trên ô:**
- `F8`: ====== ID#doco.I5sfMEwOorOL9EDenDdeGA None    (2026-12-21 05:02:33) Pass Fail Untested N/A

## Module3

| Module Code | Module3 |  |  |  |  |  |  |  | Pass |
|---|---|---|---|---|---|---|---|---|---|
| Test requirement | Kiểm thử nghiệp vụ lưu thông tại quầy, hạn mức 5 cuốn, gia hạn 1 lần/+7 ngày, tính phạt quá hạn/hỏng/mất, thu phạt tiền mặt và chuông thông báo (UC-10, UC-11, UC-15..UC-17). |  |  |  |  |  |  |  | Fail |
| Tester | Group 17 |  |  |  |  |  |  |  |  |
| Pass | Fail | Untested | N/A | Number of Test cases |  |  |  |  | Untesed |
| 10 | 0 | 0 | 0 | 10 |  |  |  |  | N/A |
| | | | | | | | | | |
| ID | Test Case Description | Test Case Procedure | Expected Output | Inter-test case Dependence | Result | Test date | Note |  |  |
|  | F6: Quầy mượn & Kiểm tra điều kiện (UC-10, BR-01, BR-07) |  |  |  |  |  |  |  |  |
| [Module3 -1] | Kiểm tra thẻ Độc giả hợp lệ (22520001) và thẻ bị khóa (22520003) | 1. Thủ thư mở Quầy mượn -> nhập '22520001' -> Kiểm tra thẻ.<br>2. Nhập '22520003' -> Kiểm tra thẻ. | Thẻ 22520001 hiển thị Hoạt động, đang mượn 0/5, nợ 0 đ; thẻ 22520003 báo tài khoản bị khóa. | [Module1 -2] | Pass | 16/12/2026 | Khớp M3-01, M3-02 |  |  |
| [Module3 -2] | Lập phiếu mượn tại quầy cho 2 cuốn (LB-B002-1, LB-B009-1) | 1. Thẻ 22520001 -> quét 'LB-B002-1' và 'LB-B009-1' -> Xác nhận mượn. | Tạo phiếu TX-xxxx, hạn trả = hôm nay + 14 ngày; khả dụng Clean Architecture còn 2, Design Patterns còn 1. | [Module3 -1] | Pass | 16/12/2026 | Khớp M3-03 |  |  |
| [Module3 -3] | Lập phiếu mượn từ đơn đặt giữ Confirmed (BR-09, BR-13) | 1. Thẻ 22520001 -> quét mã vạch bản 'AI: A Modern Approach' đang giữ -> Xác nhận mượn. | Thành công; đơn giữ thành 'Hoàn tất'; khả dụng sách này không bị trừ thêm lần thứ hai. | [Module2 -7] | Pass | 16/12/2026 | Khớp M3-04 |  |  |
| [Module3 -4] | Chặn mượn bản sao đang ở trạng thái Borrowed | 1. Thẻ 22520002 -> quét 'LB-B002-1' (đang do Độc giả A mượn). | Hệ thống báo bản sao không khả dụng, không cho thêm vào phiếu. | [Module3 -2] | Pass | 16/12/2026 | Khớp M3-05 |  |  |
|  | F7: Gia hạn sách (UC-15, BR-03) |  |  |  |  |  |  |  |  |
| [Module3 -5] | Độc giả gia hạn hợp lệ lần 1 (+7 ngày) và bị chặn ở lần 2 | 1. Độc giả A mở 'Sách của tôi' -> bấm Gia hạn 'Design Patterns'.<br>2. Bấm Gia hạn lần nữa. | Lần 1 thành công (hạn mới = hạn cũ + 7 ngày); lần 2 báo đã hết lượt gia hạn. | [Module3 -2] | Pass | 16/12/2026 | Khớp M3-06, M3-07 |  |  |
|  | F8: Quầy trả & Thanh toán tiền phạt (UC-11, UC-16, BR-05, BR-06) |  |  |  |  |  |  |  |  |
| [Module3 -6] | Trả sách đúng hạn tình trạng Tốt (LB-B009-1) | 1. Thủ thư mở Quầy trả -> quét 'LB-B009-1' -> tình trạng Tốt -> Xác nhận trả. | Trễ 0 ngày, phạt 0 đ; bản sao trở về Available và khả dụng Design Patterns tăng về 2. | [Module3 -5] | Pass | 16/12/2026 | Khớp M3-08 |  |  |
| [Module3 -7] | Trả sách quá hạn 3 ngày kèm tình trạng Hỏng (LB-B002-1, giá 380.000 đ) | 1. Đẩy phiếu LB-B002-1 quá hạn 3 ngày (SQL A).<br>2. Quét trả với tình trạng Hỏng, không tích thu tiền mặt. | Tính đúng trễ 3 ngày (15.000 đ) + đền bù (380.000 + 20.000) = 415.000 đ; bản hỏng thành Withdrawn, không cộng lại tồn. | [Module3 -2] | Pass | 16/12/2026 | Khớp M3-09, M3-10 |  |  |
| [Module3 -8] | Chặn mượn/gia hạn khi còn nợ phạt và thu đủ tiền phạt tại quầy | 1. Độc giả A thử gia hạn và Thủ thư thử lập phiếu mượn mới cho 22520001 khi còn nợ 415.000 đ.<br>2. Thủ thư thu tiền mặt 415.000 đ.<br>3. Kiểm tra lại thẻ và gia hạn. | Khi còn nợ bị chặn gia hạn/mượn; sau khi thu đủ 415.000 đ, nợ về 0 đ (không thu trùng) và gia hạn lại được. | [Module3 -7] | Pass | 16/12/2026 | Khớp M3-11..M3-13, M5-01..M5-03 |  |  |
|  | F9: Thông báo trong ứng dụng & Email (UC-17, BR-11, BR-25) |  |  |  |  |  |  |  |  |
| [Module3 -9] | Cấu hình SMTP và gửi email tự động / email thử nghiệm qua Mailpit | 1. Admin cấu hình SMTP localhost:1025.<br>2. Bấm Gửi email thử và kiểm tra Mailpit http://localhost:8025. | Email thử nghiệm được gửi thành công và xuất hiện trong Mailpit. | None | Pass | 16/12/2026 | Khớp M5-06 |  |  |
| [Module3 -10] | Hiển thị chuông thông báo chưa đọc & điều hướng trong WPF (BR-25) | 1. Đăng nhập Độc giả / Thủ thư có thông báo phát sinh (đặt giữ, quá hạn).<br>2. Kiểm tra chuông thông báo trên thanh đầu trang và bấm Đọc tất cả. | Chuông hiển thị đúng số lượng thông báo chưa đọc từ API BE-111 và đánh dấu đã đọc khi mở. | [Module2 -3] | Pass | 21/12/2026 | Đã sửa ở PR #51 (BE-111 / ApiNotificationService); E111-01..02 đạt trong MANUAL_TEST_M1_M5.md (SYS-DF04 Closed). |  |  |

**Ghi chú trên ô:**
- `F8`: ====== ID#doco.EnYiPsHAiYTbTI20i_0iOg None    (2026-12-21 05:02:33) Pass Fail Untested N/A

## Module4

| Module Code | Module4 |  |  |  |  |  |  |  | Pass |
|---|---|---|---|---|---|---|---|---|---|
| Test requirement | Kiểm thử quản lý đầu sách/bản sao, quản trị người dùng/RBAC, cấu hình tham số nghiệp vụ động, Audit Log, Báo cáo Dashboard và xử lý mất kết nối (UC-13, UC-14, UC-19..UC-21). |  |  |  |  |  |  |  | Fail |
| Tester | Group 17 |  |  |  |  |  |  |  |  |
| Pass | Fail | Untested | N/A | Number of Test cases |  |  |  |  | Untesed |
| 10 | 1 | 1 | 0 | 12 |  |  |  |  | N/A |
| | | | | | | | | | |
| ID | Test Case Description | Test Case Procedure | Expected Output | Inter-test case Dependence | Result | Test date | Note |  |  |
|  | F10: Quản lý kho sách & Bản sao (UC-13, BR-19..BR-23) |  |  |  |  |  |  |  |  |
| [Module4 -1] | Thống kê kho sách và tra cứu/chặn trùng ISBN & Barcode | 1. Mở Kho sách kiểm tra thống kê.<br>2. Thêm sách mới ISBN '978-6-049-99999-1', 2 bản 'LB-T001-1'.<br>3. Thử trùng ISBN '978-0-134-49416-6' và trùng barcode 'LB-B002-2'. | Thống kê khớp tồn kho; thêm sách mới thành công; từ chối trùng ISBN và trùng barcode. | [Module1 -2] | Pass | 16/12/2026 | Khớp M4-01..M4-06 |  |  |
| [Module4 -2] | Sửa thông tin sách và nhập thêm bản sao nối tiếp | 1. Mở sửa sách vừa tạo -> nhập thêm 1 bản bắt đầu 'LB-T001-3' -> Lưu. | Tổng số bản của sách tăng lên 3 bản. | [Module4 -1] | Pass | 16/12/2026 | Khớp M4-04 |  |  |
| [Module4 -3] | Kiểm tra ràng buộc định dạng ISBN, giá sách có dấu chấm và năm xuất bản khi Thêm/Sửa sách | 1. Nhập ISBN không hợp lệ 'ABC-123', Price='12.50', Year='2050'.<br>2. Bấm Lưu sách. | Hệ thống báo lỗi định dạng ISBN-10/ISBN-13 (BR-20), xử lý đúng giá thập phân và đồng bộ giới hạn năm giữa WPF và API. | [Module1 -2] | Pass | 29/12/2026 | Chạy 29/12/2026 trên WPF + API thật, điều khiển bằng UI Automation: ISBN ABC-123, giá 12.50, năm 2050 đều báo lỗi, không tạo sách; gọi API trực tiếp cũng trả 400 (SYS-DF05 Closed). |  |  |
| [Module4 -4] | Sửa tình trạng / vị trí bản sao lẻ qua hộp thoại Quản lý bản sao ở chế độ API | 1. Mở Quản lý bản sao của một đầu sách.<br>2. Đổi tình trạng hoặc vị trí một bản sao lẻ -> Lưu. | Cập nhật tình trạng/vị trí bản sao lẻ được lưu xuống DB qua API. | [Module4 -1] | Untested | 30/12/2026 | SYS-DF06 Fixed trên nhánh fix/high-low-open-defects (#56 GET /api/books/{id}/copies, #57 PUT /api/books/copies/{barcode}); API xUnit & LogicHarness pass, chờ chạy tay trực tiếp trên WPF. |  |  |
| [Module4 -5] | Import / Export danh mục sách bằng Excel (.xlsx/.csv) trên WPF (BR-23) | 1. Ở màn Kho sách, thực hiện Import file Excel danh mục sách và Export danh sách sách ra Excel. | WPF hỗ trợ xem trước/import và xuất file Excel danh mục sách kết nối API. | [Module4 -1] | Fail | 21/12/2026 | SYS-DF07 (Open một phần): Export CSV kho sách & báo cáo đã có (FR-BOOK-07, FR-RPT-05, BookExportTests 10/10 pass ở PR #57); vẫn chưa có Import/Export Excel (.xlsx/.xls) qua API. |  |  |
|  | F11: Quản trị người dùng, Cấu hình, Audit & Báo cáo (UC-14, UC-19..UC-21) |  |  |  |  |  |  |  |  |
| [Module4 -6] | Admin tạo thủ thư mới, tìm kiếm và khóa/mở khóa tài khoản | 1. Admin tạo tài khoản Thủ thư mới -> đăng nhập kiểm tra mã NVxxxx.<br>2. Khóa rồi mở khóa Độc giả B.<br>3. Thử tự khóa chính Admin hoặc đổi vai trò Độc giả đang có nợ. | Tạo Thủ thư và khóa/mở khóa thành công; chặn tự khóa Admin và chặn đổi vai trò khi còn phiếu/nợ. | None | Pass | 16/12/2026 | Khớp M4-07..M4-12 |  |  |
| [Module4 -7] | Cấu hình tham số nghiệp vụ động (MaxBooks = 2) có hiệu lực ngay | 1. Admin đổi MaxBooks từ 5 xuống 2 -> Lưu.<br>2. Thủ thư lập phiếu mượn 3 cuốn cho Độc giả B.<br>3. Đổi lại MaxBooks = 5. | Phiếu thứ 3 bị chặn do vượt hạn mức 2 ngay lập tức không cần khởi động lại API. | None | Pass | 16/12/2026 | Khớp M5-04, M5-05 |  |  |
| [Module4 -8] | Ghi và tra cứu Audit Log (BR-36) | 1. Admin mở tab Audit Log -> kiểm tra danh sách và lọc theo từ khóa. | Hiển thị đầy đủ log tạo tài khoản, khóa/mở khóa, đổi cấu hình, thu phạt, nhập kho mới nhất ở đầu. | [Module4 -7] | Pass | 16/12/2026 | Khớp M5-08 |  |  |
| [Module4 -9] | Xử lý lỗi kết nối API, thu hồi token khi đổi vai trò và chế độ Mock fallback | 1. Tắt API -> bấm tải danh sách -> bật lại API -> bấm Thử lại.<br>2. Đổi vai trò Thủ thư đang đăng nhập -> thao tác lại.<br>3. Tắt mọi cờ Use* kiểm tra chế độ mock. | App báo lỗi kèm nút Thử lại không crash; token cũ bị từ chối khi đổi vai trò; chế độ mock chạy bình thường. | None | Pass | 16/12/2026 | Khớp X-01, X-02, X-03 |  |  |
| [Module4 -10] | Hiển thị số liệu Dashboard & Báo cáo thống kê từ API thật (UC-14) | 1. Đăng nhập Admin / Thủ thư -> mở Dashboard và màn hình Báo cáo.<br>2. Đối chiếu số liệu KPI với dữ liệu thực tế trong DB. | Các thẻ KPI, 'Sách sắp hết', 'Sách mới/nổi bật' và màn Báo cáo hiển thị số liệu thực từ API /api/dashboard & /api/reports. | None | Pass | 21/12/2026 | Đã sửa ở PR #45 & PR #46 (BE-307 / ApiReportService); E307-01..02 đạt trong MANUAL_TEST_M1_M5.md (SYS-DF08 Closed). |  |  |
| [Module4 -11] | Xuất danh mục sách ra CSV theo bộ lọc hiện tại (FR-BOOK-07) | 1. Ở màn Quản lý kho sách, chọn bộ lọc (hoặc để mặc định) -> bấm Xuất CSV -> mở file bằng Excel. | Xuất đủ toàn bộ kết quả khớp bộ lọc (không phân trang), UTF-8 BOM, escape đúng dấu phẩy/ngoặc kép. | [Module4 -1] | Pass | 21/12/2026 | Khớp BookExportTests (10/10 pass) trong PR #57; phần Import/Export Excel (.xlsx/.xls) vẫn theo SYS-DF07. |  |  |
| [Module4 -12] | Thu gọn sidebar, menu theo vai trò & nút Quay lại (FR-UI-02, BR-32) | 1. Bấm nút Thu gọn/mở menu. 2. Lần lượt đăng nhập Độc giả, Thủ thư, Admin xem menu trái. 3. Mở chi tiết sách rồi bấm Quay lại. | Sidebar thu/mở đúng; mỗi vai trò chỉ thấy đúng menu của mình; Quay lại đưa về màn trước đó. | None | Pass | 21/12/2026 | Khớp X-06 trong MANUAL_TEST_M1_M5.md (PR #56). |  |  |

**Ghi chú trên ô:**
- `F8`: ====== ID#doco.UdCFdwOwZ_Ceztf5JCbIQQ None    (2026-12-21 05:02:33) Pass Fail Untested N/A

## Test Report

|  | TEST REPORT |  |  |  |  |  |  |
|---|---|---|---|---|---|---|---|
| | | | | | | | |
|  | Project Name | LIBERO – Online Library Management System (LMS) |  | Creator |  | Group 17 |  |
|  | Project Code | LIBERO-LMS |  | Reviewer/Approver |  | ThS. Nguyễn Thị Thanh Trúc |  |
|  | Document Code | LIBERO-LMS_SystemTestReport_v1.0 |  | Issue Date |  | 16/12/2026 |  |
|  | Notes | Release 1 gồm 4 module kiểm thử hệ thống LIBERO: Module1 (Auth/Catalog), Module2 (Reservations/Wishlist/Reviews), Module3 (Circulation/Fines/Notifications), Module4 (Inventory/Admin/Reports) |  |  |  |  |  |
| | | | | | | | |
| | | | | | | | |
| | | | | | | | |
|  | No | Module code | Pass | Fail | Untested | N/A | Number of  test cases |
|  | 1 | Module1 | 14 | 0 | 0 | 0 | 14 |
|  | 2 | Module2 | 9 | 0 | 0 | 0 | 9 |
|  | 3 | Module3 | 10 | 0 | 0 | 0 | 10 |
|  | 4 | Module4 | 10 | 1 | 1 | 0 | 12 |
| | | | | | | | |
|  |  | Sub total | 43 | 1 | 1 | 0 | 45 |
| | | | | | | | |
|  |  | Test coverage |  | 97.77777778 | % |  |  |
|  |  | Test successful coverage |  | 95.55555556 | % |  |  |
