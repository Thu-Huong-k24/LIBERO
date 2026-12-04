<sub>[← 6. Yêu cầu chức năng](06-yeu-cau-chuc-nang.md) | [8. Yêu cầu dữ liệu →](08-yeu-cau-du-lieu.md)</sub>

# 7. Yêu cầu giao diện bên ngoài

## 7.1 Giao diện người dùng

Ứng dụng Desktop WPF dùng bố cục dashboard gồm Sidebar (menu theo vai trò, thu gọn được), Topbar (ô lọc nhanh, công tắc sáng/tối, chuông thông báo, menu người dùng) và vùng nội dung. Phong cách: tông nâu – vàng, phông Lora cho tiêu đề, Segoe UI/Roboto cho nội dung; thông báo toast bốn mức; hộp thoại xác nhận cho thao tác quan trọng. Đặc tả từng màn hình ở Phụ lục C. **[HIỆU CHỈNH D-01]**

### 7.1.1 Quy ước giao diện chung

Toàn bộ màn hình nội dung nằm trong khung ứng dụng SCR-23 App Shell (Sidebar + Topbar + vùng nội dung). Các quy tắc sau áp dụng cho mọi màn hình và không lặp lại ở từng mục:

| Hạng mục | Quy ước thiết kế | FR / NFR |
| :-: | :-: | :-: |
| Bố cục | Sidebar trái (menu theo vai trò, thu gọn được), Topbar trên (ô lọc nhanh, công tắc sáng/tối, chuông thông báo, menu người dùng), vùng nội dung giữa. | FR-UI-02 |
| Phong cách | Tông nâu – vàng; tiêu đề font Lora, nội dung Segoe UI/Roboto. | NFR-11 |
| Theme | Chế độ sáng/tối có công tắc, lưu lựa chọn theo người dùng. | FR-UI-01 |
| Phản hồi | Toast 4 loại: Thành công, Lỗi, Cảnh báo, Thông tin; tự ẩn sau 5 giây, có nút đóng; lỗi gắn nhãn "Quan trọng". | FR-UI-03, BR-45 |
| Trạng thái rỗng | Empty state có minh họa + gợi ý hành động khi danh sách trống hoặc không có kết quả lọc. | FR-UI-04 |
| Hộp thoại | Xác nhận bắt buộc cho thao tác không đảo ngược: xác nhận mượn, thu phạt, khóa tài khoản, xóa mềm, hủy đặt giữ. Đóng bằng Esc. | NFR-11 |
| Điều hướng | Nút "Quay lại" trong luồng chi tiết/chỉnh sửa; breadcrumb cho màn hình 2 cấp. | FR-UI-02 |
| Responsive | Sidebar tự thu gọn khi chiều rộng cửa sổ dưới 821 px. | NFR-12 |
| Truy cập | AutomationProperties.Name cho điều khiển biểu tượng; focus ring nhìn thấy được; tôn trọng thiết lập giảm hiệu ứng chuyển động của Windows. | NFR-11 |
| Phân quyền hiển thị | Menu và nút bị ẩn theo vai trò, nhưng server vẫn kiểm tra quyền — client không được coi là hàng rào bảo mật. | BR-32 |

### 7.1.2 Danh sách màn hình

