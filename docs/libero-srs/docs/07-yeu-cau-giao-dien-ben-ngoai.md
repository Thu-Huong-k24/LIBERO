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
| Responsive | Cửa sổ rộng tối thiểu 1100 px; sidebar thu gọn/mở rộng bằng nút trên thanh trên cùng. [HIỆU CHỈNH D-21] | NFR-12 |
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

**[HIỆU CHỈNH D-20]** Hợp đồng API chính thức là thư viện `LIBERO.Contracts` v2.2.0 (route, DTO, mã lỗi, enum), mô tả ở `docs/api-contracts/CONTRACT_MAPPING.md`. Mục này tóm tắt hợp đồng đó; khi có khác biệt thì `LIBERO.Contracts` là nguồn đúng. Bản trước của mục này (tiền tố `/api/v1`, refresh token, envelope `data`/`error`, mã lỗi `ERR_*`) không được hiện thực.

### 7.4.1 Quy ước chung

| Hạng mục | Giá trị |
| :-: | :-: |
| Base URL | `/api` (dev: `http://localhost:5080/api`). Không có tiền tố phiên bản trong đường dẫn; phiên bản hợp đồng là `ContractVersion.Current`. |
| Định dạng | `application/json`; tên trường camelCase; enum là chuỗi PascalCase; thời gian `DateTimeOffset` UTC, client đổi sang giờ Việt Nam để hiển thị. |
| Xác thực | `Authorization: Bearer <accessToken>`; JWT hiệu lực 480 phút, không có refresh token (D-A3 trong `ARCHITECTURE_DECISIONS.md`). Client WPF giữ token trong bộ nhớ phiên. |
| Phân trang | Query `Page` (từ 1), `PageSize`; response `PagedResult<T>` gồm `Items`, `Page`, `PageSize`, `TotalCount`. Không có tham số sắp xếp; thứ tự mặc định theo từng endpoint. |
| Lọc/tìm kiếm | Theo DTO query của từng endpoint, ví dụ `BookSearchQuery` có `Query`, `CategoryId`, `Status` (FR-CAT-01, FR-CAT-02). |
| Chống ghi trùng | Không dùng `Idempotency-Key`. Thao tác mượn, trả, đặt giữ, thu phạt chạy trong một transaction có khóa hàng; request đến sau nhận 409 (BR-38, BR-39). |
| Thành công | Không có envelope: trả thẳng DTO; không có body thì 200 hoặc 204. |
| Lỗi | `ApiError { Status, Message, Code?, FieldErrors? }`; `Code` thuộc `ApiErrorCodes` (mục 7.5); 400 có `FieldErrors` theo tên trường; `Message` tiếng Việt theo BR. |
| Giới hạn tần suất | Endpoint xác thực công khai có thể trả 429 kèm `Retry-After`. |
| Mã hóa mật khẩu | BCrypt work factor 12; không log mật khẩu, không trả mật khẩu, hash, OTP hay App Password trong response (NFR-05, BR-27). |
| HTTPS | Bắt buộc khi triển khai, qua reverse proxy TLS (NFR-07). Môi trường dev chạy HTTP cục bộ. |

### 7.4.2 Danh mục endpoint

55 endpoint theo `CONTRACT_MAPPING.md` mục 1. Cột FR lấy từ `CONTRACT_TRACEABILITY_MATRIX.md`; "Chưa triển khai" là endpoint đã có hợp đồng nhưng API chưa hiện thực. Mọi endpoint, trừ đăng nhập, đăng ký, quên mật khẩu và giờ mở cửa, cần JWT: thiếu hoặc hết hạn → 401; sai vai trò → 403; tài khoản Locked → 403 `ACCOUNT_LOCKED`.

