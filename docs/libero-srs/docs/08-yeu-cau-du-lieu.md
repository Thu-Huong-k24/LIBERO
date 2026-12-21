<sub>[← 7. Yêu cầu giao diện bên ngoài](07-yeu-cau-giao-dien-ben-ngoai.md) | [9. Thiết kế quy trình xử lý →](09-thiet-ke-quy-trinh-xu-ly.md)</sub>

# 8. Yêu cầu dữ liệu

## 8.1 Tổng quan mô hình dữ liệu

LIBERO dùng PostgreSQL 16, truy cập từ tầng dịch vụ qua EF Core 10 + Npgsql. Schema chuẩn là `database/scripts/0001_init_schema.sql` (tạo khi khởi tạo container PostgreSQL), gồm 16 bảng: users, categories, authors, books, book_authors, book_copies, reservations, loans, fines, reviews, wishlists, notifications, email_outbox, system_configs, password_reset_otps, audit_logs. Không có bảng refresh_tokens. **[HIỆU CHỈNH D-21]** Từ điển dữ liệu mục 8.3 mô tả thiết kế; khi khác chi tiết (kiểu khóa `BIGINT GENERATED … AS IDENTITY` thay cho SERIAL, tên cột như `publication_year`, tác giả qua bảng book_authors) thì script schema là nguồn đúng.

Nguyên tắc thiết kế:

- **Một đầu sách – nhiều bản sao vật lý.** Thông tin thư mục ở `books`, từng cuốn ở `book_copies` với Barcode riêng (BR-19, BR-20).
- **Tồn kho là dữ liệu suy biến có khóa.** `books.available_copies` lưu số bản khả dụng để lọc/hiển thị nhanh; tính đúng do transaction + `FOR UPDATE` bảo vệ (BR-38, BR-39).
- **Trạng thái là chuỗi có CHECK.** Mỗi thực thể có tập giá trị đóng, khai báo bằng CHECK để vi phạm bị chặn ở DB (DR-08, BR-40).
- **Không xóa cứng dữ liệu lịch sử.** Đầu sách đã có phiếu mượn chỉ vô hiệu hóa bằng `is_active = false` (BR-21).
- **Kiểu dữ liệu:** thời gian dùng `TIMESTAMPTZ`; tiền dùng `NUMERIC(12,2)` để không sai số dấu phẩy động.
- **Audit chỉ ghi thêm.** `audit_logs` không có API sửa/xóa (BR-36).

## 8.2 Sơ đồ quan hệ thực thể (ERD)

Sơ đồ chỉ nêu khóa và các cột chính; cấu trúc đầy đủ ở mục 8.3.

```mermaid
%% file: d30_erd
erDiagram
  USERS ||--o{ RESERVATIONS : "đặt giữ"
  USERS ||--o{ LOANS : "mượn / lập phiếu"
  USERS ||--o{ REVIEWS : "đánh giá"
  USERS ||--o{ WISHLISTS : "yêu thích"
  USERS ||--o{ NOTIFICATIONS : "nhận"
  USERS ||--o{ AUDIT_LOGS : "thực hiện"
  USERS ||--o{ SYSTEM_CONFIGS : "cập nhật"
  AUTHORS ||--o{ BOOK_AUTHORS : "viết"
  BOOKS ||--o{ BOOK_AUTHORS : "có tác giả"
  CATEGORIES ||--o{ BOOKS : "phân loại"
  BOOKS ||--o{ BOOK_COPIES : "có bản sao"
  BOOKS ||--o{ RESERVATIONS : "được giữ"
  BOOKS ||--o{ REVIEWS : "được đánh giá"
  BOOKS ||--o{ WISHLISTS : "được thích"
  BOOK_COPIES ||--o{ LOANS : "được mượn"
  BOOK_COPIES |o--o| RESERVATIONS : "được giữ"
  RESERVATIONS |o--o| LOANS : "chuyển thành"
  LOANS ||--o{ FINES : "phát sinh"
  USERS {
    int user_id PK
    string user_code UK
    string email UK
    string role
    string status
  }
  CATEGORIES {
    int category_id PK
    string category_name UK
  }
  AUTHORS {
    int author_id PK
    string author_name
  }
  BOOKS {
    int book_id PK
    string isbn UK
    int category_id FK
    int available_copies
    bool is_active
  }
  BOOK_COPIES {
    int book_copy_id PK
    int book_id FK
    string barcode UK
    string status
  }
  RESERVATIONS {
    int reservation_id PK
    string code UK
    int user_id FK
    int book_id FK
    int book_copy_id FK
    string status
  }
  LOANS {
    int loan_id PK
    string code UK
    int user_id FK
    int book_copy_id FK
    int reservation_id FK
    string status
  }
  FINES {
    int fine_id PK
    int loan_id FK
    numeric amount
    string status
  }
  REVIEWS {
    int review_id PK
    int user_id FK
    int book_id FK
    int rating
  }
  WISHLISTS {
    int user_id PK
    int book_id PK
  }
  NOTIFICATIONS {
    int notification_id PK
    int user_id FK
    string notification_type
    bool is_read
  }
  SYSTEM_CONFIGS {
    string config_key PK
    string config_value
  }
  PASSWORD_RESET_OTPS {
    int otp_id PK
    int user_id FK
    string otp_hash
    datetime expires_at
    int attempts
  }
  AUDIT_LOGS {
    int audit_log_id PK
    int user_id FK
    string action
    string entity_type
  }
  BOOK_AUTHORS {
    int book_id PK, FK
    int author_id PK, FK
    int author_order
  }
  EMAIL_OUTBOX {
    int email_id PK
    int user_id FK
    string to_address
    string status
    datetime next_attempt_at
  }
  USERS ||--o{ EMAIL_OUTBOX : "nhận email"
  USERS ||--o{ PASSWORD_RESET_OTPS : "khôi phục mật khẩu"
```

