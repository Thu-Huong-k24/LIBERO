# LIBERO.Contracts — Bảng ánh xạ endpoint ↔ DTO (hợp đồng FE/BE)

## Phiên bản có hiệu lực

**`LIBERO.Contracts` v2.3.0** (30/12/2026) là hợp đồng duy nhất mà FE agent và BE agent phải tuân theo. Số phiên bản có ở `LIBERO.Contracts.csproj` (`<Version>`) và `ContractVersion.Current`. Mọi thay đổi sau này phải ghi vào `CONTRACT_CHANGELOG.md` và tăng phiên bản; agent không tự đổi DTO, route, mã lỗi hay quy tắc nghiệp vụ.

> **Hoàn thành hợp đồng ≠ đã triển khai/kiểm thử.** Tất cả endpoint dưới đây ở trạng thái *chưa triển khai*; chưa có test nào được chạy. Trạng thái triển khai chỉ được đổi sang *đã triển khai* khi có code BE và test đạt (xem `PARALLEL_WORK_HANDOFF.md` §Tiêu chí).
> Route/quyền lấy từ SDD §4 (cột **Nguồn** = SDD); **ĐỀ XUẤT** = do contract thêm (Provisional). Mã `D-xx` xem `ARCHITECTURE_DECISIONS.md`. Chi tiết yêu cầu ↔ contract: `CONTRACT_TRACEABILITY_MATRIX.md`.

## 1. Danh mục endpoint (57 endpoint: 48 theo SDD §4, 9 đề xuất)

