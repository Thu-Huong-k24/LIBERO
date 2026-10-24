# LIBERO.Contracts — Ma trận truy vết (Traceability Matrix)

> Phiên bản hợp đồng: **LIBERO.Contracts v2.1.0** (cập nhật 24/10/2026, thay v2.0). Nguồn requirement: `06_List_of_Requirements_LIBERO.xlsx` (đã đọc trực tiếp từng dòng), `04_Usecase_Specification`, `03_Business_Rule_Specification`, `05_SDD` §3–§4, `07_TestPlan`, `01_Vision_and_Scope`.
> **Trạng thái contract:** `Complete` = đủ căn cứ cho request/response/validation/quyền/lỗi; `Missing` = có yêu cầu nhưng chưa có endpoint/contract trong tài liệu; `Needs clarification` = còn thiếu căn cứ để chốt (sau v2.1 không còn mục nào; xem `ARCHITECTURE_DECISIONS.md` cho các mục `Provisional`); `Internal processing` = xử lý nội bộ/UI, không cần API công khai.
> **Hoàn tất ≠ đã triển khai:** chưa có endpoint BE nào được triển khai. `Complete` chỉ nói hợp đồng dữ liệu đủ căn cứ, không nói nghiệp vụ đã được kiểm chứng.
> **Phase** là thứ tự triển khai BE đề xuất (xem mục 5), không phải thứ tự tạo contract.

## 1. Yêu cầu chức năng (FR) và yêu cầu dữ liệu/phi chức năng

### 1.1 Functional (FR)