*Hình 19: ERD của LIBERO (16 bảng, theo `0001_init_schema.sql`) [HIỆU CHỈNH D-21]*

## 8.3 Từ điển dữ liệu

Tài khoản của cả ba vai trò; `user_code` đồng thời là mã thẻ độc giả in trên thẻ mượn (BR-26).

| Cột | Kiểu dữ liệu | Ràng buộc | Ý nghĩa / Luật |
| :-: | :-: | :-: | :-: |
| user_id | SERIAL | PK | Khóa chính nội bộ. |
| user_code | VARCHAR(20) | UNIQUE NOT NULL | Mã thẻ, tự sinh theo tiền tố 22/NV/AD (FR-USER-02, BR-33). |
| username | VARCHAR(50) | UNIQUE | Tên đăng nhập dự phòng. |
| password_hash | VARCHAR(255) | NOT NULL | Băm BCrypt, không bao giờ lưu plain text (BR-27, NFR-05). |
| full_name | VARCHAR(100) | NOT NULL |  |
| email | VARCHAR(100) | UNIQUE NOT NULL | Định danh duy nhất (DR-01, BR-26). |
| phone | VARCHAR(15) |  |  |
| identity_number | VARCHAR(20) | UNIQUE NOT NULL | CCCD / thẻ sinh viên (DR-02, BR-26). |
| role | VARCHAR(20) | CHECK IN ('Reader','Librarian','Admin') | Nền của RBAC (BR-32). |
| status | VARCHAR(20) | CHECK IN ('Active','Locked') | DR-08. Schema hiện hành đang dùng `Banned` → phải đổi thành `Locked` theo BR-28/BR-29. |
| failed_login_count | INT | DEFAULT 0 CHECK (0..5) | Bộ đếm khóa sau 5 lần sai (FR-AUTH-03, BR-28). |
| lock_reason | VARCHAR(255) |  | Lý do Admin khóa (FR-USER-04, BR-30). |
| created_at | TIMESTAMPTZ | DEFAULT now() |  |

### 8.3.2 Bảng CATEGORIES

Thể loại sách, hỗ trợ phân cấp để thêm nhanh từ form sách (FR-BOOK-05).

| Cột | Kiểu dữ liệu | Ràng buộc | Ý nghĩa / Luật |
| :-: | :-: | :-: | :-: |
| category_id | SERIAL | PK |  |
| category_name | VARCHAR(100) | NOT NULL UNIQUE | Dùng làm khóa hiển thị và lọc (FR-CAT-02). |
| parent_code | VARCHAR(20) | FK → categories | Phân cấp thể loại; model UI đã có trường Parent. |
| description | VARCHAR(255) |  |  |

### 8.3.3 Bảng AUTHORS

Tác giả và tiểu sử; mỗi đầu sách gắn với một tác giả (xem ghi chú mở rộng 6.9).

| Cột | Kiểu dữ liệu | Ràng buộc | Ý nghĩa / Luật |
| :-: | :-: | :-: | :-: |
| author_id | SERIAL | PK |  |
| author_name | VARCHAR(100) | NOT NULL | Truy vấn tìm kiếm theo tên tác giả (FR-CAT-01). |
| biography | TEXT |  |  |

### 8.3.4 Bảng BOOKS

Thông tin thư mục cấp đầu sách + số bản khả dụng dùng cho lọc và hiển thị trạng thái.