| # | Method | Route | Quyền | Nguồn | Request | Response | Lỗi (HTTP + `Code`) | Phase BE | Trạng thái BE | Quyết định |
|---|---|---|---|---|---|---|---|---|---|---|
| 1 | POST | `/api/auth/login` | Public | SDD | LoginRequest | LoginResponse | 401 INVALID_CREDENTIALS; 403 ACCOUNT_LOCKED | 1 | Đã triển khai | D-A3, D-12 |
| 2 | POST | `/api/auth/register` | Public | SDD | RegisterRequest | UserDto (201) | 400 VALIDATION_FAILED; 409 DUPLICATE_EMAIL / DUPLICATE_IDENTITY_NUMBER | 1 | Đã triển khai |  |
| 3 | POST | `/api/auth/forgot-password` | Public | SDD | ForgotPasswordRequest | 200 trống | 400; 404 (email không tồn tại, UC-03 3a) | 1 | Đã triển khai |  |
| 4 | POST | `/api/auth/verify-otp` | Public | SDD | VerifyOtpRequest | 200 trống | 400 INVALID_OTP (+FieldErrors.Otp) | 1 | Đã triển khai | D-11 |
| 5 | POST | `/api/auth/reset-password` | Public | SDD | ResetPasswordRequest | 200 trống | 400 INVALID_OTP / VALIDATION_FAILED | 1 | Đã triển khai | D-11 |
| 6 | GET | `/api/me` | All | SDD | — | UserDto | 401 | 1 | Đã triển khai |  |
| 7 | PUT | `/api/me` | All | SDD | UpdateProfileRequest | UserDto | 400; 409 DUPLICATE_EMAIL | 1 | Đã triển khai | D-09 |
| 8 | PUT | `/api/me/password` | All | SDD | ChangePasswordRequest | 200 trống | 400; 409 WRONG_CURRENT_PASSWORD | 1 | Đã triển khai | D-09 |
| 9 | GET | `/api/admin/users` | Admin | SDD | UserSearchQuery | PagedResult<AdminUserDto> | 401; 403 | 1 | Đã triển khai |  |
| 10 | POST | `/api/admin/users` | Admin | SDD | CreateUserRequest | AdminUserDto (201) | 400; 409 DUPLICATE_EMAIL | 1 | Đã triển khai |  |
| 11 | PUT | `/api/admin/users/{id}` | Admin | SDD | UpdateUserRequest | AdminUserDto | 400; 404; 409 DUPLICATE_EMAIL | 1 | Đã triển khai |  |
| 12 | PUT | `/api/admin/users/{id}/lock` | Admin | SDD | SetUserLockRequest | AdminUserDto | 400; 404; 409 CANNOT_LOCK_SELF | 1 | Đã triển khai |  |
| 13 | GET | `/api/books/search` | Reader, Librarian | SDD | BookSearchQuery | PagedResult<BookSummaryDto> | 401 | 1 | Đã triển khai |  |
| 14 | GET | `/api/books/{id}` | Reader, Librarian | SDD | — | BookDetailDto | 401; 404 | 1 | Đã triển khai | D-22 |
| 15 | GET | `/api/books/lookup?isbn=` | Librarian | SDD | BookLookupQuery | BookLookupResultDto | 400; 404; 409 BOOK_UNAVAILABLE (ForCheckout) | 1 | Đã triển khai | D-03, D-05 |
| 16 | POST | `/api/books` | Librarian | SDD | CreateBookRequest | BookDetailDto (201) | 400; 409 DUPLICATE_ISBN / DUPLICATE_BARCODE | 1 | Đã triển khai | D-06, D-25 |
| 17 | PUT | `/api/books/{id}` | Librarian | SDD | UpdateBookRequest | BookDetailDto | 400; 404; 409 DUPLICATE_BARCODE | 1 | Đã triển khai | D-06 |
| 18 | POST | `/api/books/import` | Librarian | SDD | (multipart file) | BookImportCommitRequest | BookImportPreviewDto | BookImportResultDto | 400; 413 (>10 MB) | 3 | Chưa triển khai | D-08, D-25 |
| 19 | GET | `/api/books/export` | Librarian | SDD | BookExportQuery | File tải xuống | 401; 403 | 3 | Chưa triển khai | D-08 |
| 20 | GET | `/api/categories` | Reader, Librarian | SDD | — | CategoryDto[] | 401 | 1 | Đã triển khai | D-06 |
| 21 | POST | `/api/reservations` | Reader | SDD | CreateReservationRequest | ReservationDto (201) | 401; 403 ACCOUNT_LOCKED; 404; 409 READER_HAS_UNPAID_FINES / BOOK_UNAVAILABLE / DUPLICATE_RESERVATION / CONCURRENCY_CONFLICT | 1 | Đã triển khai |  |
| 22 | GET | `/api/reservations/mine` | Reader | SDD | ReservationSearchQuery | PagedResult<ReservationDto> | 401 | 1 | Đã triển khai |  |
| 23 | DELETE | `/api/reservations/{id}/cancel` | Reader | SDD | — | ReservationDto | 401; 403 (đơn người khác); 404; 409 RESERVATION_NOT_ACTIONABLE | 1 | Đã triển khai | D-10 |
| 24 | GET | `/api/reservations` | Librarian | SDD | ReservationSearchQuery | PagedResult<ReservationDto> | 401; 403 | 1 | Đã triển khai |  |
| 25 | PUT | `/api/reservations/{id}/confirm` | Librarian | SDD | — | ReservationDto | 401; 403; 404; 409 RESERVATION_NOT_ACTIONABLE | 1 | Đã triển khai |  |
| 26 | PUT | `/api/reservations/{id}/reject` | Librarian | SDD | — | ReservationDto | 401; 403; 404; 409 RESERVATION_NOT_ACTIONABLE | 1 | Đã triển khai |  |
| 27 | POST | `/api/wishlist/{bookId}` | Reader | SDD | — | 200/204 trống | 401; 404 | 2 | Đã triển khai |  |
| 28 | DELETE | `/api/wishlist/{bookId}` | Reader | SDD | — | 200/204 trống | 401; 404 | 2 | Đã triển khai |  |
| 29 | GET | `/api/wishlist` | Reader | SDD | PagedQuery | PagedResult<BookSummaryDto> | 401 | 2 | Đã triển khai |  |
| 30 | GET | `/api/books/{id}/reviews` | Reader, Librarian | SDD | PagedQuery | PagedResult<ReviewDto> | 401; 404 | 2 | Đã triển khai |  |
| 31 | POST | `/api/books/{id}/reviews` | Reader | SDD | CreateReviewRequest | ReviewDto (201) | 400; 404; 409 REVIEW_NOT_ALLOWED | 2 | Đã triển khai |  |
| 32 | GET | `/api/readers/{code}/eligibility` | Librarian | SDD | — | ReaderEligibilityDto | 401; 403; 404; 409 (mã BR-07) | 1 | Đã triển khai | D-04 |
| 33 | POST | `/api/loans` | Librarian | SDD | CreateLoansRequest | CreateLoansResponse (201) | 400; 404; 409 LOAN_LIMIT_EXCEEDED / COPY_NOT_AVAILABLE / READER_HAS_UNPAID_FINES / ACCOUNT_LOCKED / CONCURRENCY_CONFLICT | 1 | Đã triển khai | D-03 |
| 34 | GET | `/api/loans/by-barcode/{barcode}` | Librarian | SDD | — | LoanReturnPreviewDto | 401; 403; 404 | 1 | Đã triển khai |  |
| 35 | POST | `/api/loans/{id}/return` | Librarian | SDD | ReturnLoanRequest | ReturnLoanResponse | 400; 404; 409 LOAN_ALREADY_RETURNED | 1 | Đã triển khai | D-01 |
| 36 | GET | `/api/loans/mine` | Reader | SDD | MyLoansQuery | PagedResult<LoanDto> | 401 | 1 | Đã triển khai |  |
| 37 | POST | `/api/loans/{id}/renew` | Reader | SDD | — | LoanDto | 401; 403; 404; 409 RENEWAL_LIMIT_REACHED / LOAN_OVERDUE / READER_HAS_UNPAID_FINES / BOOK_RESERVED_BY_OTHERS | 1 | Đã triển khai |  |
| 38 | GET | `/api/fines/mine` | Reader | SDD | PagedQuery | PagedResult<FineDto> | 401 | 1 | Đã triển khai |  |
| 39 | GET | `/api/dashboard` | All | SDD | — | DashboardDto | 401 | 2 | Đã triển khai |  |
| 40 | GET | `/api/reports/summary` | Librarian, Admin | SDD | ReportSummaryQuery | ReportSummaryDto | 401; 403 | 2 | Đã triển khai | D-14 |
| 41 | GET | `/api/reports/export` | Librarian, Admin | SDD | ReportExportQuery | File tải xuống | 401; 403; 500 (lỗi tạo file) | 3 | Chưa triển khai | D-14 |
| 42 | GET | `/api/admin/config` | Admin | SDD | — | SystemConfigDto | 401; 403 | 1 (đọc) | Đã triển khai |  |
| 43 | PUT | `/api/admin/config` | Admin | SDD | UpdateSystemConfigRequest | SystemConfigDto | 400; 403 | 3 | Đã triển khai |  |
| 44 | POST | `/api/admin/config/smtp-test` | Admin | SDD | — (không body) | 200 trống | 401; 403; 502 SMTP_TEST_FAILED | 3 | Đã triển khai | D-15 |
| 45 | GET | `/api/admin/audit-logs` | Admin | SDD | PagedQuery | PagedResult<AuditLogDto> | 401; 403 | 3 | Đã triển khai | D-16 |
| 46 | GET | `/api/notifications` | All | SDD | NotificationQuery | NotificationListDto | 401 | 2 | Đã triển khai | D-17 |
| 47 | PUT | `/api/notifications/{id}/read` | All | SDD | — | 200 trống | 401; 404 | 2 | Đã triển khai |  |
| 48 | PUT | `/api/notifications/read-all` | All | SDD | — | 200 trống | 401 | 2 | Đã triển khai |  |
| 49 | GET | `/api/public/opening-hours` | Public | ĐỀ XUẤT | — | LibraryHoursDto | — | 3 | Đã triển khai | D-13 |
| 50 | GET | `/api/books/inventory/stats` | Librarian | ĐỀ XUẤT | — | InventoryStatsDto | 401; 403 | 1 | Đã triển khai | D-07 |
| 51 | GET | `/api/books/{id}/loans` | Librarian | ĐỀ XUẤT | PagedQuery | PagedResult<LoanDto> | 401; 403; 404 | 2 | Chưa triển khai | D-21 |
| 52 | POST | `/api/books/{id}/cover` | Librarian | ĐỀ XUẤT | (multipart `file`) | BookDetailDto | 400 (loại/ >5 MB); 401; 403; 404 | 2 | Đã triển khai | D-08 |
| 53 | GET | `/api/books/import/template` | Librarian | ĐỀ XUẤT | — | File tải xuống (.xlsx) | 401; 403 | 3 | Chưa triển khai | D-08 |
| 54 | GET | `/api/fines` | Librarian | ĐỀ XUẤT | FineSearchQuery | PagedResult<FineDto> | 401; 403 | 1 | Đã triển khai | D-01 |
| 55 | PUT | `/api/fines/{id}/collect` | Librarian | ĐỀ XUẤT | — | FineDto | 401; 403; 404; 409 FINE_ALREADY_PAID | 1 | Đã triển khai | D-01 |
| 56 | GET | `/api/books/{id}/copies` | Librarian | ĐỀ XUẤT | — | BookCopyDto[] | 401; 403; 404 | 3 | Đã triển khai | SYS-DF06 |
| 57 | PUT | `/api/books/copies/{barcode}` | Librarian | ĐỀ XUẤT | UpdateBookCopyRequest | BookCopyDto | 400; 401; 403; 404; 409 COPY_NOT_AVAILABLE | 3 | Đã triển khai | SYS-DF06 |