| Mã | Màn hình | Vai trò | Use Case |
| --- | --- | --- | --- |
| SCR-01 | Đăng nhập (Sign In) | Guest | UC-01 |
| SCR-02 | Đăng ký tài khoản (Register) | Guest | UC-02 |
| SCR-03 | Khôi phục mật khẩu – 3 bước (Forgot Password) | Guest | UC-03 |
| SCR-04 | Trang chủ độc giả (Reader Dashboard) | Reader | UC-19 |
| SCR-05 | Tra cứu sách (Browse Catalog) | Reader | UC-05 |
| SCR-06 | Chi tiết sách (Book Detail) | Reader, Librarian | UC-06, UC-08, UC-09 |
| SCR-07 | Sách đã đặt giữ (My Reservations) | Reader | UC-07 |
| SCR-08 | Sách của tôi: Đang mượn / Lịch sử / Tiền phạt (My Loans) | Reader | UC-12, UC-19 |
| SCR-09 | Danh sách yêu thích (Wishlist) | Reader | UC-08 |
| SCR-10 | Tài khoản (Account) | Reader | UC-18 |
| SCR-11 | Tổng quan thủ thư (Librarian Dashboard) | Librarian | UC-14 |
| SCR-12 | Mượn sách tại quầy (Counter Checkout) | Librarian | UC-10 |
| SCR-13 | Trả sách tại quầy (Counter Return) | Librarian | UC-11 |
| SCR-14 | Đơn đặt giữ tại quầy (Reservation Requests) | Librarian | UC-16 |
| SCR-15 | Quản lý kho sách (Book Inventory) + Import/Export | Librarian | UC-13 |
| SCR-16 | Thêm / Sửa sách (Add/Edit Book) | Librarian | UC-13 |
| SCR-17 | Báo cáo & thống kê (Reports) | Librarian, Admin | UC-14 |
| SCR-18 | Tổng quan quản trị (Admin Dashboard) | Admin | UC-14 |
| SCR-19 | Quản lý người dùng (User Management) + Form người dùng/Khóa | Admin | UC-04 |
| SCR-20 | Cấu hình hệ thống: Tham số / SMTP / Audit Log | Admin | UC-15 |
| SCR-21 | Ngăn thông báo (Notification Drawer) | All | UC-17 |
| SCR-22 | Hồ sơ cá nhân dạng hộp thoại (Profile Modal – nhân viên) | Librarian, Admin | UC-18 |
| SCR-23 | Khung ứng dụng: Sidebar, Topbar, Theme (App Shell) | All | UC-01 |

## 7.2 Giao diện phần cứng

| Thiết bị | Hướng | Cách kết nối | Thiết kế |
| --- | --- | --- | --- |
| Máy quét mã vạch | Thiết bị → Client | Bàn phím USB HID | Không cần driver riêng; chuỗi quét nhập vào ô đang focus rồi Enter (FR-DESK-02, FR-DESK-04). |
| Máy in phiếu | Client → thiết bị | Máy in mặc định của hệ điều hành | In phiếu mượn và biên nhận; có thể xuất PDF để in (FR-DESK-03, FR-DESK-07). |

## 7.3 Giao diện phần mềm

- **PostgreSQL 16:** lưu trữ dữ liệu tập trung; truy cập qua Entity Framework Core 8 và Npgsql (TCP 5432, host 5433 khi chạy Docker); connection pool 100; dùng Transaction và Row-Level Locking (SELECT … FOR UPDATE) để chống tranh chấp khi nhiều độc giả cùng đặt giữ sách.
- **SMTP Email Service:** tự động gửi OTP, thông báo đặt giữ, nhắc lịch trả và báo nợ phạt qua STARTTLS (cổng 587); tham số (Server, Port, Sender Email, App Password, SSL/TLS) do Admin cấu hình trong SystemConfigs.
- **REST API (JSON/HTTPS):** phương thức giao tiếp duy nhất giữa ứng dụng WPF và Backend; hợp đồng ở mục 7.4.

## 7.4 REST API

### 7.4.1 Quy ước chung

| Hạng mục | Giá trị thiết kế |
| :-: | :-: |
| Base URL | https://api.libero.local/api/v1 |
| Định dạng | application/json; charset=utf-8; ngày giờ ISO-8601 UTC (`2026-11-06T09:12:00Z`). |
| Xác thực | `Authorization: Bearer <accessToken>`; access token sống 15 phút, refresh token 7 ngày, trả trong body response và được client WPF giữ trong bộ nhớ phiên (không dùng cookie vì client không phải trình duyệt). [HIỆU CHỈNH D-12] |
| Phân trang | `?page=1&pageSize=20&sort=createdAt&dir=desc`; response có `totalCount`, `totalPages`. |
| Lọc/tìm kiếm | `?q=` cho full-text; `?categoryId=`, `?status=` cho bộ lọc (FR-CAT-01, FR-CAT-02). |
| Idempotency | Các thao tác ghi mượn/trả/đặt giữ nhận `Idempotency-Key` để không tạo trùng phiếu khi retry. |
| Envelope thành công | { "data": …, "meta": { "page": 1, "totalCount": 132 } } |
| Envelope lỗi | { "error": { "code": "ERR_NO_STOCK", "message": "…tiếng Việt…", "details": [{ "field": "isbn", "reason": "…" }] } } |
| Mã hóa mật khẩu | BCrypt work factor 12; không log mật khẩu, không trả mật khẩu trong DTO (NFR-05, BR-27). |
| HTTPS | Bắt buộc toàn bộ; HTTP chuyển hướng 308 (NFR-07). |