| Cột | Kiểu dữ liệu | Ràng buộc | Ý nghĩa / Luật |
| :-: | :-: | :-: | :-: |
| book_id | SERIAL | PK |  |
| title | VARCHAR(200) | NOT NULL |  |
| isbn | VARCHAR(20) | UNIQUE NOT NULL | DR-03, BR-20. |
| author_id | INT | FK → authors, NOT NULL, ON DELETE RESTRICT |  |
| category_id | INT | FK → categories, NOT NULL, ON DELETE RESTRICT |  |
| publisher | VARCHAR(150) |  | Model UI đã có, schema chưa có. |
| publish_year | INT | CHECK (1900..2100) | FR-CAT-04 yêu cầu năm xuất bản. |
| price | NUMERIC(12,2) | CHECK (price >= 0) | Bắt buộc để tính đền bù hỏng/mất (BR-06). |
| call_number | VARCHAR(30) |  | Ký hiệu phân loại trên kệ, ví dụ 004.15 COR (FR-CAT-04). |
| shelf_location | VARCHAR(50) |  | Vị trí kệ hiển thị cho độc giả (FR-CAT-04). |
| summary | TEXT |  | Tóm tắt nội dung (FR-CAT-04). |
| cover_image_url | VARCHAR(255) |  | JPG/PNG/WEBP ≤ 5 MB; rỗng → bìa mặc định (BR-22). |
| total_copies | INT | NOT NULL DEFAULT 0 CHECK (>= 0) |  |
| available_copies | INT | NOT NULL DEFAULT 0 CHECK (>= 0) | DR-04: luôn ≤ total_copies — kiểm tra bằng trigger/checker ở tầng service (BR-09, BR-40). |
| rating_average | NUMERIC(3,2) | DEFAULT 0 CHECK (0..5) | Tính lại sau mỗi review (BR-24). |
| is_active | BOOLEAN | DEFAULT true | Xóa mềm khi đã có lịch sử mượn (FR-BOOK-08, BR-21). |

### 8.3.5 Bảng BOOK_COPIES

Mỗi cuốn vật lý một dòng; Barcode là khóa nghiệp vụ dùng tại quầy.

| Cột | Kiểu dữ liệu | Ràng buộc | Ý nghĩa / Luật |
| :-: | :-: | :-: | :-: |
| book_copy_id | SERIAL | PK |  |
| book_id | INT | FK → books, NOT NULL, ON DELETE CASCADE |  |
| barcode | VARCHAR(50) | UNIQUE NOT NULL | DR-03, BR-19. Sinh liên tiếp từ barcode bắt đầu. |
| condition_status | VARCHAR(20) | CHECK IN ('Good','Damaged','Lost') | Tình trạng vật lý (FR-DESK-06). |
| status | VARCHAR(20) | CHECK IN ('Available','Reserved','Borrowed','Withdrawn') | DR-08. Schema hiện hành thiếu `Withdrawn` → bắt buộc thêm để cài đặt BR-18. |
| floor_no | INT |  | Tầng đặt bản sao (FR-BOOK-03). |
| shelf_no | VARCHAR(20) |  | Kệ đặt bản sao (FR-BOOK-03). |

### 8.3.6 Bảng RESERVATIONS

Đơn đặt giữ online, mã RS-xxxx, hiệu lực 72 giờ tính từ lúc đặt.

| Cột | Kiểu dữ liệu | Ràng buộc | Ý nghĩa / Luật |
| :-: | :-: | :-: | :-: |
| reservation_id | SERIAL | PK |  |
| code | VARCHAR(12) | UNIQUE NOT NULL | Mã RS-xxxx hiển thị cho độc giả (FR-RES-01). |
| user_id | INT | FK → users, NOT NULL, ON DELETE CASCADE |  |
| book_id | INT | FK → books, NOT NULL, ON DELETE CASCADE |  |
| book_copy_id | INT | FK → book_copies | Bản sao bị giữ cụ thể — cần cho BR-13 (mượn đúng bản đã giữ) và BR-39. |
| reserved_at | TIMESTAMPTZ | DEFAULT now() |  |
| expiration_date | TIMESTAMPTZ | NOT NULL | DR-07: = reserved_at + ReserveHours (mặc định 72 giờ, BR-04). |
| status | VARCHAR(20) | CHECK IN ('Pending','Confirmed','Completed','Cancelled','Rejected','Expired') | DR-08, BR-14. Schema hiện hành chỉ có 3 giá trị → thiếu Confirmed/Rejected/Expired. |
| handled_by | INT | FK → users | Thủ thư xác nhận/từ chối (FR-RES-05). |
| reject_reason | VARCHAR(255) |  | Bắt buộc khi từ chối (BR-14). |

### 8.3.7 Bảng LOANS

Phiếu mượn tại quầy, mã TX-xxxx, hạn trả 14 ngày.

| Cột | Kiểu dữ liệu | Ràng buộc | Ý nghĩa / Luật |
| :-: | :-: | :-: | :-: |
| loan_id | SERIAL | PK |  |
| code | VARCHAR(12) | UNIQUE NOT NULL | Mã TX-xxxx in trên phiếu mượn (FR-DESK-03). |
| user_id | INT | FK → users, NOT NULL, ON DELETE RESTRICT | Độc giả mượn. |
| book_copy_id | INT | FK → book_copies, NOT NULL, ON DELETE RESTRICT | Một phiếu một bản sao; nhiều bản sao = nhiều dòng Loan. |
| librarian_id | INT | FK → users, ON DELETE SET NULL | Thủ thư lập phiếu. |
| reservation_id | INT | FK → reservations | Nguồn gốc đơn giữ khi mượn theo BR-13. |
| borrow_date | TIMESTAMPTZ | DEFAULT now() |  |
| due_date | TIMESTAMPTZ | NOT NULL | BR-02: = borrow_date + LoanDays. |
| return_date | TIMESTAMPTZ |  | Rỗng khi đang mượn. |
| renew_count | INT | DEFAULT 0 CHECK (<= 1) | DR-05, BR-03. |
| status | VARCHAR(20) | CHECK IN ('Borrowed','Returned','Overdue') | DR-08. |