## 2. Validation và quy tắc nghiệp vụ chính theo endpoint

| # | Endpoint | Validation / quy tắc nghiệp vụ |
|---|---|---|
| 1 | POST `/api/auth/login` | Identifier = email hoặc UserCode. 5 lần sai liên tiếp → khóa (BR-28); thành công reset bộ đếm; Locked không đăng nhập (BR-29). |
| 2 | POST `/api/auth/register` | Email hợp lệ ≤100; IdentityNumber bắt buộc ≤20; Password ≥8 (BR-27); vai trò luôn Reader, trạng thái Active; UserCode do server sinh (BR-26). |
| 3 | POST `/api/auth/forgot-password` | Tạo OTP 6 số, hiệu lực 5 phút, gửi qua SMTP (BR-31). |
| 4 | POST `/api/auth/verify-otp` | OTP khớp `^\d{6}$`, đúng email, chưa hết hạn, chưa dùng; giới hạn số lần thử (BE). |
| 5 | POST `/api/auth/reset-password` | Phải kiểm lại OTP (không có token trung gian); NewPassword ≥8; OTP chỉ dùng một lần. |
| 6 | GET `/api/me` | Chỉ trả hồ sơ của người trong token. |
| 7 | PUT `/api/me` | FullName ≤100; Phone ≤15; Email tùy chọn (null = giữ). Không đổi Role/Status/IdentityNumber/UserCode. |
| 8 | PUT `/api/me/password` | NewPassword ≥8; 'nhập lại' kiểm ở client. |
| 9 | GET `/api/admin/users` | Query khớp mã/họ tên/email; lọc Role, Status; phân trang server. |
| 10 | POST `/api/admin/users` | TemporaryPassword ≥8; UserCode sinh theo vai trò (AD/NV/…); `SendActivationEmail` gửi mail (BR-33). Ghi Audit. |
| 11 | PUT `/api/admin/users/{id}` | Đổi Role ghi Audit (BR-34, BR-36). Không tự đổi vai trò của chính mình (D-13) và không đổi vai trò Độc giả còn phiếu chưa trả, đơn giữ đang mở hoặc phạt chưa thu (D-14): cả hai trả **400** kèm `FieldErrors.Role` (hợp đồng chưa có mã 409 riêng; cần đổi thì thêm mã vào Contracts). Token cũ bị 401 ở request kế tiếp (BR-34). Không đổi gì thật thì 200, không ghi Audit. |
| 12 | PUT `/api/admin/users/{id}/lock` | Khóa bắt buộc `Reason` ≤255 (BR-30); mở khóa reset bộ đếm đăng nhập sai; ghi Audit. Tự khóa → 409 `CANNOT_LOCK_SELF`. Khóa tài khoản đã khóa / mở khóa tài khoản đang hoạt động: 200, không đổi gì, không ghi Audit (giữ lý do khóa ban đầu). |
| 13 | GET `/api/books/search` | Query tên/tác giả/ISBN (bỏ dấu gạch)/ký hiệu, không phân biệt dấu & hoa thường; Status theo BR-08; sách `IsActive=false` ẩn với Reader. |
| 14 | GET `/api/books/{id}` | Reader nhận `IsWishlisted`, `CanReview`; vai trò khác để null. |
| 15 | GET `/api/books/lookup?isbn=` | Đúng một trong Isbn/Barcode. `ForCheckout`+`UserCode` chỉ với Isbn: chọn bản sao cho mượn (ưu tiên bản đã giữ cho độc giả). |
| 16 | POST `/api/books` | CopyCount ≥1; StartBarcode sinh CopyCount mã liên tiếp (BR-19); tác giả/thể loại tìm-hoặc-tạo theo tên; Audit 'Nhập kho'. |
| 17 | PUT `/api/books/{id}` | AdditionalCopies ≥0, cần StartBarcode khi >0; `IsActive=false` thay cho xóa (BR-21); ISBN không đổi. |
| 18 | POST `/api/books/import` | `mode=preview`: không ghi DB, kiểm từng dòng (BR-23). `mode=commit`: nhập các dòng hợp lệ trong transaction; Audit 'Import'. |
| 19 | GET `/api/books/export` | Format Excel/Csv; `ApplyFilters` dùng Query/CategoryId/Status; Columns ⊂ `BookExportColumns`; Audit 'Export'. |
| 20 | GET `/api/categories` | Danh sách đầy đủ (~30). Không có CRUD thể loại. |
| 21 | POST `/api/reservations` | Transaction + khóa hàng; giữ một bản Available → `Reserved`, AvailableCopies −1; hạn = ReservedAt + ReserveHours (BR-04, 09, 15, 38, 39); gửi email (BR-11). |
| 22 | GET `/api/reservations/mine` | Chỉ đơn của người trong token. |
| 23 | DELETE `/api/reservations/{id}/cancel` | Chỉ chủ đơn; chỉ Pending/Confirmed; → `Cancelled`, bản sao → `Available`, AvailableCopies +1 (BR-04, 09, 38). |
| 24 | GET `/api/reservations` | Mặc định mới nhất trước; lọc Status. |
| 25 | PUT `/api/reservations/{id}/confirm` | Pending → Confirmed (BR-14); gửi thông báo. |
| 26 | PUT `/api/reservations/{id}/reject` | Pending → Rejected; bản sao → Available, +1; thông báo độc giả (BR-14, BR-09). |
| 27 | POST `/api/wishlist/{bookId}` | Cặp (UserId, BookId) duy nhất; thêm trùng bỏ qua (UC-08 [E2], BR-40). |
| 28 | DELETE `/api/wishlist/{bookId}` | Xóa không tồn tại = 204. |
| 29 | GET `/api/wishlist` | Chỉ của người trong token. |
| 30 | GET `/api/books/{id}/reviews` | Mới nhất trước. |
| 31 | POST `/api/books/{id}/reviews` | Rating 1–5; Comment bắt buộc ≤1000 (BR-24); chỉ độc giả đã mượn và trả sách (BR-10); cập nhật `RatingAverage`. |
| 32 | GET `/api/readers/{code}/eligibility` | Kiểm theo thứ tự: Locked → nợ phạt → quá hạn → hạn mức (BR-07, 12). Không đủ → 409 + `Code` + `Message`. |
| 33 | POST `/api/loans` | Một transaction cho cả phiếu: khóa các bản sao, kiểm BR-07/01, mỗi bản → `Borrowed`, AvailableCopies −1 (bản `Reserved` cho đúng độc giả thì hoàn tất đơn, BR-13); DueDate = nay + LoanDays (BR-02); Audit. |
| 34 | GET `/api/loans/by-barcode/{barcode}` | Tìm phiếu đang mở (Borrowed/Overdue) của bản sao; tính phạt tạm tính (BR-17) và đền bù (BR-06). |
| 35 | POST `/api/loans/{id}/return` | Transaction: Good → bản sao `Available`, +1; Damaged/Lost → bản sao `Withdrawn`, không +1 (BR-18); tạo Fine quá hạn và/hoặc đền bù (BR-05/06); `CashCollected=true` → Fine `Paid`, ghi PaidAt/CollectedBy, Audit (BR-16); false → `Unpaid`. |
| 36 | GET `/api/loans/mine` | Chỉ của người trong token; OnlyActive; `CanRenew` theo BR-03. |
| 37 | POST `/api/loans/{id}/renew` | Chủ phiếu; điều kiện BR-03 (1)–(4); DueDate +7 ngày, RenewCount = 1; transaction. |
| 38 | GET `/api/fines/mine` | Chỉ của người trong token. |
| 39 | GET `/api/dashboard` | Trả đúng một phần theo vai trò trong token. |
| 40 | GET `/api/reports/summary` | Range ∈ Last3Months/Last6Months/ThisYear; kỳ rỗng → KPI 0 và danh sách rỗng (UC-14 [E1]). |
| 41 | GET `/api/reports/export` | Format Pdf/Excel; các cờ Include*; Audit 'Export'. |
| 42 | GET `/api/admin/config` | Không bao giờ trả App Password (`IsAppPasswordSet`). |
| 43 | PUT `/api/admin/config` | Ít nhất một nhóm; số dương; hiệu lực cho giao dịch sau, không hồi tố (BR-35); App Password mã hóa; Audit 'Đổi cấu hình'. |
| 44 | POST `/api/admin/config/smtp-test` | Gửi email thử tới Admin đang đăng nhập bằng cấu hình đã lưu. |
| 45 | GET `/api/admin/audit-logs` | Chỉ đọc, mới nhất trước; không sửa/xóa (BR-36). |
| 46 | GET `/api/notifications` | Chỉ của người trong token; `UnreadOnly`; `UnreadCount` tổng. |
| 47 | PUT `/api/notifications/{id}/read` | Chỉ chủ thông báo; idempotent. |
| 48 | PUT `/api/notifications/read-all` | Đánh dấu tất cả của người dùng. |
| 49 | GET `/api/public/opening-hours` | Không cần token (hiển thị trước đăng nhập, BR-37). |
| 50 | GET `/api/books/inventory/stats` | Đếm toàn kho: Total, Available, Borrowed+Reserved, Damaged, Lost. |
| 51 | GET `/api/books/{id}/loans` | Lịch sử mượn của một đầu sách, mới nhất trước. |
| 52 | POST `/api/books/{id}/cover` | JPG/PNG/WEBP ≤5 MB (BR-22); 'Ảnh vượt quá 5 MB'. |
| 53 | GET `/api/books/import/template` | Mẫu 5 cột bắt buộc (+ cột tùy chọn Mã vạch bắt đầu). |
| 54 | GET `/api/fines` | Lọc UserCode, Status; mới nhất trước. |
| 55 | PUT `/api/fines/{id}/collect` | Unpaid → Paid; ghi PaidAt/CollectedBy; Audit 'Thu phạt'; transaction (BR-16, 36, 38). |
| 56 | GET `/api/books/{id}/copies` | Danh sách bản sao vật lý của đầu sách (kèm vị trí, ghi chú), sắp theo `BookCopyId`. |
| 57 | PUT `/api/books/copies/{barcode}` | Cập nhật tình trạng (`Good`/`MinorDamage`/`Damaged`/`Lost`) và/hoặc vị trí kệ, ghi chú bản sao lẻ; không sửa tình trạng bản đang `Borrowed`/`Reserved` (`409 COPY_NOT_AVAILABLE`); hỏng/mất bắt buộc có `Notes` và cập nhật `AvailableCopies` (BR-09, BR-18, BR-36, BR-38). |