| Method | Route | Quyền | FR | Trạng thái |
| :-: | :-: | :-: | :-: | :-: |
| POST | `/api/auth/login` | Public | FR-AUTH-01, FR-AUTH-02, FR-AUTH-03 | Đã triển khai |
| POST | `/api/auth/register` | Public | FR-AUTH-06 | Đã triển khai |
| POST | `/api/auth/forgot-password` | Public | FR-AUTH-07 | Đã triển khai |
| POST | `/api/auth/verify-otp` | Public | FR-AUTH-07 | Đã triển khai |
| POST | `/api/auth/reset-password` | Public | FR-AUTH-07 | Đã triển khai |
| GET | `/api/me` | All | FR-ACC-01 | Đã triển khai |
| PUT | `/api/me` | All | FR-ACC-01 | Đã triển khai |
| PUT | `/api/me/password` | All | FR-ACC-02 | Đã triển khai |
| GET | `/api/admin/users` | Admin | FR-USER-01 | Đã triển khai |
| POST | `/api/admin/users` | Admin | FR-USER-02 | Đã triển khai |
| PUT | `/api/admin/users/{id}` | Admin | FR-USER-03 | Đã triển khai |
| PUT | `/api/admin/users/{id}/lock` | Admin | FR-USER-04 | Đã triển khai |
| GET | `/api/books/search` | Reader, Librarian | FR-CAT-01, FR-CAT-02, FR-CAT-03, FR-BOOK-01 | Đã triển khai |
| GET | `/api/books/{id}` | Reader, Librarian | FR-CAT-04 | Đã triển khai |
| GET | `/api/books/lookup?isbn=` | Librarian | FR-DESK-02, FR-BOOK-02 | Đã triển khai |
| POST | `/api/books` | Librarian | FR-BOOK-02 | Đã triển khai |
| PUT | `/api/books/{id}` | Librarian | FR-BOOK-03, FR-BOOK-08 | Đã triển khai |
| POST | `/api/books/import` | Librarian | FR-BOOK-06 | Chưa triển khai |
| GET | `/api/books/export` | Librarian | FR-BOOK-07 | Chưa triển khai |
| GET | `/api/categories` | Reader, Librarian | FR-CAT-02, FR-BOOK-05 | Đã triển khai |
| POST | `/api/reservations` | Reader | FR-RES-01, FR-RES-02 | Đã triển khai |
| GET | `/api/reservations/mine` | Reader | FR-RES-03 | Đã triển khai |
| DELETE | `/api/reservations/{id}/cancel` | Reader | FR-RES-04 | Đã triển khai |
| GET | `/api/reservations` | Librarian | FR-RES-05 | Đã triển khai |
| PUT | `/api/reservations/{id}/confirm` | Librarian | FR-RES-05 | Đã triển khai |
| PUT | `/api/reservations/{id}/reject` | Librarian | FR-RES-05 | Đã triển khai |
| POST | `/api/wishlist/{bookId}` | Reader | FR-WISH-01 | Đã triển khai |
| DELETE | `/api/wishlist/{bookId}` | Reader | FR-WISH-01 | Đã triển khai |
| GET | `/api/wishlist` | Reader | FR-WISH-02 | Đã triển khai |
| GET | `/api/books/{id}/reviews` | Reader, Librarian | FR-CAT-04, FR-REV-01 | Đã triển khai |
| POST | `/api/books/{id}/reviews` | Reader | FR-REV-02 | Đã triển khai |
| GET | `/api/readers/{code}/eligibility` | Librarian | FR-DESK-01 | Đã triển khai |
| POST | `/api/loans` | Librarian | FR-RES-02, FR-DESK-03 | Đã triển khai |
| GET | `/api/loans/by-barcode/{barcode}` | Librarian | FR-DESK-04 | Đã triển khai |
| POST | `/api/loans/{id}/return` | Librarian | FR-DESK-07 | Đã triển khai |
| GET | `/api/loans/mine` | Reader | FR-LOAN-01, FR-LOAN-02 | Đã triển khai |
| POST | `/api/loans/{id}/renew` | Reader | FR-REN-01 | Đã triển khai |
| GET | `/api/fines/mine` | Reader | FR-LOAN-03 | Đã triển khai |
| GET | `/api/dashboard` | All | FR-LOAN-04, FR-RPT-01, FR-RPT-02 | Đã triển khai |
| GET | `/api/reports/summary` | Librarian, Admin | FR-RPT-03, FR-RPT-04 | Đã triển khai |
| GET | `/api/reports/export` | Librarian, Admin | FR-RPT-05 | Chưa triển khai |
| GET | `/api/admin/config` | Admin | FR-CFG-01 | Đã triển khai |
| PUT | `/api/admin/config` | Admin | FR-CFG-01, FR-CFG-02 | Đã triển khai |
| POST | `/api/admin/config/smtp-test` | Admin | FR-CFG-02 | Đã triển khai |
| GET | `/api/admin/audit-logs` | Admin | FR-CFG-03 | Đã triển khai |
| GET | `/api/notifications` | All | FR-NTF-01, FR-NTF-02 | Đã triển khai |
| PUT | `/api/notifications/{id}/read` | All | FR-NTF-02 | Đã triển khai |
| PUT | `/api/notifications/read-all` | All | FR-NTF-02 | Đã triển khai |
| GET | `/api/public/opening-hours` | Public | FR-AUTH-08 | Đã triển khai |
| GET | `/api/books/inventory/stats` | Librarian | FR-BOOK-01 | Đã triển khai |
| GET | `/api/books/{id}/loans` | Librarian | FR-CAT-04 | Chưa triển khai |
| POST | `/api/books/{id}/cover` | Librarian | FR-BOOK-04 | Đã triển khai |
| GET | `/api/books/import/template` | Librarian | FR-BOOK-06 | Chưa triển khai |
| GET | `/api/fines` | Librarian | FR-DESK-07 | Đã triển khai |
| PUT | `/api/fines/{id}/collect` | Librarian | FR-DESK-07 | Đã triển khai |