### 8.3.8 Bảng FINES

Khoản phạt quá hạn và đền bù hỏng/mất; thu bằng tiền mặt.

| Cột | Kiểu dữ liệu | Ràng buộc | Ý nghĩa / Luật |
| :-: | :-: | :-: | :-: |
| fine_id | SERIAL | PK |  |
| loan_id | INT | FK → loans, NOT NULL, ON DELETE RESTRICT |  |
| amount | NUMERIC(12,2) | NOT NULL CHECK (amount > 0) | DR-05, BR-40. |
| reason | VARCHAR(255) | NOT NULL | "Quá hạn n ngày" (BR-05) hoặc "Mất sách"/"Hỏng sách" (BR-06). |
| status | VARCHAR(20) | CHECK IN ('Unpaid','Paid') | DR-08. |
| paid_at | TIMESTAMPTZ |  | Ghi khi thu tiền mặt (BR-16). |
| collected_by | INT | FK → users | Thủ thư thu tiền (BR-16) — bắt buộc cho Audit Log. |

### 8.3.9 Bảng REVIEWS

Đánh giá 1–5 sao, chỉ của độc giả đã mượn và trả thành công cuốn đó.

| Cột | Kiểu dữ liệu | Ràng buộc | Ý nghĩa / Luật |
| :-: | :-: | :-: | :-: |
| review_id | SERIAL | PK |  |
| user_id | INT | FK → users, NOT NULL, ON DELETE CASCADE |  |
| book_id | INT | FK → books, NOT NULL, ON DELETE CASCADE |  |
| rating | INT | NOT NULL CHECK (1..5) | DR-05, BR-24. |
| comment | TEXT | NOT NULL CHECK (length <= 1000) | Nhận xét bắt buộc (BR-24). |
| created_at | TIMESTAMPTZ | DEFAULT now() |  |
| UNIQUE(user_id, book_id) | — | UNIQUE | Một đánh giá mỗi đầu sách; điều kiện BR-10 kiểm ở tầng service. |

### 8.3.10 Bảng WISHLISTS

Danh sách yêu thích — bảng kết hợp n-n.

| Cột | Kiểu dữ liệu | Ràng buộc | Ý nghĩa / Luật |
| :-: | :-: | :-: | :-: |
| user_id | INT | FK → users, PK một phần, ON DELETE CASCADE |  |
| book_id | INT | FK → books, PK một phần, ON DELETE CASCADE |  |
| created_at | TIMESTAMPTZ | DEFAULT now() |  |
| PK(user_id, book_id) | — | PRIMARY KEY | DR-06, BR-40: cặp (UserId, BookId) duy nhất. |

### 8.3.11 Bảng NOTIFICATIONS 

Thông báo in-app cho chuông Topbar; phục vụ FR-NTF-01, FR-NTF-02 và BR-25.

| Cột | Kiểu dữ liệu | Ràng buộc | Ý nghĩa / Luật |
| :-: | :-: | :-: | :-: |
| notification_id | SERIAL | PK |  |
| user_id | INT | FK → users, NOT NULL, ON DELETE CASCADE | Người nhận. |
| level | VARCHAR(16) | CHECK IN ('Info','Success','Warning','Error') | 4 mức theo BR-25; Error hiển thị nhãn "Quan trọng". |
| title | VARCHAR(200) | NOT NULL |  |
| message | TEXT | NOT NULL |  |
| link_screen | VARCHAR(10) |  | Mã SCR cần điều hướng khi bấm (FR-NTF-02). |
| is_read | BOOLEAN | DEFAULT false | Đếm badge chưa đọc. |
| created_at | TIMESTAMPTZ | DEFAULT now() |  |

### 8.3.12 Bảng SYSTEM_CONFIGS 

Tham số nghiệp vụ và SMTP, dạng khóa–giá trị để đổi không cần tái triển khai (NFR-14, BR-35).

| Cột | Kiểu dữ liệu | Ràng buộc | Ý nghĩa / Luật |
| :-: | :-: | :-: | :-: |
| config_key | VARCHAR(100) | PK | MaxBooks, LoanDays, FineRate, ReserveHours, SmtpServer, SmtpPort, SmtpSender, SmtpPasswordEnc, SmtpTls, OpenFrom, OpenTo |
| config_value | JSONB | NOT NULL; CHECK theo từng khóa | Kiểu giá trị ép bằng `jsonb_typeof`: MaxBooks, LoanDays, FineRate, ReserveHours là số > 0; các tham số số khác ≥ 0; SmtpEnableSsl là boolean. [HIỆU CHỈNH D-19] |
| description | VARCHAR(500) |  | Nhãn hiển thị trong SCR-20. |
| is_secret | BOOLEAN | NOT NULL DEFAULT FALSE | Giá trị bí mật (App Password SMTP), không trả về client. |
| updated_by | INT | FK → users | Người đổi cuối cùng. |
| updated_at | TIMESTAMPTZ | DEFAULT now() |  |