Ngoài bảng: **mọi** endpoint (trừ login, register, quên mật khẩu và giờ mở cửa) cần JWT hợp lệ → thiếu/sai/hết hạn = 401; sai vai trò = 403 (BR-32, BR-41, BR-42); tài khoản `Locked` = 403 `ACCOUNT_LOCKED` (D-27); không có bản ghi = 404 (BR-43).

## 3. Quy ước chung

| Chủ đề | Quy ước | Căn cứ |
|---|---|---|
| Lỗi | Mọi 4xx/502 trả `ApiError { Status, Message, Code?, FieldErrors? }`; `Code` ∈ `ApiErrorCodes` | BR-41…45, D-02 |
| Giới hạn tần suất | Endpoint công khai về xác thực (đăng nhập, OTP, quên mật khẩu) có thể trả **429** `ApiError { Status = 429, Message }` **không có `Code`** kèm header `Retry-After` (giây). Không thêm mã vào `ApiErrorCodes`; client xử lý theo HTTP 429. Hợp đồng v2.1.0 không đổi. | BR-28, BR-31, D-31 |
| 400 | `FieldErrors`: tên trường (PascalCase như DTO) → danh sách thông báo; FE hiển thị cạnh ô nhập | BR-45 |
| 401/403/404 | Chỉ cần HTTP + `Message`; khóa tài khoản dùng 403 `ACCOUNT_LOCKED` | BR-29, 41–43 |
| 409 | Vi phạm luật nghiệp vụ; `Message` tiếng Việt theo BR, `Code` để FE phân nhánh | BR-44 |
| Thành công | Không envelope: trả thẳng DTO; không body → 200/204 | SDD §4 |
| Phân trang | Query `Page` (từ 1), `PageSize` (mặc định 8); `PagedResult<T>` | NFR-04 |
| Sắp xếp | Không tham số sắp xếp (prototype không có); thứ tự mặc định ghi ở §2 | prototype |
| JSON | camelCase; enum là chuỗi PascalCase (`JsonStringEnumConverter` trên từng enum); `required` = luôn có trong response | DR-08 |
| Thời gian | `DateTimeOffset` UTC; hiển thị đổi sang giờ địa phương | D-19 |
| Tiền | `decimal`, VNĐ, không làm tròn thêm | SDD |
| File tải xuống | Phản hồi nhị phân, `Content-Disposition: attachment` | UC-13, UC-14 |
| Upload | `multipart/form-data`, trường `file` | BR-22, BR-23 |
| Bí mật | Không DTO phản hồi nào chứa mật khẩu/hash/OTP; `LoginResponse.AccessToken` là ngoại lệ duy nhất | NFR-05 |
| Danh tính | Lấy từ JWT; request không nhận UserId | NFR-06 |