| Requirement ID | Tên / mô tả | Nhóm | Endpoint & method | Request DTO | Response DTO | Validation | Quyền | Lỗi | Trạng thái contract | Phase BE | Ghi chú / quyết định |
|---|---|---|---|---|---|---|---|---|---|---|---|
| **FR-AUTH-01** | Đăng nhập bằng Email hoặc Mã người dùng và mật khẩu; cấp JWT; điều hướng đến Trang chủ/Tổng quan theo vai trò. | Authentication | POST /api/auth/login | LoginRequest | LoginResponse | Identifier, Password bắt buộc | Public | 401 INVALID_CREDENTIALS; 403 ACCOUNT_LOCKED | Complete | Phase 1 | Điều hướng theo vai trò dùng `LoginResponse.Role` (client). |
| **FR-AUTH-02** | Hiển thị lỗi cụ thể khi sai thông tin đăng nhập (401) hoặc tài khoản bị khóa. | Authentication | POST /api/auth/login | LoginRequest | LoginResponse / ApiError | — | Public | 401 INVALID_CREDENTIALS; 403 ACCOUNT_LOCKED | Complete | Phase 1 | Thông báo cụ thể do FE hiển thị từ `ApiError.Message`. |
| **FR-AUTH-03** | Khóa tài khoản sau 5 lần đăng nhập sai liên tiếp và gửi thông báo cho Admin. | Authentication | (trong POST /api/auth/login) | — | ApiError (403) | Đếm sai liên tiếp ở server (BR-28) | Public | 403 ACCOUNT_LOCKED | Internal processing | Phase 1 | `FailedLoginCount` là nội bộ, không lộ qua DTO. Thông báo cho Admin do BE tạo (xem UC-17). |
| **FR-AUTH-04** | Tùy chọn "Ghi nhớ đăng nhập" và nút hiện/ẩn mật khẩu. | Authentication | — | — | — | — | Public | — | Internal processing | Phase 1 | Client: lưu token bằng DPAPI khi bật (mặc định bật như prototype). Không thêm trường vào `LoginRequest`. [D-12 Provisional] |
| **FR-AUTH-05** | Đăng xuất, hủy phiên; menu và chức năng hiển thị theo vai trò (RBAC). | Authentication | — | — | — | — | Reader, Librarian, Admin | 401 BR-41 | Internal processing | Phase 1 | Client: xóa token; không có endpoint (SDD §4). [D-12, D-A3 Provisional] |
| **FR-AUTH-06** | Đăng ký tài khoản độc giả (Họ tên, Email, SĐT, CCCD/Thẻ SV, Mật khẩu, Nhập lại); kiểm tra định dạng và trùng Email/CCCD. | Authentication | POST /api/auth/register | RegisterRequest | UserDto (201, body đề xuất) | Email hợp lệ ≤100; IdentityNumber ≤20 bắt buộc; Password ≥8; Phone ≤15 | Public | 400 VALIDATION_FAILED; 409 DUPLICATE_EMAIL / DUPLICATE_IDENTITY_NUMBER | Complete | Phase 1 | 'Nhập lại mật khẩu' kiểm ở client (BR-27). |
| **FR-AUTH-07** | Khôi phục mật khẩu 3 bước: Email → OTP 6 chữ số (hiệu lực 5 phút) → mật khẩu mới. | Authentication | POST /api/auth/forgot-password; /verify-otp; /reset-password | ForgotPasswordRequest; VerifyOtpRequest; ResetPasswordRequest | 200 không body | OTP đúng 6 chữ số; Password ≥8 | Public | 400 INVALID_OTP (+FieldErrors.Otp); 404 email không tồn tại | Complete | Phase 1 | OTP sai/hết hạn/đã dùng → 400 (sửa so v2). [D-11 Decided] |
| **FR-AUTH-08** | Hiển thị giờ mở cửa và trạng thái Đang mở/Đang đóng cửa tại màn hình đăng nhập. | Authentication | GET /api/public/opening-hours (ĐỀ XUẤT) | — | LibraryHoursDto | Mặc định 07:30–20:00, ISO 1–6 | Public | — | Complete | Phase 3 | Chỉ hiển thị, không chặn thao tác (BR-37). [D-13 Provisional] |
| **FR-USER-01** | Danh sách người dùng: tìm theo mã/tên/email, lọc theo vai trò và trạng thái, phân trang phía server. | User Management | GET /api/admin/users | UserSearchQuery | PagedResult<AdminUserDto> | Page≥1, PageSize≥1 | Admin | 401; 403 | Complete | Phase 1 |  |
| **FR-USER-02** | Tạo tài khoản (Họ tên, Email, Vai trò, Mật khẩu tạm ≥ 8 ký tự, tùy chọn gửi email kích hoạt); tự sinh mã người dùng. | User Management | POST /api/admin/users | CreateUserRequest | AdminUserDto (201) | Email hợp lệ; TemporaryPassword ≥8; Role | Admin | 400; 409 DUPLICATE_EMAIL | Complete | Phase 1 | UserCode do server sinh (BR-33). |
| **FR-USER-03** | Chỉnh sửa thông tin người dùng và đổi vai trò. | User Management | PUT /api/admin/users/{id} | UpdateUserRequest | AdminUserDto | FullName, Email, Role | Admin | 400; 404; 409 DUPLICATE_EMAIL | Complete | Phase 1 | Đổi vai trò → Audit Log (BR-34, nội bộ). |
| **FR-USER-04** | Khóa/mở khóa tài khoản kèm lý do; không cho Admin tự khóa chính mình. | User Management | PUT /api/admin/users/{id}/lock | SetUserLockRequest | AdminUserDto | Reason bắt buộc khi khóa, ≤255 | Admin | 404; 409 CANNOT_LOCK_SELF | Complete | Phase 1 |  |
| **FR-ACC-01** | Xem và cập nhật hồ sơ cá nhân (Họ tên, SĐT…). | Account | GET /api/me; PUT /api/me | UpdateProfileRequest | UserDto | FullName ≤100; Phone ≤15; Email tùy chọn | Reader, Librarian, Admin | 400; 409 DUPLICATE_EMAIL | Complete | Phase 1 | Email tùy chọn. [D-09 Provisional] |
| **FR-ACC-02** | Đổi mật khẩu (mật khẩu hiện tại, mới, nhập lại). | Account | PUT /api/me/password | ChangePasswordRequest | 200 không body | NewPassword ≥8 | Reader, Librarian, Admin | 400; 409 WRONG_CURRENT_PASSWORD | Complete | Phase 1 | Modal hồ sơ nhân viên phải có 'Mật khẩu hiện tại'. [D-09 Provisional] |
| **FR-CAT-01** | Tìm kiếm theo từ khóa (tên sách, tác giả, ISBN có/không dấu gạch, ký hiệu), không phân biệt hoa/thường và dấu tiếng Việt. | Catalog | GET /api/books/search | BookSearchQuery | PagedResult<BookSummaryDto> | Query tự do | Reader, Librarian | 401 | Complete | Phase 1 | So khớp không dấu/không phân biệt hoa thường do BE. |
| **FR-CAT-02** | Lọc theo Thể loại và Trạng thái (Sẵn sàng/Còn ít/Hết sách); nút "Xóa bộ lọc". | Catalog | GET /api/books/search | BookSearchQuery (CategoryId, Status) | PagedResult<BookSummaryDto> | — | Reader, Librarian | 401 | Complete | Phase 1 | `category=...` là id hay tên: đề xuất id (D-06). |
| **FR-CAT-03** | Hiển thị dạng lưới hoặc bảng; chọn số dòng/trang (4, 8, 24); hiển thị tổng số kết quả và phân trang. | Catalog | GET /api/books/search | PagedQuery (Page, PageSize) | PagedResult<BookSummaryDto>.TotalCount | PageSize 4/8/24 là lựa chọn UI | Reader, Librarian | — | Complete | Phase 1 | Lưới/bảng là UI. Không có sắp xếp do người dùng chọn trong tài liệu (mặc định 'độ liên quan'). |
| **FR-CAT-04** | Chi tiết sách: bìa, tác giả, ISBN, thể loại, năm XB, ký hiệu, vị trí kệ, tổng bản sao, tồn khả dụng, điểm đánh giá, tóm tắt và danh sách đán | Catalog | GET /api/books/{id}; GET /api/books/{id}/reviews; GET /api/books/{id}/loans (ĐỀ XUẤT, Librarian) | — | BookDetailDto (IsWishlisted, CanReview); PagedResult<ReviewDto>; PagedResult<LoanDto> | — | Reader, Librarian | 404 | Complete | Phase 1 | Bảng 'Lịch sử mượn gần đây' dành cho thủ thư. [D-21, D-22] |
| **FR-CAT-05** | Tự động tính trạng thái đầu sách theo số bản khả dụng N (N > 3, 1–3, 0). | Catalog | (đầu ra của mọi API sách) | — | BookSummaryDto.AvailabilityStatus | N>3/1–3/0 | — | — | Internal processing | Phase 1 | BR-08 tính ở server; không có request. |
| **FR-CAT-06** | Ô lọc nhanh trên Topbar áp dụng cho nội dung của màn hình đang mở (Esc để xóa). | Catalog | — | — | — | — | — | — | Internal processing | Phase 1 | Lọc nhanh Topbar là hành vi UI, dùng lại `BookSearchQuery.Query` hoặc lọc cục bộ. |
| **FR-RES-01** | Đặt giữ sách 72 giờ có hộp thoại xác nhận; sinh mã RS-xxxx; gửi email xác nhận. | Reservation | POST /api/reservations | CreateReservationRequest | ReservationDto (201) | BookId bắt buộc | Reader | 401; 403 ACCOUNT_LOCKED; 409 READER_HAS_UNPAID_FINES / BOOK_UNAVAILABLE / DUPLICATE_RESERVATION / CONCURRENCY_CONFLICT | Complete | Phase 1 | Mã RS-xxxx = `ReservationCode`. Email xác nhận: nội bộ. |
| **FR-RES-02** | Kiểm soát đồng thời khi đặt giữ bản sao cuối cùng (khóa bi quan, trả 409 cho request đến sau). | Reservation | (trong POST /api/reservations, /api/loans) | — | ApiError 409 | Khóa bi quan SELECT FOR UPDATE | Reader, Librarian | 409 CONCURRENCY_CONFLICT | Internal processing | Phase 1 |  |
| **FR-RES-03** | Xem danh sách đơn đặt giữ của tôi (mã, sách, thời gian còn lại, trạng thái). | Reservation | GET /api/reservations/mine | ReservationSearchQuery | PagedResult<ReservationDto> | — | Reader | 401 | Complete | Phase 1 | 'Thời gian còn lại' = `ExpirationDate − now` (client). Phân trang là đề xuất. |
| **FR-RES-04** | Hủy đặt giữ có hộp thoại xác nhận; hoàn tồn kho. | Reservation | DELETE /api/reservations/{id}/cancel | — | ReservationDto | Chỉ đơn Pending/Confirmed của chính mình | Reader | 404; 409 RESERVATION_NOT_ACTIONABLE | Complete | Phase 1 | Verb DELETE theo SDD dù là đổi trạng thái (D-10). |
| **FR-RES-05** | Thủ thư xem danh sách đơn đặt giữ; xác nhận hoặc từ chối (từ chối hoàn tồn kho). | Reservation | GET /api/reservations; PUT .../{id}/confirm; PUT .../{id}/reject | ReservationSearchQuery | PagedResult<ReservationDto>; ReservationDto | — | Librarian | 404; 409 RESERVATION_NOT_ACTIONABLE | Complete | Phase 1 | SDD §4 liệt kê Librarian; không ghi Admin. |
| **FR-RES-06** | Tự động hủy đơn quá 72 giờ, hoàn tồn kho và thông báo cho độc giả. | Reservation | (job nền, không có API) | — | — | — | System | — | Internal processing | Phase 1 | UC-20 job 'Hết hạn đặt giữ' mỗi 15 phút. Kết quả hiển thị qua `ReservationStatus.Expired` và Notification. |
| **FR-WISH-01** | Thêm/bỏ yêu thích từ màn hình Chi tiết sách. | Wishlist | POST /api/wishlist/{bookId}; DELETE /api/wishlist/{bookId} | — (bookId trên route) | 200/204 không body | Thêm trùng bị bỏ qua (UC-08 [E2]) | Reader | 404 | Complete | Phase 2 | Không cần DTO mới. |
| **FR-WISH-02** | Xem danh sách yêu thích dạng lưới; trạng thái rỗng khi chưa có sách. | Wishlist | GET /api/wishlist | PagedQuery | PagedResult<BookSummaryDto> | — | Reader | — | Complete | Phase 2 | Dùng lại `BookSummaryDto` (lưới thẻ sách). Phân trang là đề xuất. |
| **FR-REV-01** | Hiển thị đánh giá và điểm trung bình của đầu sách. | Review | GET /api/books/{id}/reviews | PagedQuery | PagedResult<ReviewDto>; BookDetailDto.RatingAverage | — | Reader, Librarian | 404 | Complete | Phase 2 | Số lượng đánh giá = `TotalCount`. |
| **FR-REV-02** | Gửi đánh giá 1–5 sao kèm nhận xét bắt buộc, chỉ khi đã mượn và trả thành công; cập nhật điểm trung bình. | Review | POST /api/books/{id}/reviews | CreateReviewRequest | ReviewDto (201, body đề xuất) | Rating 1–5; Comment bắt buộc ≤1000 | Reader | 400; 409 REVIEW_NOT_ALLOWED | Complete | Phase 2 | BR-10 kiểm ở server. |
| **FR-LOAN-01** | Xem sách đang mượn: ngày mượn, hạn trả, số lần gia hạn, cảnh báo quá hạn. | Loan (Reader) | GET /api/loans/mine | MyLoansQuery (OnlyActive=true) | PagedResult<LoanDto> | — | Reader | — | Complete | Phase 1 | Cảnh báo quá hạn dùng `OverdueDays`, `Status`. |
| **FR-LOAN-02** | Xem lịch sử mượn trả (ngày mượn/trả, phạt, trạng thái) và đi tới đánh giá sách. | Loan (Reader) | GET /api/loans/mine | MyLoansQuery | PagedResult<LoanDto> | — | Reader | — | Complete | Phase 1 | 'Đi tới đánh giá' dùng `BookId`. |
| **FR-LOAN-03** | Xem danh sách khoản phạt (lý do, số tiền, trạng thái Đã thanh toán/Chưa thu). | Loan (Reader) | GET /api/fines/mine | PagedQuery | PagedResult<FineDto> | — | Reader | — | Complete | Phase 1 | Không có sắp xếp/lọc theo trạng thái trong tài liệu. |
| **FR-LOAN-04** | Trang chủ độc giả: thống kê (đang mượn x/5, đơn giữ, nợ phạt), thao tác nhanh, sắp đến hạn trả, sách mới nhập. | Loan (Reader) | GET /api/dashboard | — | DashboardDto.Reader (ReaderDashboardDto) | — | Reader | — | Complete | Phase 2 |  |
| **FR-REN-01** | Gia hạn online thêm 7 ngày (1 lần/lượt mượn) theo điều kiện BR-03; hiển thị hạn mới. | Loan (Reader) | POST /api/loans/{id}/renew | — | LoanDto | BR-03 (4 điều kiện) | Reader | 404; 409 RENEWAL_LIMIT_REACHED / LOAN_OVERDUE / READER_HAS_UNPAID_FINES / BOOK_RESERVED_BY_OTHERS | Complete | Phase 1 | `LoanDto.CanRenew` để bật/tắt nút. |
| **FR-DESK-01** | Kiểm tra thẻ độc giả bằng mã: trạng thái, số sách đang mượn, nợ phạt. | Counter | GET /api/readers/{code}/eligibility | — | ReaderEligibilityDto | — | Librarian | 404; 409 (lý do trong Message/Code) | Complete | Phase 1 | Không đủ điều kiện → 409 + `Code` (D-04 Decided). 'Sinh viên · Khoa' của prototype chưa có trong SDD. [D-23 Provisional] |
| **FR-DESK-02** | Quét Barcode/ISBN để thêm sách vào phiếu mượn tạm; kiểm tra tồn kho, giữ chỗ, hạn mức; xóa từng sách hoặc xóa tất cả. | Counter | GET /api/books/lookup?barcode= \| ?isbn=&forCheckout=true&userCode= | BookLookupQuery | BookLookupResultDto (Copy) | Đúng một trong Isbn/Barcode | Librarian | 404; 409 BOOK_UNAVAILABLE / COPY_NOT_AVAILABLE | Complete | Phase 1 | Quét ISBN → server chọn bản sao. Phiếu tạm là trạng thái client. [D-05 Provisional] |
| **FR-DESK-03** | Xác nhận mượn: tạo phiếu, hạn trả +14 ngày, trừ tồn kho trong một transaction; in phiếu mượn. | Counter | POST /api/loans | CreateLoansRequest (BookCopyIds) | CreateLoansResponse | BookCopyIds ≥1; ≤ MaxLoans−đang mượn | Librarian | 404; 409 các mã BR-07/12 | Complete | Phase 1 | Mượn từ đơn Confirmed: server hoàn tất đơn trong transaction (BR-13), không cần `ReservationId`. [D-03 Decided] |
| **FR-DESK-04** | Quét Barcode sách trả: hiển thị phiếu mượn, độc giả, hạn trả và số ngày trễ. | Counter | GET /api/loans/by-barcode/{barcode} | — | LoanReturnPreviewDto | — | Librarian | 404 | Complete | Phase 1 |  |
| **FR-DESK-05** | Tự động tính phạt quá hạn = số ngày trễ × 5.000 ₫ mỗi cuốn. | Counter | (đầu ra LoanDto/FineDto) | — | LoanDto.OverdueDays/FineAmount | BR-05, BR-17 | Librarian | — | Internal processing | Phase 1 | Tính ở server, không có request. |
| **FR-DESK-06** | Chọn tình trạng sách Tốt/Hỏng/Mất; tự tính đền bù (100% giá + 20.000 ₫) và tổng thu. | Counter | (đầu ra LoanReturnPreviewDto) | ReturnLoanRequest.Condition | LoanReturnPreviewDto.CompensationAmount | Condition ∈ Good/Damaged/Lost | Librarian | — | Complete | Phase 1 |  |
| **FR-DESK-07** | Ghi nhận "Đã thu tiền mặt"; xác nhận trả trong một transaction; in biên nhận. | Counter | POST /api/loans/{id}/return; GET /api/fines; PUT /api/fines/{id}/collect | ReturnLoanRequest; FineSearchQuery | ReturnLoanResponse; PagedResult<FineDto>; FineDto | Condition, CashCollected bắt buộc | Librarian | 404; 409 LOAN_ALREADY_RETURNED / FINE_ALREADY_PAID | Complete | Phase 1 | Thu phạt tồn đọng bổ sung. [D-01 Provisional] |
| **FR-BOOK-01** | Danh sách kho sách kèm thống kê (tổng bản sao, khả dụng, đang mượn/giữ, hỏng/mất); tìm kiếm, lọc theo thể loại/tồn kho. | Book Management | GET /api/books/search; GET /api/books/inventory/stats (ĐỀ XUẤT) | BookSearchQuery | PagedResult<BookSummaryDto>; InventoryStatsDto | — | Librarian | — | Complete | Phase 1 | Bốn thẻ: Tổng, Khả dụng, Đang mượn/giữ, Hỏng/Mất (hai số). Lọc 'Tồn kho' = `Status`. [D-07 Provisional] |
| **FR-BOOK-02** | Thêm sách mới (Tên, ISBN, Tác giả, Thể loại bắt buộc); tra cứu ISBN tự điền thông tin; chặn ISBN trùng. | Book Management | GET /api/books/lookup?isbn=; POST /api/books | BookLookupQuery; CreateBookRequest | BookLookupResultDto; BookDetailDto | Title, AuthorName, CategoryName, Isbn, CopyCount≥1, StartBarcode bắt buộc | Librarian | 404 (ISBN chưa có); 409 DUPLICATE_ISBN | Complete | Phase 1 |  |
| **FR-BOOK-03** | Sửa thông tin sách; nhập thêm bản sao (số lượng, tình trạng, tầng, kệ, barcode bắt đầu). | Book Management | PUT /api/books/{id} | UpdateBookRequest | BookDetailDto | AdditionalCopies≥0; StartBarcode khi >0 | Librarian | 404; 409 DUPLICATE_BARCODE | Complete | Phase 1 | Tầng/Kệ gộp trong `ShelfLocation`. |
| **FR-BOOK-04** | Tải ảnh bìa (JPG/PNG/WEBP ≤ 5 MB), đổi ảnh hoặc xóa ảnh mới chọn. | Book Management | POST /api/books/{id}/cover (ĐỀ XUẤT) | (multipart file) | BookDetailDto | JPG/PNG/WEBP ≤5 MB | Librarian | 400; 404 | Complete | Phase 2 | FE lưu sách rồi tải ảnh. [D-08 Provisional] |
| **FR-BOOK-05** | Thêm thể loại mới ngay trong biểu mẫu sách. | Book Management | (trong POST/PUT /api/books) | CreateBookRequest.CategoryName | BookDetailDto | CategoryName ≤100 | Librarian | — | Complete | Phase 1 | Tìm-hoặc-tạo thể loại theo tên trong transaction; không CRUD thể loại. [D-06 Decided] |
| **FR-BOOK-06** | Import Excel/CSV (≤ 10 MB) có xem trước kết quả từng dòng; tải file mẫu. | Book Management | POST /api/books/import?mode=preview\|commit; GET /api/books/import/template (ĐỀ XUẤT) | (multipart file); BookImportCommitRequest | BookImportPreviewDto; BookImportResultDto | ≤10MB; cột ISBN, Tên sách, Tác giả, Thể loại, Số bản | Librarian | 400; 413 | Complete | Phase 3 | Cột tùy chọn 'Mã vạch bắt đầu'. [D-08, D-25 Provisional] |
| **FR-BOOK-07** | Export kho sách (Excel/CSV), theo bộ lọc hoặc toàn bộ, chọn cột dữ liệu. | Book Management | GET /api/books/export | BookExportQuery | File tải xuống | Format Excel/Csv | Librarian | — | Complete | Phase 3 | Cột = `BookExportColumns` (theo hộp thoại prototype). [D-08 Provisional] |
| **FR-BOOK-08** | Không xóa cứng đầu sách đã có lịch sử mượn (chỉ vô hiệu hóa). | Book Management | PUT /api/books/{id} | UpdateBookRequest.IsActive | BookDetailDto.IsActive | — | Librarian | — | Complete | Phase 1 | Không có DELETE sách trong SDD (đúng BR-21). |
| **FR-RPT-01** | Dashboard thủ thư: lượt mượn/trả hôm nay, đơn giữ chờ xác nhận, sách quá hạn, sách sắp hết kho. | Report & Dashboard | GET /api/dashboard | — | DashboardDto.Librarian (LibrarianDashboardDto) | — | Librarian | — | Complete | Phase 2 |  |
| **FR-RPT-02** | Dashboard Admin: số người dùng, tài khoản khóa, phạt thu tháng, lượt mượn tháng, biểu đồ theo tháng, hoạt động gần đây. | Report & Dashboard | GET /api/dashboard | — | DashboardDto.Admin (AdminDashboardDto) | — | Admin | — | Complete | Phase 2 |  |
| **FR-RPT-03** | Báo cáo theo kỳ (3 tháng/6 tháng/năm nay) với KPI: lượt mượn, sách quá hạn, doanh thu phạt kèm so sánh kỳ trước. | Report & Dashboard | GET /api/reports/summary | ReportSummaryQuery | ReportSummaryDto (Borrows, OverdueBooks, FineRevenue: KpiDto) | Range ∈ 3 giá trị | Librarian, Admin | — | Complete | Phase 2 | Nhãn 'tháng này' vs kỳ chọn: D-14. |
| **FR-RPT-04** | Biểu đồ xu hướng mượn/trả; top sách mượn nhiều; danh sách sách quá hạn; biểu đồ doanh thu phạt. | Report & Dashboard | GET /api/reports/summary | ReportSummaryQuery | ReportSummaryDto (BorrowReturnTrend, TopBooks, OverdueLoans, FineRevenueTrend) | — | Librarian, Admin | — | Complete | Phase 2 |  |
| **FR-RPT-05** | Xuất báo cáo PDF/Excel với lựa chọn nội dung và phạm vi. | Report & Dashboard | GET /api/reports/export | ReportExportQuery | File tải xuống | Format Pdf/Excel | Librarian, Admin | 409/500 lỗi tạo file (UC-14 [E2]) | Complete | Phase 3 | 'Phạm vi' hiểu là kỳ báo cáo (D-14). |
| **FR-CFG-01** | Cấu hình tham số: MaxBooks, LoanDays, FineRate, ReserveHours; áp dụng cho giao dịch tiếp theo. | System Config | GET /api/admin/config; PUT /api/admin/config | UpdateSystemConfigRequest.Business | SystemConfigDto | Mỗi tham số là số dương | Admin | 400 | Complete | Phase 3 | Không hồi tố (BR-35). |
| **FR-CFG-02** | Cấu hình SMTP (Server, Port, Email gửi, App Password) và gửi email thử. | System Config | PUT /api/admin/config; POST /api/admin/config/smtp-test | UpdateSystemConfigRequest.Smtp; (smtp-test: không body) | SystemConfigDto (không có mật khẩu); smtp-test: 200/ApiError | Port 1–65535; Email hợp lệ | Admin | 502 SMTP_TEST_FAILED | Complete | Phase 3 | Email thử gửi tới Admin đang đăng nhập. [D-15 Provisional] |
| **FR-CFG-03** | Tra cứu Audit Log (thời gian, người dùng, hành động, đối tượng). | System Config | GET /api/admin/audit-logs | PagedQuery | PagedResult<AuditLogDto> | — | Admin | — | Complete | Phase 3 | Chỉ phân trang, không bộ lọc. [D-16 Decided] |
| **FR-NTF-01** | Chuông thông báo có số chưa đọc; ngăn thông báo trượt bên phải; thông báo lỗi gắn nhãn "Quan trọng". | Notification | GET /api/notifications | NotificationQuery | NotificationListDto (UnreadCount) | — | Reader, Librarian, Admin | — | Complete | Phase 2 | Số chưa đọc đi kèm danh sách (đề xuất). |
| **FR-NTF-02** | Lọc Tất cả/Chưa đọc; đánh dấu đã đọc; "Đọc tất cả"; mở thông báo điều hướng tới màn hình liên quan. | Notification | GET /api/notifications; PUT /api/notifications/{id}/read; PUT /api/notifications/read-all | NotificationQuery | NotificationListDto; 200 không body | — | Reader, Librarian, Admin | 404 | Complete | Phase 2 | `TargetScreen/TargetTab` theo `NotificationTargets`. [D-17 Provisional] |
| **FR-NTF-03** | Gửi email tự động: đặt giữ thành công, đơn sắp hết hạn (12 giờ), nhắc trả (2 ngày), nợ phạt/quá hạn. | Notification | (job nền + SMTP) | — | — | — | System | — | Internal processing | Phase 2 | Chỉ sự kiện có trong BR-11/BR-25/BR-28/UC-20. [D-24] |
| **FR-JOB-01** | Tác vụ nền đánh dấu phiếu mượn quá hạn, tính phạt tạm và tạo thông báo cho độc giả/thủ thư. | Scheduler | (job nền) | — | — | — | System | — | Internal processing | Phase 2 | UC-20: không có endpoint công khai; kết quả quan sát qua LoanStatus.Overdue, Notification. |
| **FR-UI-01** | Chế độ giao diện sáng/tối (Dark mode) có công tắc. | User Interface | — | — | — | — | — | — | Internal processing | — | Chỉ giao diện (theme). |
| **FR-UI-02** | Thu gọn/mở rộng sidebar; menu theo vai trò; nút Quay lại trong luồng xem chi tiết/chỉnh sửa. | User Interface | — | — | — | — | — | — | Internal processing | — | Chỉ giao diện; menu theo `UserRole`. |
| **FR-UI-03** | Thông báo nhanh (toast) 4 loại: Thành công, Lỗi, Cảnh báo, Thông tin; tự ẩn và có nút đóng. | User Interface | — | — | — | — | — | — | Internal processing | — | Toast 4 loại; map từ `ApiError`/`NotificationType`. |
| **FR-UI-04** | Trạng thái rỗng (empty state) có minh họa khi không có dữ liệu hoặc kết quả lọc. | User Interface | — | — | — | — | — | — | Internal processing | — | Chỉ giao diện. |