Giá trị khởi tạo: MaxBooks = 5, LoanDays = 14, FineRate = 5000, ReserveHours = 72, phí xử lý đền bù = 20000 (BR-01, BR-02, BR-05, BR-06). `SmtpPasswordEnc` lưu App Password đã mã hóa, không bao giờ trả về client (FR-CFG-02, NFR-05).

### 8.3.13 Bảng PASSWORD_RESET_OTPS 

OTP 6 chữ số khôi phục mật khẩu, hiệu lực 5 phút, dùng một lần (FR-AUTH-07, BR-31).

| Cột | Kiểu dữ liệu | Ràng buộc | Ý nghĩa / Luật |
| :-: | :-: | :-: | :-: |
| otp_id | SERIAL | PK |  |
| email | VARCHAR(100) | NOT NULL | Tham chiếu theo email vì người dùng chưa đăng nhập được. |
| otp_hash | VARCHAR(255) | NOT NULL | Lưu băm, không lưu mã gốc. |
| expires_at | TIMESTAMPTZ | NOT NULL | created_at + 5 phút. |
| is_used | BOOLEAN | DEFAULT false | Dùng một lần (BR-31). |
| attempt_count | INT | DEFAULT 0 CHECK (< 5) | Chặn đoán mã. |
| created_at | TIMESTAMPTZ | DEFAULT now() |  |

### 8.3.14 Bảng AUDIT_LOGS

Nhật ký thao tác nhạy cảm, chỉ Admin xem, không sửa/xóa (FR-CFG-03, BR-36).

| Cột | Kiểu dữ liệu | Ràng buộc | Ý nghĩa / Luật |
| :-: | :-: | :-: | :-: |
| log_id | SERIAL | PK |  |
| user_id | INT | FK → users, ON DELETE SET NULL | Người thực hiện; giữ vết cả khi user bị xóa. |
| action | VARCHAR(100) | NOT NULL | USER_LOCK, ROLE_CHANGE, CONFIG_CHANGE, FINE_COLLECT, INVENTORY_IMPORT… |
| table_name | VARCHAR(50) |  | Đối tượng bị tác động. |
| record_id | INT |  | Khóa đối tượng. |
| details | TEXT |  | Giá trị trước/sau dạng JSON. |
| created_at | TIMESTAMPTZ | DEFAULT now() |  |

### 8.3.15 Bảng REFRESH_TOKENS [BỔ SUNG D-12; không hiện thực theo D-20]

**[HIỆU CHỈNH D-20]** Bảng này không có trong schema vì hệ thống không dùng refresh token. Giữ mô tả dưới đây để lưu vết.

Lưu refresh token đã cấp cho client WPF để thu hồi khi đăng xuất, đổi mật khẩu hoặc khóa tài khoản (FR-AUTH-09). Chỉ lưu giá trị băm của token.

| Cột | Kiểu dữ liệu | Ràng buộc | Ý nghĩa / Luật |
| --- | --- | --- | --- |
| token_id | SERIAL | PK | Khóa chính. |
| user_id | INT | FK → users, ON DELETE CASCADE | Chủ sở hữu token. |
| token_hash | VARCHAR(128) | UNIQUE NOT NULL | Băm SHA-256 của refresh token; không lưu token gốc (BR-27). |
| expires_at | TIMESTAMPTZ | NOT NULL | Hết hạn sau 7 ngày kể từ lúc cấp. |
| is_revoked | BOOLEAN | NOT NULL DEFAULT FALSE | Đặt TRUE khi đăng xuất, đổi mật khẩu hoặc khóa tài khoản. |
| created_at | TIMESTAMPTZ | NOT NULL DEFAULT now() | Thời điểm cấp. |

### 8.3.16 Bảng BOOK_AUTHORS [BỔ SUNG D-21]

Liên kết nhiều–nhiều giữa sách và tác giả.

| Cột | Kiểu dữ liệu | Ràng buộc | Ý nghĩa / Luật |
| :-: | :-: | :-: | :-: |
| book_id | BIGINT | PK, FK → books ON DELETE CASCADE |  |
| author_id | BIGINT | PK, FK → authors ON DELETE RESTRICT |  |
| author_order | SMALLINT | NOT NULL DEFAULT 1, CHECK (> 0); UNIQUE (book_id, author_order) | Thứ tự tác giả hiển thị. |

### 8.3.17 Bảng EMAIL_OUTBOX [BỔ SUNG D-21]

Hàng đợi email: nghiệp vụ ghi email vào bảng trong cùng transaction, tác vụ nền gửi qua SMTP và thử lại khi lỗi (BR-11, FR-NTF-03).