## 4. Mô hình Book và BookCopy

- `Book` (đầu sách, thư mục): `BookSummaryDto`/`BookDetailDto`; `TotalCopies`, `AvailableCopies` là số tổng hợp, không phải cột người dùng nhập (BR-09).
- `BookCopy` (bản sao vật lý, có `Barcode` duy nhất): `BookCopyDto` với `Status` (`Available/Reserved/Borrowed/Withdrawn`) và `ConditionStatus` (`Good/MinorDamage/Damaged/Lost`). `LoanDto.BookCopyId/Barcode`, `ReservationDto.CopyBarcode` luôn trỏ tới bản sao cụ thể.
- Mỗi phiếu mượn (`Loan`) = một bản sao. Barcode định danh bản sao; ISBN định danh đầu sách.

## 5. Chuyển trạng thái và vùng đồng thời

**Bản sao (BookCopy.Status)**

| Từ | Sang | Sự kiện | Hiệu ứng tồn kho | Luật |
|---|---|---|---|---|
| Available | Reserved | Đặt giữ thành công | Available −1 | BR-04, 09, 15 |
| Reserved | Available | Hủy / Từ chối / Hết hạn đơn | Available +1 | BR-04, 09, 14 |
| Reserved | Borrowed | Mượn từ đơn Confirmed của đúng độc giả | 0 (đã trừ khi đặt) | BR-13 |
| Available | Borrowed | Mượn tại quầy | Available −1 | BR-09 |
| Borrowed | Available | Trả, tình trạng Good | Available +1 | BR-09 |
| Borrowed | Withdrawn | Trả với Damaged hoặc Lost | Không cộng lại | BR-18 |
| Available | Withdrawn | Thủ thư ghi nhận bản sao hỏng hoặc mất (`PUT /api/books/copies/{barcode}`) | Available −1 | BR-09, 18 |
| Withdrawn | Available | Thủ thư khôi phục bản sao về Tốt (`PUT /api/books/copies/{barcode}`) | Available +1 | BR-09, 18 |