### 7.4.2 Danh mục endpoint

#### 7.4.2.1 Authentication & Account

| Method | Đường dẫn | Quyền | FR | Mô tả |
| :-: | :-: | :-: | :-: | :-: |
| POST | /auth/login | Public | FR-AUTH-01,02,03,04 | Đăng nhập bằng email hoặc UserCode + mật khẩu; cấp JWT; đếm lần sai, khóa ở lần thứ 5 (BR-28). |
| POST | /auth/register | Public | FR-AUTH-06 | Đăng ký độc giả; kiểm tra trùng Email/IdentityNumber (BR-26). |
| POST | /auth/forgot-password/request-otp | Public | FR-AUTH-07 | Gửi OTP 6 số, hiệu lực 5 phút (BR-31). |
| POST | /auth/forgot-password/verify-otp | Public | FR-AUTH-07 | Xác thực OTP, trả OTP token một lần. |
| POST | /auth/forgot-password/reset | Public | FR-AUTH-07 | Đặt mật khẩu mới, ghi AuditLog PASSWORD_RESET. |
| POST | /auth/refresh | Refresh token (body) | FR-AUTH-01 | Cấp access token mới. |
| POST | /auth/logout | Any | FR-AUTH-05 | Hủy phiên, thu hồi refresh token. |
| GET | /account/me | Any | FR-ACC-01 | Hồ sơ cá nhân + giờ mở cửa (FR-AUTH-08, BR-37). |
| PATCH | /account/me | Any | FR-ACC-01 | Cập nhật họ tên, SĐT. |
| PUT | /account/password | Any | FR-ACC-02 | Đổi mật khẩu với mật khẩu hiện tại. |

#### 7.4.2.2 User Management (Admin)

| Method | Đường dẫn | Quyền | FR | Mô tả |
| :-: | :-: | :-: | :-: | :-: |
| GET | /users?q=&role=&status=&page= | Admin | FR-USER-01 | Danh sách phân trang phía server. |
| POST | /users | Admin | FR-USER-02 | Tạo tài khoản + mật khẩu tạm ≥ 8; tự sinh UserCode theo tiền tố 22/NV/AD (BR-33). |
| PATCH | /users/{id} | Admin | FR-USER-03 | Sửa thông tin. |
| PUT | /users/{id}/role | Admin | FR-USER-03 | Đổi vai trò, hiệu lực từ lần xác thực kế (BR-34). |
| PUT | /users/{id}/lock | Admin | FR-USER-04 | Khóa kèm lý do; chặn tự khóa (BR-30). |
| PUT | /users/{id}/unlock | Admin | FR-USER-04 | Mở khóa (chỉ Admin — BR-28). |

#### 7.4.2.3 Catalog & Discovery