| Cột | Kiểu dữ liệu | Ràng buộc | Ý nghĩa / Luật |
| :-: | :-: | :-: | :-: |
| email_id | BIGINT | PK, IDENTITY |  |
| user_id | BIGINT | FK → users ON DELETE SET NULL |  |
| to_address | VARCHAR(255) | NOT NULL |  |
| subject | VARCHAR(200) | NOT NULL |  |
| body | TEXT | NOT NULL khi status = Pending | Xóa sau khi gửi xong. |
| dedupe_key | VARCHAR(100) |  | Chống gửi trùng cho job nhắc. |
| status | VARCHAR(10) | CHECK IN ('Pending','Sent','Failed') |  |
| attempts | INT | NOT NULL DEFAULT 0, CHECK (>= 0) | Số lần đã thử gửi. |
| next_attempt_at | TIMESTAMPTZ | NOT NULL | Thời điểm thử lại kế tiếp (lùi dần 1, 5, 15, 60 phút). |
| last_error | VARCHAR(500) |  | Lỗi SMTP gần nhất. |
| created_at, sent_at | TIMESTAMPTZ | sent_at có giá trị khi và chỉ khi status = Sent |  |

## 8.4 Quan hệ giữa các bảng

| Cha | Con | Loại | On delete | Diễn giải nghiệp vụ |
| :-: | :-: | :-: | :-: | :-: |
| authors | books | 1 – n | RESTRICT | Không xóa tác giả còn sách tham chiếu. |
| categories | books | 1 – n | RESTRICT |  |
| books | book_copies | 1 – n | CASCADE | Xóa đầu sách (cứng) kéo theo bản sao — chỉ được phép khi chưa có lịch sử mượn (BR-21). |
| users | reservations | 1 – n | CASCADE | Một độc giả có nhiều đơn giữ. |
| books | reservations | 1 – n | CASCADE |  |
| book_copies | reservations | 1 – 0..1 | SET NULL | Một bản sao đang hiệu lực chỉ thuộc một đơn giữ (BR-39). |
| users | loans | 1 – n | RESTRICT | Lịch sử mượn phải được giữ ngay cả khi tài khoản bị xóa. |
| book_copies | loans | 1 – n | RESTRICT |  |
| users | loans | 1 – n (librarian_id) | SET NULL | Thủ thư lập phiếu. |
| reservations | loans | 1 – 0..1 | SET NULL | Mượn từ đơn đã xác nhận (BR-13). |
| loans | fines | 1 – 0..n | RESTRICT | Phát sinh khi quá hạn hoặc hỏng/mất. |
| books | reviews | 1 – n | CASCADE | UNIQUE(user_id, book_id). |
| users | wishlists | 1 – n | CASCADE | Quan hệ n-n users × books. |
| books | wishlists | 1 – n | CASCADE |  |
| users | notifications | 1 – n | CASCADE |  |
| users | audit_logs | 1 – n | SET NULL |  |
| users | system_configs | 1 – n (updated_by) | SET NULL |  |

## 8.5 Yêu cầu và ràng buộc dữ liệu

| ID | Yêu cầu | Priority | Business Rule |
| --- | --- | --- | --- |
| DR-01 | Users.Email là duy nhất. | High | BR-26 |
| DR-02 | Users.IdentityNumber (CCCD/Thẻ SV) và Users.UserCode là duy nhất. | High | BR-26 |
| DR-03 | Books.ISBN là duy nhất; BookCopies.Barcode là duy nhất. | High | BR-19, BR-20 |
| DR-04 | 0 ≤ AvailableCopies ≤ TotalCopies luôn được đảm bảo. | High | BR-09, BR-40 |
| DR-05 | Loans.RenewCount ≤ 1; Reviews.Rating từ 1 đến 5; Fines.Amount > 0. | High | BR-40 |
| DR-06 | Wishlist có khóa chính kép (UserId, BookId). | Medium | BR-40 |
| DR-07 | Reservations.ExpirationDate = ReservedAt + ReserveHours (mặc định 72 giờ). | High | BR-04 |
| DR-08 | Trạng thái chỉ thuộc tập giá trị hợp lệ: Reservation {Pending, Confirmed, Completed, Cancelled, Rejected, Expired}; Loan {Borrowed, Returned, Overdue}; Fine {Unpaid, Paid}; User {Active, Locked}; BookCopy {Available, Reserved, Borrowed, Withdrawn}. | High | BR-40 |
| DR-09 | Notifications.Level ∈ {Info, Success, Warning, Error}; SystemConfigs.config_value đúng kiểu theo từng khóa (số, boolean, chuỗi), kiểm bằng CHECK `jsonb_typeof`. [BỔ SUNG, nguồn SDD 6.3; HIỆU CHỈNH D-19] | Medium | BR-25, BR-35 |
| DR-10 | Tham số cấu hình nằm trong khoảng hợp lệ: MaxBooks 1–50, LoanDays 1–90, FineRate > 0, ReserveHours 1–168. [BỔ SUNG, nguồn SDD 6.6; HIỆU CHỈNH D-19] | Medium | BR-35 |
| DR-11 | Reviews duy nhất theo (UserId, BookId); comment không rỗng và ≤ 1.000 ký tự. [BỔ SUNG, nguồn SDD 6.3.9] | Medium | BR-10, BR-24 |
| DR-12 | ~~refresh_tokens.token_hash duy nhất; chỉ lưu băm; token bị thu hồi hoặc quá hạn không được chấp nhận.~~ Không áp dụng (không có refresh token). [BỔ SUNG D-12; HIỆU CHỈNH D-20] | High | BR-27, BR-41 |