**Đơn đặt giữ (ReservationStatus):** Pending → Confirmed (thủ thư) · Pending → Rejected (thủ thư) · Pending/Confirmed → Cancelled (độc giả) · Pending/Confirmed → Expired (job, sau ReserveHours) · Confirmed → Completed (khi lập phiếu mượn). Trạng thái cuối không chuyển tiếp (409 `RESERVATION_NOT_ACTIONABLE`).

**Phiếu mượn (LoanStatus):** Borrowed → Overdue (job, khi quá DueDate) · Borrowed/Overdue → Returned (trả). Gia hạn: `RenewCount` 0 → 1, DueDate +7 ngày, chỉ khi Borrowed (chưa quá hạn).

**Khoản phạt (FineStatus):** tạo khi trả sách ở `Unpaid` hoặc `Paid` (nếu thu ngay, BR-16); Unpaid → Paid qua `PUT /api/fines/{id}/collect` (D-01). Phạt quá hạn = số ngày lịch trễ × FineRate (BR-05/17); đền bù = 100% giá + 20.000 ₫ (BR-06); một phiếu có thể có cả hai khoản.

**Giao dịch và khóa (BR-38, BR-39).** Các thao tác sau chạy trong **một transaction** và khóa hàng bản sao (`SELECT … FOR UPDATE`, PostgreSQL): đặt giữ, hủy/từ chối/hết hạn đơn, lập phiếu mượn (cả phiếu), trả sách, thu phạt, gia hạn. Khóa các bản sao theo thứ tự `BookCopyId` tăng dần để tránh deadlock. Request đến sau nhận 409 `CONCURRENCY_CONFLICT` (hoặc `COPY_NOT_AVAILABLE` khi bản sao đã `Borrowed`/`Reserved` cho người khác) với thông báo của BR-39. Không có bước giữ chỗ khi quét ISBN/barcode ở quầy; xung đột chỉ phát sinh lúc xác nhận.