| Method | Đường dẫn | Quyền | FR | Mô tả |
| :-: | :-: | :-: | :-: | :-: |
| GET | /books?q=&categoryId=&status=&page=&pageSize= | Reader, Librarian | FR-CAT-01…03,06 | Tìm không phân biệt hoa thường và dấu tiếng Việt; lọc Sẵn sàng/Còn ít/Hết sách. |
| GET | /books/{id} | Reader, Librarian | FR-CAT-04 | Chi tiết: bìa, tác giả, ISBN, thể loại, năm XB, ký hiệu, vị trí kệ, tổng bản sao, tồn khả dụng, điểm đánh giá, tóm tắt, danh sách review. |
| GET | /books/{id}/copies | Librarian | FR-BOOK-01 | Liệt kê bản sao kèm barcode, tình trạng, kệ. |
| GET | /categories | Any | FR-BOOK-05 | Danh mục thể loại. |
| GET | /authors?q= | Any | FR-CAT-01 | Tra cứu tác giả. |
| GET | /system/opening-hours | Public | FR-AUTH-08 | Trạng thái Đang mở/Đang đóng (BR-37). |

#### 7.4.2.4 Reservation

| Method | Đường dẫn | Quyền | FR | Mô tả |
| :-: | :-: | :-: | :-: | :-: |
| POST | /reservations | Reader | FR-RES-01,02 | Đặt giữ 72h; sinh mã RS-xxxx; khóa bi quan bản sao cuối → 409 (BR-39). |
| GET | /reservations/me | Reader | FR-RES-03 | Đơn của tôi: mã, sách, thời gian còn lại, trạng thái. |
| DELETE | /reservations/{id} | Reader | FR-RES-04 | Hủy đơn, hoàn tồn (BR-09). |
| GET | /reservations?status=Pending | Librarian | FR-RES-05 | Hàng đợi chờ xử lý tại quầy. |
| PUT | /reservations/{id}/confirm | Librarian | FR-RES-05 | Xác nhận → Confirmed, giữ bản sao cho độc giả (BR-14). |
| PUT | /reservations/{id}/reject | Librarian | FR-RES-05 | Từ chối → Rejected, hoàn tồn +1, thông báo (BR-14). |

#### 7.4.2.5 Loan & Fine (Counter, Reader)

| Method | Đường dẫn | Quyền | FR | Mô tả |
| :-: | :-: | :-: | :-: | :-: |
| GET | /counter/reader/{userCode} | Librarian | FR-DESK-01 | Kiểm tra thẻ: trạng thái, đang mượn x/5, nợ phạt (BR-12). |
| POST | /counter/scan | Librarian | FR-DESK-02 | Quét Barcode/ISBN thêm vào phiếu tạm; kiểm tra tồn/giữ chỗ/hạn mức. |
| DELETE | /counter/scan/{copyId} | Librarian | FR-DESK-02 | Xóa một sách khỏi phiếu tạm. |
| DELETE | /counter/scan | Librarian | FR-DESK-02 | Xóa toàn bộ phiếu tạm. |
| POST | /counter/checkout | Librarian | FR-DESK-03 | Xác nhận mượn: tạo Loan, DueDate +14, trừ tồn trong 1 transaction, trả payload in phiếu. |
| GET | /counter/return/{barcode} | Librarian | FR-DESK-04 | Quét sách trả → phiếu mượn, độc giả, hạn trả, số ngày trễ (BR-17). |
| GET | /counter/return/{barcode}/calculation | Librarian | FR-DESK-05,06 | Tính phạt theo tình trạng Tốt/Hỏng/Mất trước khi xác nhận. |
| POST | /counter/return | Librarian | FR-DESK-06,07 | Xác nhận trả trong transaction; tạo Fine; Withdrawn nếu hỏng/mất (BR-18). |
| PUT | /fines/{id}/collect | Librarian | FR-DESK-07 | Ghi nhận đã thu tiền mặt → Paid, PaidAt, CollectedBy (BR-16). |
| POST | /loans/{id}/renew | Reader | FR-REN-01 | Gia hạn +7 ngày, tối đa 1 lần, theo 4 điều kiện BR-03. |
| GET | /loans/me?state=active\|history | Reader | FR-LOAN-01,02 | Sách đang mượn và lịch sử. |
| GET | /fines/me | Reader | FR-LOAN-03 | Danh sách khoản phạt và trạng thái thu. |
| GET | /dashboard/reader | Reader | FR-LOAN-04 | Thống kê trang chủ độc giả: đang mượn x/5, đơn giữ, nợ phạt, sắp đến hạn, sách mới. |