### 1.2 Data requirements (DR)

| Requirement ID | Mô tả | Cách phản ánh trong contract | Trạng thái | Phase BE |
|---|---|---|---|---|
| **DR-01** | Users.Email là duy nhất. | Users.Email duy nhất → 409 DUPLICATE_EMAIL (Register/CreateUser/UpdateUser/UpdateProfile). | Internal processing | Phase 1 |
| **DR-02** | Users.IdentityNumber (CCCD/Thẻ SV) và Users.UserCode là duy nhất. | IdentityNumber, UserCode duy nhất → 409 DUPLICATE_IDENTITY_NUMBER; UserCode do server sinh. | Internal processing | Phase 1 |
| **DR-03** | Books.ISBN là duy nhất; BookCopies.Barcode là duy nhất. | ISBN, Barcode duy nhất → 409 DUPLICATE_ISBN / DUPLICATE_BARCODE. | Internal processing | Phase 1 |
| **DR-04** | 0 ≤ AvailableCopies ≤ TotalCopies luôn được đảm bảo. | 0 ≤ AvailableCopies ≤ TotalCopies — bất biến server; DTO có `AvailableCopies/TotalCopies`. | Internal processing | Phase 1 |
| **DR-05** | Loans.RenewCount ≤ 1; Reviews.Rating từ 1 đến 5; Fines.Amount > 0. | RenewCount ≤1, Rating 1–5, Amount>0 — `Range` trên `CreateReviewRequest`; RenewCount/Amount là đầu ra. | Internal processing | Phase 1 |
| **DR-06** | Wishlist có khóa chính kép (UserId, BookId). | Wishlist khóa kép — thêm trùng bị bỏ qua (UC-08 [E2]); không lộ trong DTO. | Internal processing | Phase 1 |
| **DR-07** | Reservations.ExpirationDate = ReservedAt + ReserveHours (mặc định 72 giờ). | ExpirationDate = ReservedAt + ReserveHours — đầu ra `ReservationDto.ExpirationDate`. | Internal processing | Phase 1 |
| **DR-08** | Trạng thái chỉ thuộc tập giá trị hợp lệ: Reservation {Pending, Confirmed, Completed, Cancelled, Rejected, Expired}; Loan {Borrowed, Returned | Tập trạng thái hợp lệ — các enum `ReservationStatus`, `LoanStatus`, `FineStatus`, `UserStatus`, `CopyStatus`, `NotificationType`. | Internal processing | Phase 1 |

### 1.3 Non-functional (NFR)

| Requirement ID | Mô tả | Cách phản ánh trong contract | Trạng thái | Phase BE |
|---|---|---|---|---|
| **NFR-01** | Chuyển đổi màn hình ≤ 1 giây. | Hiệu năng UI — ngoài phạm vi contract. | Internal processing | — |
| **NFR-02** | Tìm kiếm sách và tra cứu lịch sử mượn trả phản hồi < 2 giây trong điều kiện mạng bình thường. | Tìm kiếm <2s — thiết kế phân trang server (`PagedQuery`). | Internal processing | — |
| **NFR-03** | Đáp ứng đồng thời 50–100 client truy vấn mà không treo server. | Tải 50–100 client — ngoài contract. | Internal processing | — |
| **NFR-04** | Hỗ trợ khoảng 500–700 tài khoản và danh mục sách mở rộng; danh sách lớn dùng phân trang phía server. | Phân trang phía server — `PagedQuery`/`PagedResult<T>` cho mọi danh sách lớn. | Internal processing | — |
| **NFR-05** | Mật khẩu băm BCrypt; không lưu plain text; App Password SMTP được mã hóa khi lưu. | BCrypt, mã hóa App Password — `SmtpSettingsDto` không có mật khẩu; request mật khẩu chỉ ở request riêng. | Internal processing | — |
| **NFR-06** | JWT Bearer bảo vệ mọi API; kiểm tra RBAC tại server cho từng request. | JWT + RBAC — vai trò theo cột Role của ma trận; 401/403. | Internal processing | — |
| **NFR-07** | Kết nối Client–Server qua HTTPS. | HTTPS — ngoài contract. | Internal processing | — |
| **NFR-08** | Mọi giao dịch mượn/trả/đặt giữ/thu phạt bọc trong Database Transaction; dùng Pessimistic Locking cho bản sao cuối. | Transaction/khóa bi quan — nội bộ BE; lỗi hiển thị qua 409 CONCURRENCY_CONFLICT. | Internal processing | — |
| **NFR-09** | Độ sẵn sàng ≥ 99% trong giờ làm việc của thư viện. | Độ sẵn sàng — ngoài contract. | Internal processing | — |
| **NFR-10** | Sao lưu dữ liệu tự động hằng ngày lúc 02:00. | Sao lưu 02:00 (UC-20) — job nội bộ; không có API. | Internal processing | — |
| **NFR-11** | Giao diện tiếng Việt; thông báo lỗi rõ ràng; hỗ trợ truy cập (aria-label, đóng hộp thoại bằng Esc, tôn trọng reduced-motion). | Tiếng Việt, a11y — `ApiError.Message` bằng tiếng Việt. | Internal processing | — |
| **NFR-12** | Chạy trên Chrome, Edge, Firefox bản mới; bố cục responsive (sidebar thu gọn dưới 821 px). | Trình duyệt Chrome/Edge/Firefox, responsive — ngoài contract; xem D-18 (nền tảng Web vs WPF). | Internal processing | — |
| **NFR-13** | Kiến trúc 3-Tier Web Client–Server; Repository Pattern và Dependency Injection ở tầng Backend. | 3-Tier, Repository/DI — ngoài contract. | Internal processing | — |
| **NFR-14** | Tham số nghiệp vụ và SMTP cấu hình động trong CSDL, không cần triển khai lại. | Cấu hình động — `SystemConfigDto`/`UpdateSystemConfigRequest`. | Internal processing | — |

### 1.4 Acceptance (AC)

| Requirement ID | Mô tả | Cách phản ánh trong contract | Trạng thái | Phase BE |
|---|---|---|---|---|
| **AC-01** | Người dùng đăng nhập thành công thấy đúng menu/dashboard theo vai trò và gọi API với JWT hợp lệ. | Đăng nhập + menu theo vai trò — `LoginResponse.Role`. | Complete | Phase 1 |
| **AC-02** | Truy cập chức năng ngoài quyền trả về 403; không có token trả về 401. | 401/403 — quy ước HTTP (BR-41/42), `ApiError`. | Complete | Phase 1 |
| **AC-03** | Độc giả nợ phạt, vượt hạn mức hoặc bị khóa không thể mượn/đặt giữ. | Không mượn/đặt khi nợ phạt, vượt hạn mức, bị khóa — 409 các mã BR-05/BR-01/BR-29. | Complete | Phase 1 |
| **AC-04** | Tồn kho nhất quán sau mượn, trả, đặt giữ, hủy, từ chối, hết hạn giữ. | Tồn kho nhất quán — `AvailableCopies/TotalCopies`, `InventoryStatsDto`. | Complete | Phase 1 |
| **AC-05** | Khi 2 độc giả cùng đặt bản sao cuối, chỉ 1 request thành công, request còn lại nhận 409. | Đặt bản cuối đồng thời — 409 CONCURRENCY_CONFLICT. | Complete | Phase 1 |
| **AC-06** | Phạt quá hạn và đền bù hỏng/mất được tính đúng theo BR-05, BR-06. | Phạt/đền bù đúng — `LoanDto.FineAmount`, `LoanReturnPreviewDto.CompensationAmount`, `FineDto`. | Complete | Phase 1 |
| **AC-07** | Thay đổi cấu hình có hiệu lực ngay cho giao dịch tiếp theo. | Cấu hình có hiệu lực ngay — `UpdateSystemConfigRequest`; hiệu lực là hành vi BE. | Complete | Phase 1 |

## 2. Use case (UC)

| UC | Tên | Nhóm | Requirement liên quan | Trạng thái contract | Ghi chú |
|---|---|---|---|---|---|
| **UC-01** | Đăng nhập & phân quyền | Auth | FR-AUTH-01..05 | Complete | Logout/Ghi nhớ: client (D-12) |
| **UC-02** | Đăng ký độc giả | Auth | FR-AUTH-06 | Complete |  |
| **UC-03** | Khôi phục mật khẩu OTP | Auth | FR-AUTH-07 | Complete | OTP sai = 400 (D-11) |
| **UC-04** | Quản lý tài khoản | Users | FR-USER-01..04 | Complete |  |
| **UC-05** | Tra cứu & lọc sách | Books | FR-CAT-01..03,05,06 | Complete |  |
| **UC-06** | Chi tiết sách & đặt giữ | Books/Reservations | FR-CAT-04, FR-RES-01/02 | Complete |  |
| **UC-07** | Hủy đặt giữ | Reservations | FR-RES-03/04 | Complete | Verb DELETE (D-10) |
| **UC-08** | Yêu thích | Wishlist | FR-WISH-01/02 | Complete | Dùng lại BookSummaryDto |
| **UC-09** | Đánh giá | Reviews | FR-REV-01/02 | Complete |  |
| **UC-10** | Mượn tại quầy | Loans | FR-DESK-01/02/03 | Complete | ISBN tại quầy (D-05), mượn từ đơn (D-03), 409 lý do (D-04) |
| **UC-11** | Trả sách & thu phạt | Loans/Fines | FR-DESK-04..07 | Complete | Thu phạt tồn đọng (D-01 Provisional) |
| **UC-12** | Gia hạn | Loans | FR-REN-01 | Complete |  |
| **UC-13** | Quản lý kho sách | Books | FR-BOOK-01..08 | Complete | Ảnh bìa, template import, cột export, thống kê (D-06/07/08 Provisional) |
| **UC-14** | Dashboard & báo cáo | Dashboard/Reports | FR-RPT-01..05, FR-LOAN-04 | Complete | Nhãn KPI/phạm vi (D-14) |
| **UC-15** | Cấu hình & Audit log | Admin | FR-CFG-01..03 | Complete | SMTP test (D-15), audit không lọc (D-16) |
| **UC-16** | Xác nhận/từ chối đơn giữ | Reservations | FR-RES-05 | Complete |  |
| **UC-17** | Thông báo | Notifications | FR-NTF-01/02 | Complete | TargetScreen (D-17) |
| **UC-18** | Hồ sơ & mật khẩu | Users | FR-ACC-01/02 | Complete | Email, mật khẩu nhân viên (D-09) |
| **UC-19** | Sách đang mượn, lịch sử, phạt | Loans/Fines | FR-LOAN-01..04 | Complete |  |
| **UC-20** | Tác vụ nền | Jobs | FR-RES-06, FR-NTF-03, FR-JOB-01, NFR-10 | Internal processing | Không có API công khai; Audit/Notification là đầu ra |

## 3. Business Rule (BR)

| BR | Tên | Endpoint | DTO / trường | Lỗi | Trạng thái contract |
|---|---|---|---|---|---|
| **BR-01** | Hạn mức mượn (MaxBooks) | POST /api/loans; GET eligibility | CreateLoansRequest; ReaderEligibilityDto.MaxLoans/ActiveLoanCount | 409 LOAN_LIMIT_EXCEEDED | Complete |
| **BR-02** | Hạn trả = +LoanDays | POST /api/loans | LoanDto.DueDate | — | Complete |
| **BR-03** | Gia hạn 1 lần +7 ngày | POST /api/loans/{id}/renew | LoanDto.CanRenew/RenewCount/DueDate | 409 RENEWAL_LIMIT_REACHED, LOAN_OVERDUE, READER_HAS_UNPAID_FINES, BOOK_RESERVED_BY_OTHERS | Complete |
| **BR-04** | Giữ chỗ ReserveHours | POST /api/reservations | ReservationDto.ExpirationDate/Status | — | Complete |
| **BR-05** | Phạt quá hạn; nợ phạt khóa mượn/đặt | return, loans, reservations | LoanDto.FineAmount; FineDto; ReaderEligibilityDto.UnpaidFineAmount | 409 READER_HAS_UNPAID_FINES | Complete |
| **BR-06** | Đền bù hỏng/mất | return | LoanReturnPreviewDto.CompensationAmount; FineDto(FineType) | — | Complete |
| **BR-07** | Điều kiện mượn tại quầy | POST /api/loans | ReaderEligibilityDto; CreateLoansRequest | 409 (nhiều mã) | Complete |
| **BR-08** | Trạng thái đầu sách theo N | đầu ra sách | BookAvailabilityStatus | — | Complete |
| **BR-09** | Cập nhật tồn kho | nội bộ | TotalCopies/AvailableCopies | — | Internal processing |
| **BR-10** | Điều kiện đánh giá | POST reviews | CreateReviewRequest | 409 REVIEW_NOT_ALLOWED | Complete |
| **BR-11** | Email tự động + SMTP động | job; PUT /api/admin/config | UpdateSmtpSettingsRequest | — | Complete |
| **BR-12** | Kiểm tra thẻ trước khi quét | GET eligibility | ReaderEligibilityDto | — | Complete |
| **BR-13** | Mượn từ đơn Confirmed | POST /api/loans; GET /api/books/lookup?isbn=&forCheckout=true | BookLookupQuery.ForCheckout/UserCode (D-03) | 409 COPY_NOT_AVAILABLE | Complete |
| **BR-14** | Xác nhận/từ chối đơn | PUT confirm/reject | ReservationDto | 409 RESERVATION_NOT_ACTIONABLE | Complete |
| **BR-15** | Điều kiện đặt giữ | POST /api/reservations | CreateReservationRequest | 409 DUPLICATE_RESERVATION, BOOK_UNAVAILABLE | Complete |
| **BR-16** | Thu phạt tiền mặt | POST return; GET /api/fines; PUT /api/fines/{id}/collect | ReturnLoanRequest.CashCollected; FineSearchQuery; FineDto (D-01) | 409 FINE_ALREADY_PAID | Complete |
| **BR-17** | Phạt tạm tính | đầu ra LoanDto | LoanDto.OverdueDays/FineAmount | — | Complete |
| **BR-18** | Bản sao hỏng/mất → Withdrawn | POST return | CopyStatus.Withdrawn; ReturnCondition | — | Complete |
| **BR-19** | Barcode duy nhất, sinh liên tiếp | POST/PUT books | StartBarcode; BookCopyDto.Barcode (thuật toán D-25) | 409 DUPLICATE_BARCODE | Complete |
| **BR-20** | ISBN duy nhất, tra cứu tự điền | lookup; POST books | BookLookupQuery/ResultDto | 409 DUPLICATE_ISBN | Complete |
| **BR-21** | Không xóa cứng | PUT books | UpdateBookRequest.IsActive | — | Complete |
| **BR-22** | Ảnh bìa ≤5MB | POST /api/books/{id}/cover | ValidationLimits.CoverImageMaxBytes (D-08) | 400 | Complete |
| **BR-23** | Import ≤10MB, xem trước | POST import; GET import/template | BookImport* (D-08, D-25) | 400; 413 | Complete |
| **BR-24** | Đánh giá 1–5, ≤1000 | POST reviews | CreateReviewRequest | 400 | Complete |
| **BR-25** | Thông báo trong app | GET/PUT notifications | Notification* | — | Complete |
| **BR-26** | Định danh duy nhất | register/users/me | — | 409 DUPLICATE_EMAIL/IDENTITY | Complete |
| **BR-27** | Mật khẩu ≥8 | auth, me, users | MinLength 8 | 400 | Complete |
| **BR-28** | Khóa sau 5 lần sai | login | — | 403 ACCOUNT_LOCKED | Internal processing |
| **BR-29** | Tài khoản bị khóa | login, loans, reservations | UserStatus | 403 / 409 | Complete |
| **BR-30** | Khóa cần lý do; không tự khóa | PUT lock | SetUserLockRequest | 409 CANNOT_LOCK_SELF | Complete |
| **BR-31** | OTP đúng trình tự | auth/* | Forgot/Verify/ResetPasswordRequest | 409 INVALID_OTP | Complete |
| **BR-32** | RBAC | mọi endpoint | cột Quyền; UserRole | 401/403 | Complete |
| **BR-33** | Admin tạo tài khoản | POST users | CreateUserRequest | 409 DUPLICATE_EMAIL | Complete |
| **BR-34** | Đổi vai trò | PUT users/{id} | UpdateUserRequest.Role | — | Complete |
| **BR-35** | Tham số cấu hình, không hồi tố | config | BusinessParametersDto | 400 | Complete |
| **BR-36** | Audit Log chỉ xem | GET audit-logs | AuditLogDto | — | Complete |
| **BR-37** | Giờ mở cửa | GET /api/public/opening-hours | LibraryHoursDto (D-13) | — | Complete |
| **BR-38** | Giao dịch nguyên tử | nội bộ | — | — | Internal processing |
| **BR-39** | Khóa bi quan | nội bộ | ApiError 409 | 409 CONCURRENCY_CONFLICT | Internal processing |
| **BR-40** | Ràng buộc dữ liệu | nội bộ + Range | CreateReviewRequest, ValidationLimits | 400 | Internal processing |
| **BR-41** | 401 | mọi endpoint | ApiError | 401 | Complete |
| **BR-42** | 403 | mọi endpoint | ApiError | 403 | Complete |
| **BR-43** | 404 | mọi endpoint | ApiError | 404 | Complete |
| **BR-44** | 409 + lý do | nghiệp vụ | ApiError.Code/Message; ApiErrorCodes (D-02) | 409 | Complete |
| **BR-45** | 400 + lỗi tại ô nhập | mọi endpoint | ApiError.FieldErrors | 400 | Complete |

## 4. Thống kê (đếm tự động từ các bảng trên)

| Loại | Tổng | Complete | Needs clarification | Missing | Internal processing |
|---|---|---|---|---|---|
| FR | 66 | 52 | 0 | 0 | 14 |
| UC | 20 | 19 | 0 | 0 | 1 |
| BR | 45 | 40 | 0 | 0 | 5 |

DR: 8, NFR: 14, AC: 7 (tất cả đã ánh xạ; DR/NFR xử lý nội bộ, AC ánh xạ tới contract). Tổng requirement ID trong xlsx: 95.
Requirement chưa có dòng ánh xạ: 0.

## 5. Thứ tự triển khai BE (Phase) — đã chốt (D-20), đã đối chiếu Test Plan

| Phase | Nhóm | Căn cứ |
|---|---|---|
| Phase 1 | Common, Auth, Users, Books/Categories/BookCopies (tra cứu, thêm/sửa, tra cứu ISBN/barcode), Loans, Reservations, Fines | Vision §4.2: chu trình *Tra cứu → Đặt giữ → Mượn → Gia hạn → Trả → Thu phạt* là bắt buộc; Test Plan §2/Test Spec §5 ưu tiên TC-AUTH/CAT/RES/LOAN/BOOK |
| Phase 2 | Wishlist, Reviews, Notifications, Dashboard, Report summary | Test Plan §2 có trong phạm vi kiểm thử, rủi ro thấp hơn; FR-LOAN-04, FR-RES-06 cần Notification/Job |
| Phase 3 | System Config/SMTP, Audit Log, Import/Export, Report export | Vision §4.2 cho phép rút gọn báo cáo nâng cao/xuất file/import |

Điều chỉnh đề xuất: (1) **SMTP + Config (FR-CFG-01/02)** là *High* trong List of Requirements và BR-35 ảnh hưởng mọi tham số nghiệp vụ — nên đọc cấu hình (`GET /api/admin/config`) ở Phase 1 (BE cần `MaxBooks/LoanDays/FineRate/ReserveHours` để chạy Loans/Reservations); phần *ghi/SMTP* để Phase 3. (2) **Audit Log** (BR-36) ghi từ Phase 1 (thu phạt, khóa tài khoản) dù API xem để Phase 3. (3) `Notification` ghi từ Phase 1 nếu muốn FR-AUTH-03; API đọc ở Phase 2. Đã chốt tại quyết định D-20 (`ARCHITECTURE_DECISIONS.md`).