### 7.4.3 Hợp đồng dữ liệu mẫu

Mẫu cho thao tác mượn tại quầy; DTO đầy đủ nằm trong `LIBERO.Contracts`.

**POST /api/loans** (Librarian) — request `CreateLoansRequest`:

```json
{
  "userCode": "22520001",
  "bookCopyIds": [1041, 1042]
}
```

**201 Created** — response `CreateLoansResponse`: `{ "loans": [ LoanDto, … ] }`, mỗi `LoanDto` có mã phiếu, bản sao, ngày mượn, hạn trả.

**409 Conflict** — bản sao vừa bị người khác lấy (BR-39):

```json
{
  "status": 409,
  "code": "CONCURRENCY_CONFLICT",
  "message": "…thông báo tiếng Việt theo BR-39…"
}
```

### 7.4.4 Giao diện ngoài hệ thống

| Đối tác | Hướng | Giao thức | Thiết kế |
| :-: | :-: | :-: | :-: |
| PostgreSQL 16 | API → DB | TCP 5432 (host 5433), Npgsql | EF Core 10; transaction + `SELECT … FOR UPDATE`. |
| SMTP server | API → Mail | SMTP (STARTTLS 587 khi triển khai; Mailpit cổng 1025 khi dev) | Gửi OTP, xác nhận đặt giữ, nhắc trả, nhắc hết hạn, quá hạn; ghi qua bảng `email_outbox`; tham số từ SystemConfigs (BR-11). |
| Máy quét mã vạch | Client → | Bàn phím USB HID | Không driver riêng; nhập vào ô đang focus rồi Enter (FR-DESK-02, 04). |
| Máy in phiếu | Client → | Printer OS mặc định | In phiếu mượn và biên nhận (FR-DESK-03, 07). Chưa hiện thực ở client. |
| WPF Client | Client → API | HTTP/JSON (HTTPS khi triển khai) | Theo mục 7.4.1. |

## 7.5 Catalog lỗi và thông báo

**[HIỆU CHỈNH D-20]** Mã lỗi theo `LIBERO.Contracts.Common.ApiErrorCodes`. 401, 403 (sai vai trò) và 404 chỉ có HTTP và `Message`, không có `Code`. Cột "Mã cũ" là mã ở bản trước của SRS, giữ để truy vết.