#### 7.4.2.6 Inventory (Librarian)

| Method | Đường dẫn | Quyền | FR | Mô tả |
| :-: | :-: | :-: | :-: | :-: |
| GET | /inventory/books?stats=1 | Librarian | FR-BOOK-01 | Kèm thống kê tổng bản sao, khả dụng, đang mượn/giữ, hỏng/mất. |
| GET | /books/isbn/{isbn}/lookup | Librarian | FR-BOOK-02 | Tra cứu thông tin thư mục tự điền; nếu tồn tại → chỉ cho thêm bản sao (BR-20). |
| POST | /books | Librarian | FR-BOOK-02 | Thêm đầu sách mới; chặn ISBN trùng. |
| PATCH | /books/{id} | Librarian | FR-BOOK-03 | Sửa thông tin thư mục. |
| POST | /books/{id}/copies | Librarian | FR-BOOK-03 | Nhập n bản sao: số lượng, tình trạng, tầng, kệ, barcode bắt đầu (BR-19). |
| PUT | /books/{id}/cover | Librarian | FR-BOOK-04 | Tải ảnh JPG/PNG/WEBP ≤ 5 MB (BR-22). |
| DELETE | /books/{id}/cover | Librarian | FR-BOOK-04 | Xóa ảnh về bìa mặc định. |
| POST | /categories | Librarian | FR-BOOK-05 | Thêm thể loại ngay trong form sách. |
| POST | /inventory/import/preview | Librarian | FR-BOOK-06 | Upload .xlsx/.xls/.csv ≤ 10 MB, trả kết quả kiểm tra từng dòng (BR-23). |
| POST | /inventory/import/commit | Librarian | FR-BOOK-06 | Nhập các dòng hợp lệ, bỏ dòng lỗi. |
| GET | /inventory/import/template | Librarian | FR-BOOK-06 | Tải file mẫu. |
| GET | /inventory/export?format=xlsx\|csv&columns= | Librarian | FR-BOOK-07 | Export theo bộ lọc hoặc toàn bộ, chọn cột. |
| DELETE | /books/{id} | Librarian | FR-BOOK-08 | Xóa mềm: IsActive = false nếu đã có lịch sử mượn (BR-21). |

#### 7.4.2.7 Dashboard & Reports

| Method | Đường dẫn | Quyền | FR | Mô tả |
| :-: | :-: | :-: | :-: | :-: |
| GET | /dashboard/librarian | Librarian | FR-RPT-01 | Lượt mượn/trả hôm nay, đơn chờ xác nhận, sách quá hạn, sách sắp hết kho. |
| GET | /dashboard/admin | Admin | FR-RPT-02 | Số user, tài khoản khóa, phạt thu tháng, lượt mượn tháng, hoạt động gần đây. |
| GET | /reports/summary?period=3m\|6m\|y | Librarian, Admin | FR-RPT-03 | KPI kèm so sánh kỳ trước. |
| GET | /reports/loan-trend?period= | Librarian, Admin | FR-RPT-04 | Chuỗi dữ liệu biểu đồ xu hướng mượn/trả. |
| GET | /reports/top-books?period=&limit=10 | Librarian, Admin | FR-RPT-04 | Top sách mượn nhiều. |
| GET | /reports/overdue?period= | Librarian, Admin | FR-RPT-04 | Danh sách sách quá hạn. |
| GET | /reports/fine-revenue?period= | Librarian, Admin | FR-RPT-04 | Biểu đồ doanh thu phạt. |
| POST | /reports/export?format=pdf\|xlsx | Librarian, Admin | FR-RPT-05 | Xuất file theo nội dung và phạm vi đã chọn. |

#### 7.4.2.8 Configuration, Audit, Notification