## 6. Danh sách kiểu (90 kiểu)

- **Admin** (7): `AuditLogDto`, `BusinessParametersDto`, `SmtpSettingsDto`, `SystemConfigDto`, `UpdateBusinessParametersRequest`, `UpdateSmtpSettingsRequest`, `UpdateSystemConfigRequest`
- **Auth** (6): `ForgotPasswordRequest`, `LoginRequest`, `LoginResponse`, `RegisterRequest`, `ResetPasswordRequest`, `VerifyOtpRequest`
- **Books** (22): `BookAvailabilityStatus` *(enum)*, `BookCopyDto`, `BookDetailDto`, `BookExportColumns`, `BookExportFormat` *(enum)*, `BookExportQuery`, `BookImportCommitRequest`, `BookImportPreviewDto`, `BookImportResultDto`, `BookImportRowDto`, `BookLookupQuery`, `BookLookupResultDto`, `BookSearchQuery`, `BookSummaryDto`, `BookWriteRequestBase`, `CategoryDto`, `CopyCondition` *(enum)*, `CopyStatus` *(enum)*, `CreateBookRequest`, `InventoryStatsDto`, `UpdateBookCopyRequest`, `UpdateBookRequest`
- **Common** (7): `ApiError`, `ApiErrorCodes`, `ContractVersion`, `LibraryHoursDto`, `PagedQuery`, `PagedResult`, `ValidationLimits`
- **Dashboard** (4): `AdminDashboardDto`, `DashboardDto`, `LibrarianDashboardDto`, `ReaderDashboardDto`
- **Loans** (14): `CreateLoansRequest`, `CreateLoansResponse`, `FineDto`, `FineSearchQuery`, `FineStatus` *(enum)*, `FineType` *(enum)*, `LoanDto`, `LoanReturnPreviewDto`, `LoanStatus` *(enum)*, `MyLoansQuery`, `ReaderEligibilityDto`, `ReturnCondition` *(enum)*, `ReturnLoanRequest`, `ReturnLoanResponse`
- **Notifications** (5): `NotificationDto`, `NotificationListDto`, `NotificationQuery`, `NotificationTargets`, `NotificationType` *(enum)*
- **Reports** (9): `KpiDto`, `MonthlyFinePointDto`, `MonthlyTrendPointDto`, `ReportExportFormat` *(enum)*, `ReportExportQuery`, `ReportRange` *(enum)*, `ReportSummaryDto`, `ReportSummaryQuery`, `TopBookDto`
- **Reservations** (4): `CreateReservationRequest`, `ReservationDto`, `ReservationSearchQuery`, `ReservationStatus` *(enum)*
- **Reviews** (2): `CreateReviewRequest`, `ReviewDto`
- **Users** (10): `AdminUserDto`, `ChangePasswordRequest`, `CreateUserRequest`, `SetUserLockRequest`, `UpdateProfileRequest`, `UpdateUserRequest`, `UserDto`, `UserRole` *(enum)*, `UserSearchQuery`, `UserStatus` *(enum)*

Tổng: 90 kiểu (14 enum).