| HTTP | `Code` | Tình huống | Luật | Mã cũ |
| :-: | :-: | :-: | :-: | :-: |
| 400 | VALIDATION_FAILED | Thiếu hoặc sai định dạng trường; có `FieldErrors` (gồm ảnh bìa > 5 MB) | BR-45, BR-22 | ERR_VALIDATION, ERR_IMAGE_SIZE |
| 400 | INVALID_OTP | OTP sai, hết hạn, đã dùng hoặc đã vô hiệu | BR-31 | – |
| 401 | (không có) | Không có JWT, JWT sai hoặc hết hạn | BR-41 | ERR_UNAUTHENTICATED |
| 401 | INVALID_CREDENTIALS | Sai tên đăng nhập hoặc mật khẩu | FR-AUTH-02, BR-28 | ERR_BAD_CREDENTIALS |
| 403 | (không có) | Đúng xác thực nhưng sai vai trò | BR-42 | ERR_FORBIDDEN |
| 403 | ACCOUNT_LOCKED | Tài khoản Locked | BR-29 | ERR_ACCOUNT_LOCKED |
| 404 | (không có) | Sách, đơn, phiếu, người dùng không tồn tại hoặc không thuộc người gọi | BR-43 | ERR_NOT_FOUND |
| 409 | CONCURRENCY_CONFLICT | Bản sao cuối bị tranh chấp, dữ liệu đã đổi | BR-38, BR-39 | ERR_CONFLICT_COPY |
| 409 | COPY_NOT_AVAILABLE | Bản sao không ở trạng thái cho mượn | BR-07, BR-13 | – |
| 409 | BOOK_UNAVAILABLE | Đầu sách hết bản khả dụng | BR-08, BR-15 | ERR_NO_STOCK |
| 409 | READER_HAS_UNPAID_FINES | Độc giả còn nợ phạt | BR-05, BR-07 | ERR_HAS_FINE |
| 409 | READER_HAS_OVERDUE_LOANS | Độc giả có phiếu quá hạn | BR-07, BR-17 | – |
| 409 | LOAN_LIMIT_EXCEEDED | Vượt hạn mức mượn | BR-01, BR-12 | ERR_LIMIT_EXCEEDED |
| 409 | DUPLICATE_RESERVATION | Đã có đơn Pending/Confirmed cùng đầu sách | BR-15 | ERR_DUP_RESERVATION |
| 409 | RESERVATION_NOT_ACTIONABLE | Đơn không còn ở trạng thái cho thao tác | BR-14 | – |
| 409 | RENEWAL_LIMIT_REACHED, LOAN_OVERDUE, BOOK_RESERVED_BY_OTHERS | Không đủ điều kiện gia hạn (đã gia hạn, đã quá hạn, có người đặt giữ; nợ phạt dùng READER_HAS_UNPAID_FINES) | BR-03 | ERR_RENEW_BLOCKED |
| 409 | LOAN_ALREADY_RETURNED | Phiếu đã trả | BR-44 | – |
| 409 | FINE_ALREADY_PAID | Khoản phạt đã thu | BR-16 | – |
| 409 | DUPLICATE_ISBN | ISBN đã tồn tại | BR-20 | ERR_DUPLICATE_ISBN |
| 409 | DUPLICATE_BARCODE | Mã vạch bản sao trùng | BR-19 | – |
| 409 | DUPLICATE_EMAIL, DUPLICATE_IDENTITY_NUMBER | Email hoặc CCCD/thẻ SV đã dùng | BR-26 | – |
| 409 | CANNOT_LOCK_SELF | Admin tự khóa chính mình | BR-30 | ERR_SELF_LOCK |
| 409 | WRONG_CURRENT_PASSWORD | Đổi mật khẩu với mật khẩu hiện tại sai | BR-27 | – |
| 409 | REVIEW_NOT_ALLOWED | Đánh giá khi chưa mượn và trả, hoặc đã đánh giá | BR-10 | – |
| 413 | (không có) | File import > 10 MB (endpoint import chưa triển khai) | BR-23 | ERR_FILE_SIZE |
| 429 | (không có) | Gửi quá nhiều yêu cầu xác thực | – | – |
| 502 | SMTP_TEST_FAILED | Gửi email thử thất bại | FR-CFG-02 | – |

---
<sub>[← 6. Yêu cầu chức năng](06-yeu-cau-chuc-nang.md) | [8. Yêu cầu dữ liệu →](08-yeu-cau-du-lieu.md)</sub>