| Method | Đường dẫn | Quyền | FR | Mô tả |
| :-: | :-: | :-: | :-: | :-: |
| GET | /config | Admin | FR-CFG-01 | MaxBooks, LoanDays, FineRate, ReserveHours. |
| PUT | /config | Admin | FR-CFG-01, BR-35 | Cập nhật tham số; ghi AuditLog CONFIG_CHANGE. |
| GET | /config/smtp | Admin | FR-CFG-02 | Server, Port, SenderEmail, SSL (App Password chỉ ghi, không đọc lại). |
| PUT | /config/smtp | Admin | FR-CFG-02 | Lưu SMTP, App Password mã hóa. |
| POST | /config/smtp/test | Admin | FR-CFG-02 | Gửi email thử. |
| GET | /audit-logs?from=&to=&userId=&action= | Admin | FR-CFG-03 | Tra cứu Audit Log, chỉ đọc (BR-36). |
| GET | /notifications?unread=&page= | Any | FR-NTF-01,02 | Danh sách thông báo + số chưa đọc. |
| PUT | /notifications/{id}/read | Any | FR-NTF-02 | Đánh dấu đã đọc, trả liên kết màn hình cần điều hướng. |
| PUT | /notifications/read-all | Any | FR-NTF-02 | Đọc tất cả. |

#### 7.4.2.9 Wishlist & Review [BỔ SUNG D-11]

Ma trận truy vết SDD tham chiếu các endpoint này nhưng danh mục endpoint gốc không liệt kê; bổ sung để FR-WISH và FR-REV có API tương ứng.

| Method | Đường dẫn | Quyền | FR | Mô tả |
| --- | --- | --- | --- | --- |
| POST | /wishlist/{bookId} | Reader | FR-WISH-01 | Thêm đầu sách vào yêu thích; thêm trùng thì bỏ qua, không tạo bản ghi thứ hai (BR-40). |
| DELETE | /wishlist/{bookId} | Reader | FR-WISH-01 | Bỏ khỏi yêu thích. |
| GET | /wishlist/me | Reader | FR-WISH-02 | Danh sách yêu thích của tôi, phân trang. |
| GET | /books/{id}/reviews | Reader, Librarian | FR-REV-01 | Danh sách đánh giá và điểm trung bình của đầu sách. |
| POST | /reviews | Reader | FR-REV-02 | Gửi đánh giá 1–5 sao kèm nhận xét ≤ 1.000 ký tự; chỉ khi đã mượn và trả thành công (BR-10, BR-24); tính lại điểm trung bình. |

### 7.4.3 Hợp đồng dữ liệu mẫu

Hai mẫu minh họa cho endpoint phức tạp nhất; các DTO còn lại suy ra từ lược đồ chương 8.

**POST /api/v1/counter/checkout** — request:

```json
{
  "readerCode": "2212345",
  "copyIds": [1041, 1042],
  "reservationId": null
}
```

**201 Created** — response:

```json
{
  "data": {
    "loanCode": "TX-0731",
    "reader": { "code": "2212345", "name": "Nguyễn Gia Huy" },
    "borrowedAt": "2026-11-06T02:15:00Z",
    "dueDate": "2026-11-20T02:15:00Z",
    "items": [
      { "barcode": "LB-001041", "title": "Clean Architecture", "status": "Borrowed" }
    ],
    "remainingQuota": 3
  }
}
```

**409 Conflict** — tranh chấp bản sao cuối (BR-39):

```json
{
  "error": {
    "code": "ERR_CONFLICT_COPY",
    "message": "Rất tiếc, cuốn sách này vừa được người khác đặt giữ trước bạn ít giây. Vui lòng chọn sách khác",
    "details": [{ "field": "bookCopyId", "reason": "status != Available" }]
  }
}
```

### 7.4.4 Giao diện ngoài hệ thống

| Đối tác | Hướng | Giao thức | Thiết kế |
| :-: | :-: | :-: | :-: |
| PostgreSQL 16 | API → DB | TCP 5432 (host 5433), Npgsql | EF Core 8; connection pool 100; transaction + FOR UPDATE. |
| SMTP server | API → Mail | STARTTLS 587 | Gửi OTP, xác nhận đặt giữ, nhắc trả, nhắc hết hạn, nợ phạt; tham số từ SystemConfigs (BR-11). |
| Máy quét mã vạch | Client → | Bàn phím USB HID | Không driver riêng; nhập vào ô đang focus rồi Enter (FR-DESK-02, 04). |
| Máy in phiếu | Client → | Printer OS mặc định | In phiếu mượn và biên nhận; xuất PDF để in (FR-DESK-03, 07). |
| WPF Client | Client → API | HTTPS/JSON | Theo mục 4.1–4.3. |

  