### 8.5.1 Hiện thực ràng buộc trong CSDL

| ID [SRS] | Ràng buộc | Hiện thực trong CSDL | Luật |
| :-: | :-: | :-: | :-: |
| DR-01 | Users.Email duy nhất | UNIQUE (email) | BR-26 |
| DR-02 | IdentityNumber và UserCode duy nhất | UNIQUE (identity_number), UNIQUE (user_code) | BR-26 |
| DR-03 | Books.ISBN và BookCopies.Barcode duy nhất | UNIQUE (isbn), UNIQUE (barcode) | BR-19, BR-20 |
| DR-04 | 0 ≤ AvailableCopies ≤ TotalCopies | CHECK (available_copies >= 0) + kiểm tra `available_copies <= total_copies` trong transaction (PostgreSQL CHECK nhiều cột cần trigger hoặc constraint ở service layer) | BR-09, BR-40 |
| DR-05 | RenewCount ≤ 1; Rating 1–5; Fine.Amount > 0 | CHECK (renew_count <= 1), CHECK (rating BETWEEN 1 AND 5), CHECK (amount > 0) | BR-03, BR-24, BR-40 |
| DR-06 | Wishlist khóa kép (UserId, BookId) | PRIMARY KEY (user_id, book_id) | BR-40 |
| DR-07 | ExpirationDate = ReservedAt + ReserveHours | Mặc định ở tầng service khi INSERT, đọc SystemConfigs | BR-04 |
| DR-08 | Tập giá trị trạng thái đóng | CHECK … IN (…) trên users.status, book_copies.status, reservations.status, loans.status, fines.status | BR-40 |
| — | Không phạt 0 đồng | CHECK (amount > 0) | BR-40 |
| — | Không khóa tài khoản quá 5 lần | CHECK (failed_login_count <= 5) | BR-28 |
| — | OTP không dùng lần hai | is_used + expires_at kiểm tra trước khi đổi mật khẩu | BR-31 |

## 8.6 Quy tắc kiểm tra dữ liệu

- Email đúng định dạng và tồn tại UNIQUE trước khi INSERT (BR-26).

- Mật khẩu tối thiểu 8 ký tự, chỉ lưu BCrypt hash (BR-27).

- ISBN đúng định dạng 10/13 số, UNIQUE; nếu trùng thì chuyển sang thêm bản sao (BR-20).

- Barcode UNIQUE, sinh liên tiếp từ mã bắt đầu (BR-19).

- Số lượng bản sao nhập > 0; tình trạng thuộc {Good, Damaged, Lost} (FR-BOOK-03).

- Ảnh bìa JPG/PNG/WEBP và ≤ 5 MB (BR-22).

- File import .xlsx/.xls/.csv ≤ 10 MB; cột bắt buộc ISBN, Tên sách, Tác giả, Thể loại, Số bản (BR-23).

- Rating ∈ [1,5]; comment không rỗng, ≤ 1000 ký tự (BR-24).

- Reservation chỉ tạo khi available_copies ≥ 1 và độc giả không nợ phạt (BR-15).

- Loan chỉ tạo khi bản sao Available hoặc Reserved cho chính độc giả đó (BR-07).

- Fine.Amount > 0; quá hạn = ngày trễ × FineRate; hỏng/mất = 100% price + 20.000 (BR-05, BR-06).

- Trả sách tình trạng Hỏng/Mất → book_copies.status = Withdrawn và không tăng available_copies (BR-18).

- Tham số cấu hình trong khoảng hợp lệ: MaxBooks 1–50, LoanDays 1–90, FineRate > 0, ReserveHours 1–168 (BR-35).

- Staff/Admin chỉ thao tác qua API có JWT với role phù hợp (BR-32).

## 8.7 Index và hiệu năng

