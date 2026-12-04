<sub>[← 11. Tiêu chí chấp nhận](11-tieu-chi-chap-nhan.md) | [Phụ lục A. Bảng thuật ngữ →](phu-luc-a-bang-thuat-ngu.md)</sub>

# 12. Ma trận truy vết

## 12.1 Yêu cầu chức năng → thiết kế

Mỗi dòng ánh xạ một FR sang use case, màn hình, API hoặc cơ chế, bảng CSDL và Business Rule. Bảng này là điểm vào cho người viết test case và cho agent khi truy vết.

| FR | Use case | Màn hình | API / cơ chế | Bảng CSDL | Business Rule |
| --- | --- | --- | --- | --- | --- |
| FR-AUTH-01 | UC-01 | SCR-01 | POST /auth/login | users | BR-32 |
| FR-AUTH-02 | UC-01 | SCR-01 | POST /auth/login (401 ERR_BAD_CREDENTIALS; 403 ERR_ACCOUNT_LOCKED) | users | BR-29 |
| FR-AUTH-03 | UC-01 | SCR-01 | POST /auth/login | users.failed_login_count | BR-28 |
| FR-AUTH-04 | UC-01 | SCR-01 | —(client) | — | — |
| FR-AUTH-05 | UC-01 | SCR-01, 23 | POST /auth/logout (thu hồi refresh token) | — | BR-32 |
| FR-AUTH-06 | UC-02 | SCR-02 | POST /auth/register | users | BR-26, BR-27 |
| FR-AUTH-07 | UC-03 | SCR-03 | POST /auth/forgot-password/* | password_reset_otps | BR-31 |
| FR-AUTH-08 | UC-01 | SCR-01 | GET /system/opening-hours | system_configs | BR-37 |
| FR-ACC-01 | UC-18 | SCR-10, 22 | GET/PATCH /account/me | users | BR-26 |
| FR-ACC-02 | UC-18 | SCR-10, 22 | PUT /account/password | users | BR-27 |
| FR-USER-01 | UC-04 | SCR-19 | GET /users | users | — |
| FR-USER-02 | UC-04 | SCR-19 | POST /users | users.user_code | BR-26, BR-27, BR-33 |
| FR-USER-03 | UC-04 | SCR-19 | PATCH /users/{id}, PUT /users/{id}/role | users, audit_logs | BR-34 |
| FR-USER-04 | UC-04 | SCR-19 | PUT /users/{id}/lock/unlock | users.lock_reason | BR-29, BR-30 |
| FR-CAT-01 | UC-05 | SCR-05, 23 | GET /books?q= | books.search_text | — |
| FR-CAT-02 | UC-05 | SCR-05 | GET /books?categoryId=&status= | books.available_copies | BR-08 |
| FR-CAT-03 | UC-05 | SCR-05 | GET /books?page=&pageSize= | — | — |
| FR-CAT-04 | UC-06 | SCR-06 | GET /books/{id} | books, reviews | BR-08 |
| FR-CAT-05 | UC-05, 13 | SCR-05, 15 | (tính ở service) | books.available_copies | BR-08 |
| FR-CAT-06 | UC-05 | SCR-23 | —(client) | — | — |
| FR-RES-01 | UC-06 | SCR-06 | POST /reservations | reservations.code | BR-04, BR-11, BR-15 |
| FR-RES-02 | UC-06 | SCR-06 | POST /reservations (409) | book_copies FOR UPDATE | BR-39 |
| FR-RES-03 | UC-07 | SCR-07 | GET /reservations/me | reservations | BR-04 |
| FR-RES-04 | UC-07 | SCR-07 | DELETE /reservations/{id} | reservations, books | BR-04, BR-09 |
| FR-RES-05 | UC-16 | SCR-14 | PUT /reservations/{id}/confirm/reject | reservations.status | BR-14 |
| FR-RES-06 | UC-20 | — | ExpireReservationsJob | reservations.expiration_date | BR-04, BR-09 |
| FR-WISH-01 | UC-08 | SCR-06 | POST/DELETE /wishlist | wishlists | BR-40 |
| FR-WISH-02 | UC-08 | SCR-09 | GET /wishlist/me | wishlists | — |
| FR-REV-01 | UC-09 | SCR-06 | GET /books/{id}#reviews | reviews, books.rating_average | BR-24 |
| FR-REV-02 | UC-09 | SCR-06, 08 | POST /reviews | reviews | BR-10, BR-24 |
| FR-LOAN-01 | UC-19 | SCR-08 | GET /loans/me?state=active | loans | BR-03, BR-17 |
| FR-LOAN-02 | UC-19 | SCR-08 | GET /loans/me?state=history | loans | BR-10 |
| FR-LOAN-03 | UC-19 | SCR-08 | GET /fines/me | fines | BR-16, BR-17 |
| FR-LOAN-04 | UC-19 | SCR-04 | GET /dashboard/reader | loans, reservations, fines | BR-01 |
| FR-REN-01 | UC-12 | SCR-08 | POST /loans/{id}/renew | loans.renew_count, due_date | BR-03 |
| FR-DESK-01 | UC-10 | SCR-12 | GET /counter/reader/{userCode} | users, loans, fines | BR-07, BR-12 |
| FR-DESK-02 | UC-10 | SCR-12 | POST/DELETE /counter/scan | book_copies | BR-07, BR-12 |
| FR-DESK-03 | UC-10 | SCR-12 | POST /counter/checkout | loans, book_copies, books | BR-02, BR-09, BR-38 |
| FR-DESK-04 | UC-11 | SCR-13 | GET /counter/return/{barcode} | loans, book_copies | BR-17 |
| FR-DESK-05 | UC-11 | SCR-13 | GET …/calculation | fines | BR-05 |
| FR-DESK-06 | UC-11 | SCR-13 | POST /counter/return | fines, book_copies.status | BR-06, BR-18 |
| FR-DESK-07 | UC-11 | SCR-13 | PUT /fines/{id}/collect | fines.collected_by, audit_logs | BR-16, BR-38 |
| FR-BOOK-01 | UC-13 | SCR-15 | GET /inventory/books | books, book_copies | BR-08 |
| FR-BOOK-02 | UC-13 | SCR-16 | GET /books/isbn/{isbn}/lookup, POST /books | books.isbn | BR-20 |
| FR-BOOK-03 | UC-13 | SCR-16 | PATCH /books/{id}, POST /books/{id}/copies | book_copies.barcode | BR-19 |
| FR-BOOK-04 | UC-13 | SCR-16 | PUT/DELETE /books/{id}/cover | books.cover_image_url | BR-22 |
| FR-BOOK-05 | UC-13 | SCR-16 | POST /categories | categories | — |
| FR-BOOK-06 | UC-13 | SCR-15 | POST /inventory/import/preview/commit | books, book_copies | BR-23 |
| FR-BOOK-07 | UC-13 | SCR-15 | GET /inventory/export | books | — |
| FR-BOOK-08 | UC-13 | SCR-15 | DELETE /books/{id} | books.is_active | BR-21 |
| FR-RPT-01 | UC-14 | SCR-11 | GET /dashboard/librarian | loans, reservations, books | — |
| FR-RPT-02 | UC-14 | SCR-18 | GET /dashboard/admin | users, fines, loans | — |
| FR-RPT-03 | UC-14 | SCR-17 | GET /reports/summary | loans, fines | — |
| FR-RPT-04 | UC-14 | SCR-17 | GET /reports/loan-trend/top-books/overdue/fine-revenue | loans, books, fines | — |
| FR-RPT-05 | UC-14 | SCR-17 | POST /reports/export | — | — |
| FR-CFG-01 | UC-15 | SCR-20 | GET/PUT /config | system_configs | BR-35 |
| FR-CFG-02 | UC-15 | SCR-20 | GET/PUT /config/smtp, POST /config/smtp/test | system_configs | BR-11 |
| FR-CFG-03 | UC-15 | SCR-20 | GET /audit-logs | audit_logs | BR-36 |
| FR-NTF-01 | UC-17 | SCR-21, 23 | GET /notifications | notifications | BR-25 |
| FR-NTF-02 | UC-17 | SCR-21 | PUT /notifications/{id}/read, /read-all | notifications.is_read | BR-25 |
| FR-NTF-03 | UC-20 | — | NotificationService + SMTP | notifications | BR-11 |
| FR-JOB-01 | UC-20 | — | MarkOverdueJob | loans.status, fines | BR-17, BR-25 |
| FR-UI-01 | — | SCR-23 | —(client) | — | — |
| FR-UI-02 | UC-01 | SCR-23 | —(client) | — | BR-32 |
| FR-UI-03 | — | SCR-23 | —(client) | — | BR-45 |
| FR-UI-04 | — | Mọi màn hình | —(client) | — | — |
| FR-AUTH-09 | UC-01 | SCR-01, 23 | POST /auth/refresh, POST /auth/logout | refresh_tokens (lưu băm) [BỔ SUNG D-12] | BR-41 |
| FR-LOAN-05 | UC-19 | SCR-08 | GET /loans/me?state=active (trường provisionalFine) | loans | BR-17 |
| FR-KIO-01 | UC-01 | SCR-23 | —(client) | system_configs.KioskIdleMinutes | BR-35 |
| FR-KIO-02 | UC-01, UC-02 | SCR-01, 23 | —(client) | — | BR-32 |
| FR-KIO-03 | UC-01 | SCR-23 | —(client) | — | BR-32 |
| FR-KIO-04 | — | SCR-23 | —(client, tham số khởi động) | — | — |

## 12.2 Use case → yêu cầu chức năng (sinh tự động)

| Use case | Tên | Các FR liên quan |
| --- | --- | --- |
| UC-01 | Đăng nhập & Phân quyền | FR-AUTH-01, FR-AUTH-02, FR-AUTH-03, FR-AUTH-04, FR-AUTH-05, FR-AUTH-08, FR-AUTH-09, FR-KIO-01, FR-KIO-02, FR-KIO-03, FR-UI-02 |
| UC-02 | Đăng ký tài khoản độc giả | FR-AUTH-06, FR-KIO-02 |
| UC-03 | Khôi phục mật khẩu qua OTP | FR-AUTH-07 |
| UC-04 | Quản lý tài khoản người dùng | FR-USER-01, FR-USER-02, FR-USER-03, FR-USER-04 |
| UC-05 | Tra cứu & Lọc danh mục sách | FR-CAT-01, FR-CAT-02, FR-CAT-03, FR-CAT-05, FR-CAT-06 |
| UC-06 | Xem chi tiết sách & Đặt giữ online | FR-CAT-04, FR-RES-01, FR-RES-02 |
| UC-07 | Hủy đặt giữ sách trực tuyến | FR-RES-03, FR-RES-04 |
| UC-08 | Quản lý danh sách yêu thích | FR-WISH-01, FR-WISH-02 |
| UC-09 | Viết đánh giá & Nhận xét | FR-REV-01, FR-REV-02 |
| UC-10 | Thực hiện mượn sách tại quầy | FR-DESK-01, FR-DESK-02, FR-DESK-03 |
| UC-11 | Thực hiện trả sách & Thu phạt | FR-DESK-04, FR-DESK-05, FR-DESK-06, FR-DESK-07 |
| UC-12 | Gia hạn mượn sách online | FR-REN-01 |
| UC-13 | Quản lý danh mục sách & Kho | FR-BOOK-01, FR-BOOK-02, FR-BOOK-03, FR-BOOK-04, FR-BOOK-05, FR-BOOK-06, FR-BOOK-07, FR-BOOK-08, FR-CAT-05 |
| UC-14 | Báo cáo thống kê & Dashboard | FR-RPT-01, FR-RPT-02, FR-RPT-03, FR-RPT-04, FR-RPT-05 |
| UC-15 | Cấu hình hệ thống & Audit Log | FR-CFG-01, FR-CFG-02, FR-CFG-03 |
| UC-16 | Xác nhận / Từ chối đơn đặt giữ | FR-RES-05 |
| UC-17 | Xem & Quản lý thông báo | FR-NTF-01, FR-NTF-02 |
| UC-18 | Quản lý hồ sơ cá nhân & Đổi mật khẩu | FR-ACC-01, FR-ACC-02 |
| UC-19 | Theo dõi sách đang mượn, lịch sử & tiền phạt | FR-LOAN-01, FR-LOAN-02, FR-LOAN-03, FR-LOAN-04, FR-LOAN-05 |
| UC-20 | Xử lý tự động theo lịch | FR-JOB-01, FR-NTF-03, FR-RES-06 |

## 12.3 Business Rule → yêu cầu chức năng (sinh tự động)

| Business Rule | Các FR áp dụng |
| --- | --- |
| BR-01 | FR-LOAN-04 |
| BR-02 | FR-DESK-03 |
| BR-03 | FR-LOAN-01, FR-REN-01 |
| BR-04 | FR-RES-01, FR-RES-03, FR-RES-04, FR-RES-06 |
| BR-05 | FR-DESK-05 |
| BR-06 | FR-DESK-06 |
| BR-07 | FR-DESK-01, FR-DESK-02 |
| BR-08 | FR-CAT-02, FR-CAT-04, FR-CAT-05, FR-BOOK-01 |
| BR-09 | FR-RES-04, FR-RES-06, FR-DESK-03 |
| BR-10 | FR-REV-02, FR-LOAN-02 |
| BR-11 | FR-RES-01, FR-CFG-02, FR-NTF-03 |
| BR-12 | FR-DESK-01, FR-DESK-02 |
| BR-13 | — (ràng buộc nền, kiểm ở NFR/DR/UC) |
| BR-14 | FR-RES-05 |
| BR-15 | FR-RES-01 |
| BR-16 | FR-LOAN-03, FR-DESK-07 |
| BR-17 | FR-LOAN-01, FR-LOAN-03, FR-DESK-04, FR-JOB-01, FR-LOAN-05 |
| BR-18 | FR-DESK-06 |
| BR-19 | FR-BOOK-03 |
| BR-20 | FR-BOOK-02 |
| BR-21 | FR-BOOK-08 |
| BR-22 | FR-BOOK-04 |
| BR-23 | FR-BOOK-06 |
| BR-24 | FR-REV-01, FR-REV-02 |
| BR-25 | FR-NTF-01, FR-NTF-02, FR-JOB-01 |
| BR-26 | FR-AUTH-06, FR-ACC-01, FR-USER-02 |
| BR-27 | FR-AUTH-06, FR-ACC-02, FR-USER-02 |
| BR-28 | FR-AUTH-03 |
| BR-29 | FR-AUTH-02, FR-USER-04 |
| BR-30 | FR-USER-04 |
| BR-31 | FR-AUTH-07 |
| BR-32 | FR-AUTH-01, FR-AUTH-05, FR-UI-02, FR-KIO-02, FR-KIO-03 |
| BR-33 | FR-USER-02 |
| BR-34 | FR-USER-03 |
| BR-35 | FR-CFG-01, FR-KIO-01 |
| BR-36 | FR-CFG-03 |
| BR-37 | FR-AUTH-08 |
| BR-38 | FR-DESK-03, FR-DESK-07 |
| BR-39 | FR-RES-02 |
| BR-40 | FR-WISH-01 |
| BR-41 | FR-AUTH-09 |
| BR-42 | — (ràng buộc nền, kiểm ở NFR/DR/UC) |
| BR-43 | — (ràng buộc nền, kiểm ở NFR/DR/UC) |
| BR-44 | — (ràng buộc nền, kiểm ở NFR/DR/UC) |
| BR-45 | FR-UI-03 |

## 12.4 Thống kê số lượng yêu cầu

| Nhóm | FR gốc | FR bổ sung | Tổng |
| --- | --- | --- | --- |
| Authentication & Account | 10 | 1 | 11 |
| User Management | 4 | 0 | 4 |
| Catalog & Discovery | 6 | 0 | 6 |
| Reservation | 6 | 0 | 6 |
| Wishlist & Review | 4 | 0 | 4 |
| Reader Loan Tracking & Renewal | 5 | 1 | 6 |
| Counter Operations | 7 | 0 | 7 |
| Book & Inventory Management | 8 | 0 | 8 |
| Dashboard & Reports | 5 | 0 | 5 |
| System Configuration & Audit | 3 | 0 | 3 |
| Notifications & Scheduled Jobs | 4 | 0 | 4 |
| General User Interface | 4 | 0 | 4 |
| Kiosk (6.13) | 0 | 4 | 4 |
| **Tổng** | 66 | 6 | 72 |

Số FR gốc phải khớp "List of requirements.xlsx" và ma trận SDD gốc (66 FR); mọi FR bổ sung đều mang nhãn BỔ SUNG kèm mã quyết định ở Phụ lục B.

---
<sub>[← 11. Tiêu chí chấp nhận](11-tieu-chi-chap-nhan.md) | [Phụ lục A. Bảng thuật ngữ →](phu-luc-a-bang-thuat-ngu.md)</sub>