## 7.5 Catalog lỗi và thông báo

Mọi lỗi trả về client theo envelope thống nhất ở mục 7.4.1. Bảng ánh xạ mã HTTP sang thông báo tiếng Việt chuẩn hóa theo nhóm luật lỗi BR-41 → BR-45.

Mọi lỗi trả về client theo envelope thống nhất ở mục 4.1. Bảng ánh xạ mã HTTP sang thông báo tiếng Việt đã chuẩn hóa trong [BR] nhóm 10:

| HTTP | Mã lỗi app | Tình huống | Thông báo hiển thị | Luật |
| :-: | :-: | :-: | :-: | :-: |
| 400 | ERR_VALIDATION | Thiếu/sai định dạng trường bắt buộc | Thiếu thông tin / Vui lòng kiểm tra lại biểu mẫu | BR-45 |
| 400 | ERR_IMAGE_SIZE | Ảnh bìa > 5 MB | Ảnh vượt quá 5 MB | BR-22 |
| 400 | ERR_FILE_SIZE | File import > 10 MB | File vượt quá 10 MB | BR-23 |
| 401 | ERR_UNAUTHENTICATED | Không có JWT / token hết hạn | Phiên làm việc đã hết hạn, vui lòng đăng nhập lại | BR-41 |
| 401 | ERR_BAD_CREDENTIALS | Sai email/mật khẩu | Sai thông tin đăng nhập | FR-AUTH-02 |
| 403 | ERR_FORBIDDEN | Đúng quyền chưa đủ | Bạn không có quyền thực hiện thao tác này | BR-42 |
| 403 | ERR_ACCOUNT_LOCKED | Tài khoản Locked | Tài khoản của bạn đã bị khóa. Vui lòng liên hệ Admin/Thủ thư | BR-29 |
| 404 | ERR_NOT_FOUND | Sách/đơn/phiếu/user không tồn tại | Không tìm thấy dữ liệu tương ứng | BR-43 |
| 409 | ERR_CONFLICT_COPY | Bản sao cuối bị tranh chấp | Rất tiếc, cuốn sách này vừa được người khác đặt giữ trước bạn ít giây. Vui lòng chọn sách khác | BR-39 |
| 409 | ERR_HAS_FINE | Còn nợ phạt | Bạn đang nợ tiền phạt, vui lòng thanh toán trước | BR-05 |
| 409 | ERR_LIMIT_EXCEEDED | Vượt hạn mức mượn | Độc giả đã mượn x/5, chỉ được thêm tối đa y cuốn | BR-12 |
| 409 | ERR_NO_STOCK | Hết bản khả dụng | Sách đã hết bản khả dụng | BR-08, BR-15 |
| 409 | ERR_DUPLICATE_ISBN | ISBN đã tồn tại | ISBN này đã có trong danh mục, chỉ thêm bản sao | BR-20 |
| 409 | ERR_DUP_RESERVATION | Đã có đơn giữ cùng đầu sách | Bạn đang có đơn đặt giữ cho đầu sách này | BR-15 |
| 409 | ERR_RENEW_BLOCKED | Không đủ điều kiện gia hạn | Không thể gia hạn (đã quá hạn / đã gia hạn / có người đặt giữ / đang nợ phạt) | BR-03 |
| 409 | ERR_SELF_LOCK | Admin tự khóa mình | Không thể tự khóa tài khoản Admin đang đăng nhập | BR-30 |

---
<sub>[← 6. Yêu cầu chức năng](06-yeu-cau-chuc-nang.md) | [8. Yêu cầu dữ liệu →](08-yeu-cau-du-lieu.md)</sub>