| Index | Trạng thái | Phục vụ | FR / NFR |
| :-: | :-: | :-: | :-: |
| idx_books_title (title) | Đã có | Tìm kiếm theo tên | FR-CAT-01 |
| idx_books_isbn (isbn) | Đã có | Tra cứu ISBN tại quầy và khi import | FR-BOOK-02, BR-20 |
| idx_book_copies_barcode (barcode) | Đã có | Quét mã vạch mượn/trả | FR-DESK-02, 04 |
| idx_loans_user_id (user_id) | Đã có | Sách đang mượn / lịch sử của độc giả | FR-LOAN-01, 02 |
| idx_loans_status (status) | Đã có | Dashboard quá hạn, job đánh dấu quá hạn | FR-RPT-01, FR-JOB-01 |
| idx_reservations_user_id | Đã có | Đơn giữ của tôi | FR-RES-03 |
| idx_fines_loan_id | Đã có | Tra phạt theo phiếu | FR-LOAN-03 |
| idx_reservations_expiration (expiration_date, status) | Đề xuất thêm | Job quét đơn hết hạn mỗi 10 phút | FR-RES-06 |
| idx_reservations_status (status) | Đề xuất thêm | Hàng đợi chờ xác nhận ở SCR-14 | FR-RES-05 |
| idx_reviews_book_id (book_id) | Đề xuất thêm | Trang chi tiết sách hiển thị review | FR-REV-01 |
| idx_notifications_user_unread (user_id, is_read) | Đề xuất thêm | Badge số chưa đọc | FR-NTF-01 |
| idx_audit_logs_created (created_at DESC) | Đề xuất thêm | Tra cứu log theo khoảng thời gian | FR-CFG-03 |
| idx_books_category_status (category_id, available_copies) | Đề xuất thêm | Lọc thể loại + trạng thái tồn kho | FR-CAT-02 |

Ghi chú hiệu năng: tìm kiếm tiếng Việt không dấu và không phân biệt hoa/thường (FR-CAT-01) cần chuẩn hóa dữ liệu — thiết kế dùng cột `search_text` sinh từ `unaccent(lower(title || ' ' || author_name || ' ' || replace(isbn,'-','')))` có index GIN, thay vì gọi hàm `unaccent()` trực tiếp trong WHERE (không dùng được index) (NFR-02).

## 8.8 Bảo mật và phân quyền ở tầng dữ liệu

Mô hình phân quyền là RBAC (Role-Based Access Control) — ba vai trò lưu trong `users.role`, kiểm tra tại server cho mọi request (BR-32, NFR-06). Bản SDD cũ ghi "ReBAC" là sai thuật ngữ.

| Lớp | Thiết kế | Yêu cầu |
| :-: | :-: | :-: |
| Xác thực | JWT Bearer 480 phút, không có refresh token, giữ trong bộ nhớ phiên của client; không có token → 401 (BR-41). [HIỆU CHỈNH D-20] | NFR-06, NFR-07 |
| Phân quyền | Policy theo role trên từng endpoint; ma trận [BR] mục 5 là nguồn chân lý. | BR-32, BR-42 |
| Mật khẩu | BCrypt work factor 12; không log, không trả về DTO. | BR-27, NFR-05 |
| Khóa tài khoản | failed_login_count ≥ 5 → status Locked; chỉ Admin mở khóa. | BR-28, BR-29 |
| OTP | Hash + expires_at 5 phút + is_used + attempt_count < 5. | BR-31 |
| SMTP secret | App Password mã hóa khi lưu, chỉ ghi không đọc lại. | FR-CFG-02, NFR-05 |
| Chống SQL injection | EF Core parameterized; không nối chuỗi SQL. | NFR-06 |
| Kiểm toán | audit_logs INSERT-only, không API sửa/xóa, chỉ Admin đọc. | BR-36 |
| Chống tranh chấp | FOR UPDATE + transaction; request sau nhận 409. | BR-38, BR-39 |

## 8.9 Đối chiếu thiết kế với schema hiện hành

**[HIỆU CHỈNH D-21]** Bảng việc G-01…G-11 của bản trước được lập theo schema cũ 11 bảng. Đối chiếu với `database/scripts/0001_init_schema.sql` hiện hành (21/12/2026):

| Mã | Hạng mục | Trạng thái |
| :-: | :-: | :-: |
| G-01 | Bảng notifications, system_configs, password_reset_otps | Đã có; thêm email_outbox và book_authors (16 bảng). |
| G-02 | reservations.status 6 giá trị (DR-08) | Đã có (Pending, Confirmed, Completed, Cancelled, Expired, Rejected). |
| G-03 | book_copies.status có Withdrawn (BR-18) | Đã có. |
| G-04 | users.status ('Active','Locked') | Đã có. |
| G-05 | users.user_code UNIQUE | Đã có (BR-33). |
| G-06 | users.failed_login_count | Đã có (FR-AUTH-03). |
| G-07 | Cột thư mục của books | Đã có (tên cột năm xuất bản là `publication_year`). |
| G-08 | reservations.book_copy_id | Đã có (BR-13, BR-39). |
| G-09 | Mã phiếu mượn, fines.collected_by, reviews UNIQUE(user, book) | Đã có. |
| G-10 | Nhiều tác giả cho một sách | Đã có bảng book_authors (n-n); books không còn cột author_id. |
| G-11 | Comment đầu file SQL | Không còn áp dụng cho script hiện hành. |
| – | refresh_tokens (DR-12) | Không có, theo D-20. |

---
<sub>[← 7. Yêu cầu giao diện bên ngoài](07-yeu-cau-giao-dien-ben-ngoai.md) | [9. Thiết kế quy trình xử lý →](09-thiet-ke-quy-trinh-xu-ly.md)</sub>
