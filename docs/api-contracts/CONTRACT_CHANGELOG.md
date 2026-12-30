# LIBERO.Contracts — Changelog

## v2.3.0 (30/12/2026) — sửa lỗi SYS-DF06 (quản lý bản sao lẻ qua API)

- **Additive:**
  - Thêm `UpdateBookCopyRequest` (`ConditionStatus?`, `ShelfLocation?`, `Notes?`) phục vụ endpoint `PUT /api/books/copies/{barcode}` (#57) và `GET /api/books/{id}/copies` (#56).
  - Bổ sung `string? ShelfLocation` và `string? Notes` (không bắt buộc) vào `BookCopyDto`.
  - Bổ sung hằng `ValidationLimits.CopyNotesMaxLength = 500`.
  - Không phá caller cũ.
- Cập nhật `<Version>` trong `LIBERO.Contracts.csproj` và `ContractVersion.Current` thành `2.3.0`.

## v2.2.0 (12/12/2026) — sửa lỗi M5-06 (xóa App Password SMTP)

- **Additive:** Thêm `bool ClearAppPassword` (mặc định `false`) vào `UpdateSmtpSettingsRequest` để phân biệt giữ mật khẩu cũ (`AppPassword = null/""`, `ClearAppPassword = false`) với chủ động xóa mật khẩu đã lưu (`ClearAppPassword = true`). Không phá caller cũ.
- Cập nhật `<Version>` trong `LIBERO.Contracts.csproj` và `ContractVersion.Current` thành `2.2.0`.

## Ghi chú mâu thuẫn tài liệu (không đổi hợp đồng, giữ nguyên v2.1.0)

Phát hiện khi cài BE-310/BE-301 (12/2026). Chưa có quyết định của chủ dự án nên backend đang làm theo đúng chữ từng nguồn và test khóa hành vi đó.

| # | Mâu thuẫn | Hiện backend làm gì | Cần quyết định |
|---|---|---|---|
| N1 | `ACCOUNT_LOCKED`: `CONTRACT_MAPPING` #21 (đặt giữ), D-27 và dòng 138 ghi **403**; #33 (`POST /loans`) và D-04 (eligibility) ghi **409** | Đặt giữ trả 403; kiểm tra điều kiện mượn trả 409 (`Violations.AccountLocked(kind)`, test `SameCode_AccountLocked_Is403ForReservation_And409ForEligibility`) | Thống nhất một mã HTTP, hoặc xác nhận chủ ý khác nhau. FE (mục 5 CLAUDE.md) đang xử lý 403 `ACCOUNT_LOCKED` bằng đăng xuất; nếu giữ 409 ở quầy mượn thì FE quầy phải xử lý riêng |

## v2.1.0 (24/10/2026) — hợp đồng có hiệu lực cho FE/BE song song

Đối chiếu từng màn hình/luồng của prototype (`LIBERO – Web Prototype.html`) với contract v2.0 và chốt 35 quyết định (xem `ARCHITECTURE_DECISIONS.md`: 15 Decided, 18 Provisional, 2 Not applicable, 0 Blocked).

### Khoảng trống phát hiện và cách xử lý
| # | Khoảng trống (bằng chứng) | Xử lý |
|---|---|---|
| G1 | Màn hình đăng nhập hiển thị giờ mở cửa trước khi có token (BR-37, prototype `login()`); không có endpoint công khai | `GET /api/public/opening-hours` + `LibraryHoursDto` (D-13) |
| G2 | Quầy mượn cho quét "Barcode hoặc ISBN" (prototype `addB`); contract chỉ có `BookCopyIds` | Mở rộng `BookLookupQuery` (`ForCheckout`, `UserCode`) (D-05, D-03) |
| G3 | Chi tiết sách của thủ thư có bảng "Lịch sử mượn gần đây" | `GET /api/books/{id}/loans` dùng lại `LoanDto` (D-21) |
| G4 | Trái tim yêu thích và ô đánh giá bị khóa theo BR-10 cần dữ liệu từ server | `BookDetailDto.IsWishlisted`, `CanReview` (D-22) |
| G5 | Khoản phạt "Chưa thu" tồn tại (prototype, BR-16) nhưng không có đường thu sau khi trả sách; BR-05 khóa độc giả đến khi trả | `GET /api/fines`, `PUT /api/fines/{id}/collect`, `FineSearchQuery`, `FineDto` +2 trường (D-01) |
| G6 | Thông báo điều hướng `go:[màn, id, tab]` | `NotificationDto.TargetTab`, `NotificationTargets` (D-17) |
| G7 | Hộp thoại export liệt kê cột cụ thể | `BookExportColumns` (D-08) |
| G8 | Thẻ thống kê hiển thị "Hỏng / Mất" là hai số | `InventoryStatsDto` tách `DamagedCopies`, `LostCopies` (D-07, D-26) |
| G9 | Upload ảnh bìa (`pk()`, BR-22) và tải file mẫu import không có endpoint | `POST /api/books/{id}/cover`, `GET /api/books/import/template` (D-08) |
| G10 | Import không có cột mã vạch nhưng BR-19 cần | `BookImportRowDto.StartBarcode` tùy chọn (D-25) |
| G11 | Mã lỗi thiếu cho trả sách lặp, thu phạt lặp, SMTP test | `LOAN_ALREADY_RETURNED`, `FINE_ALREADY_PAID`, `SMTP_TEST_FAILED` |
| G12 | "Sinh viên · Khoa CNTT" ở thẻ độc giả không có trong SDD | Không thêm; FE ẩn (D-23) |
| G13 | Thông báo mẫu 'đổi vai trò chờ duyệt', 'có bản mới' không có yêu cầu chính thức | Không triển khai (D-24) |

### Thêm mới (5 kiểu; 84 → 89)
`Common/ContractVersion`, `Common/LibraryHoursDto`, `Books/BookExportColumns`, `Loans/FineSearchQuery`, `Notifications/NotificationTargets`.

### Sửa đổi
| Kiểu | Thay đổi | Loại | Tác động |
|---|---|---|---|
| `InventoryStatsDto` | `DamagedOrLostCopies` **đổi thành** `DamagedCopies` + `LostCopies` | **Breaking** (so v2.0) | Chưa có FE/BE nào dùng v2.0; FE mock/BE phải dùng hai trường mới |
| `BookDetailDto` | +`IsWishlisted?`, +`CanReview?` | Additive | Reader nhận giá trị, vai trò khác null |
| `BookLookupQuery` | +`ForCheckout`, +`UserCode`; thêm quy tắc kiểm tra | Additive | Hành vi cũ (isbn/barcode) không đổi |
| `FineDto` | +`ReaderUserCode?`, +`ReaderName?` | Additive | Có ở danh sách của thủ thư |
| `NotificationDto` | +`TargetTab?` | Additive | |
| `BookImportRowDto` | +`StartBarcode?` | Additive | |
| `ApiErrorCodes` | +3 mã | Additive | |
| `ValidationLimits` | +`UserCodeMaxLength` | Additive | |
| `LIBERO.Contracts.csproj` | `<Version>2.1.0</Version>` | — | |

Tài liệu: sửa sai v2.0 — OTP sai là **400** (trước ghi 409) (D-11).
Endpoint: 49 → **55** (48 theo SDD §4 + 7 đề xuất, mỗi cái có mã quyết định). `CONTRACT_MAPPING.md` và ma trận được sinh lại cho khớp.

### Kiểm chứng
Không có `dotnet` trong môi trường tạo thay đổi này: **chưa build, chưa test**. Chỉ chạy kiểm tra tĩnh bằng script (namespace khớp thư mục, `using` đủ/không thừa, không trùng tên kiểu, ngoặc cân bằng): đạt. v2.0 đã được xác nhận build được trên máy người dùng (DLL chứa `ReportSummaryDto`, `SystemConfigDto`), v2.1 chưa.

---

# Lịch sử v2.0 (24/10/2026, mở rộng từ v1)


Phiên bản: v2 (24/10/2026). Nền: bản v1 (50 kiểu: Common 4, Auth 6, Users 10, Books 13, Loans 13, Reservations 4).

## 1. Thay đổi so với v1

### 1.1 Thêm mới (34 kiểu → tổng 84)
| Nhóm | Kiểu thêm | Căn cứ |
|---|---|---|
| Common | `ApiErrorCodes` | BR-44 (lý do 409), UC-01, BR-28/29/30/31 |
| Books | `InventoryStatsDto`, `BookExportQuery`, `BookExportFormat`, `BookImportRowDto`, `BookImportPreviewDto`, `BookImportCommitRequest`, `BookImportResultDto` | UC-13 bước 2, [A3], [A4]; BR-23; SD-08 |
| Reviews | `ReviewDto`, `CreateReviewRequest` | UC-09, BR-10, BR-24, SDD §4 |
| Notifications | `NotificationType`, `NotificationDto`, `NotificationQuery`, `NotificationListDto` | UC-17, BR-25, SDD §3.3.11 |
| Dashboard | `DashboardDto`, `ReaderDashboardDto`, `LibrarianDashboardDto`, `AdminDashboardDto` | SCR-04/11/18, FR-LOAN-04, FR-RPT-01/02 |
| Reports | `ReportRange`, `ReportExportFormat`, `ReportSummaryQuery`, `ReportExportQuery`, `ReportSummaryDto`, `KpiDto`, `MonthlyTrendPointDto`, `MonthlyFinePointDto`, `TopBookDto` | UC-14, FR-RPT-03/04/05 |
| Admin | `BusinessParametersDto`, `SmtpSettingsDto`, `SystemConfigDto`, `UpdateBusinessParametersRequest`, `UpdateSmtpSettingsRequest`, `UpdateSystemConfigRequest`, `AuditLogDto` | UC-15, BR-35, BR-36, NFR-05 |

Không tạo DTO mới cho Wishlist (dùng lại `BookSummaryDto`), Categories/Authors (chỉ `CategoryDto` sẵn có), Roles/Permissions (RBAC cố định theo BR-32, không có API), Fines thu muộn (D-01), logout, upload ảnh bìa, background job (nội bộ).

### 1.2 Sửa đổi kiểu hiện có
| Kiểu | Thay đổi | Loại | Tác động |
|---|---|---|---|
| `UpdateProfileRequest` | Thêm `Email` (nullable, null = không đổi) | **Additive**, không phá | FE/BE chưa dùng; BE phải xử lý trùng Email (409). Xem D-09 |
| `ValidationLimits` | Thêm hằng: `ReviewCommentMaxLength`, `RatingMin/Max`, `CoverImageMaxBytes`, `ImportFileMaxBytes`, `SmtpServerMaxLength`, `NotificationTitle/MessageMaxLength` | Additive | Không |
| `ApiError` | Không đổi (`Code` đã nullable; nay có `ApiErrorCodes`) | — | — |

**Breaking change: không có.** Không đổi tên/xóa field hay DTO nào của v1. (Lưu ý: bản v1 chưa được FE hay BE tham chiếu, nên về thực tế chưa có tác động.)

### 1.3 File tài liệu
- `docs/api-contracts/CONTRACT_MAPPING.md` — viết lại: đủ 48 endpoint SDD §4 + 1 đề xuất, quy ước chung. Danh sách "điểm chờ xác nhận" của v1 (18 mục) được thay bằng mục 3 dưới đây.
- `docs/api-contracts/CONTRACT_TRACEABILITY_MATRIX.md` — mới.
- `docs/api-contracts/CONTRACT_CHANGELOG.md` — mới.
- Giữ thư mục `docs/api-contracts/` sẵn có thay vì tạo `docs/CONTRACT_*.md` để không tách đôi tài liệu.

## 2. Phần chưa thể kết luận do thiếu/mâu thuẫn tài liệu
- Nền tảng: Vision/List of Requirements nói *Web*, SRS gốc/yêu cầu dự án nói *WPF*; Test Plan §1 ghi DB *SQL Server*, SDD §3 và Vision ghi *PostgreSQL* (D-18).
- Các điểm `Needs clarification`/`Missing` trong ma trận (9 FR + 1 FR Missing, 6+1 BR).

## 3. Quyết định cần bạn xác nhận *(đã được chốt trong `ARCHITECTURE_DECISIONS.md`; bảng dưới giữ nguyên làm lịch sử, trạng thái trong ARCHITECTURE_DECISIONS.md mới là hiệu lực)*

Cột "Mặc định" là điều hiện đang có trong contract (hoặc chưa có).

| ID | Vấn đề | Phương án | Mặc định hiện tại | Đề xuất & lý do | Tác động |
|---|---|---|---|---|---|
| **D-01** | **Thu phạt tồn đọng.** BR-16: nếu chưa thu, Fine giữ `Unpaid` và độc giả bị khóa mượn/đặt (BR-05). Không có endpoint nào thu phạt sau khi đã trả sách (`return` chỉ có `CashCollected`) | A) thêm `POST /api/fines/{id}/collect` (Librarian) + `GET` khoản phạt chưa thu theo độc giả; B) chỉ cho thu lúc trả sách (độc giả nợ phạt không thể được mở lại) | Không có contract | **A.** B làm BR-05 thành khóa vĩnh viễn, trái mục tiêu BO-02/BR-16. | FE: màn thu phạt; BE: 1–2 endpoint + Audit "Thu phạt"; Test: AC-03 |
| **D-02** | Danh sách `ApiErrorCodes` và hình dạng `ApiError` | A) chấp nhận bộ mã hiện tại; B) chỉ dùng `Message` | Có bộ mã (đề xuất) | **A**: FE cần phân biệt lý do 409 (BR-44) mà không phân tích chữ | FE xử lý lỗi theo mã; BE dùng hằng; Test kiểm theo mã |
| **D-03** | **Mượn từ đơn Confirmed (BR-13).** DB có `Loans.ReservationId`; `CreateLoansRequest` không có | A) server suy từ bản sao đã giữ Confirmed cho đúng độc giả (BR-07(1) đã nói đúng điều kiện này); B) thêm `ReservationId` tùy chọn | A (không thêm field) | **A**: ít thay đổi, khớp BR-07(1); chỉ thêm B nếu thủ thư có thể chọn bản sao khác | BE: tìm đơn Confirmed → Completed trong transaction; Test: TC mượn từ đơn |
| **D-04** | Độc giả không đủ điều kiện: SDD quy định 409 + lý do | A) giữ 409 + `Code`; B) 200 với `IsEligible` + danh sách lý do | A | **A** (đúng SDD) + `ApiErrorCodes` | FE đọc `Code` để hiển thị |
| **D-05** | Quét **ISBN** tại quầy (UC-10/FR-DESK-02 nói "Barcode/ISBN") nhưng SD-05 chỉ tra theo barcode | A) chỉ barcode; B) ISBN → server chọn một bản `Available` | Chỉ barcode (`BookCopyIds`) | **A** cho giai đoạn đầu (barcode định danh đúng bản sao, phân biệt bản hỏng) | FE: ISBN chỉ dùng ở thêm sách |
| **D-06** | Thêm sách gửi **tên** tác giả/thể loại (find-or-create) hay **Id**; lọc thể loại theo Id hay tên | A) tên cho tạo/sửa, Id cho lọc; B) Id mọi nơi + endpoint tạo thể loại/tác giả | A | **A** (khớp prototype FR-BOOK-05, import theo tên). Không tạo CRUD thể loại/tác giả vì tài liệu không yêu cầu | BE: find-or-create trong transaction, chống trùng tên |
| **D-07** | Thống kê kho (`InventoryStatsDto`) route và phạm vi; số liệu **theo từng đầu sách** (đang mượn/hỏng/mất, low-stock) cho Manage Books | A) `GET /api/books/inventory/stats` toàn kho; B) kèm bộ lọc; C) thêm trường vào `BookSummaryDto` | Có DTO, route đề xuất | **A** trước; số liệu theo sách chỉ thêm khi UI yêu cầu (UC-13 bảng chỉ có tổng/khả dụng/trạng thái) | BE 1 endpoint đếm |
| **D-08** | Chưa định nghĩa: upload ảnh bìa (BR-22), tải file mẫu import, body commit import, cột export, sinh barcode cho bản sao import (BR-19) | A) `POST /api/books/{id}/cover` multipart; B) cover trong form tạo sách; ... | Không có DTO cho cover/template | **A** + commit gửi lại dòng hợp lệ + hỏi nhóm danh sách cột | Phase 3; chặn FR-BOOK-04/06/07 |
| **D-09** | Hồ sơ: Email có sửa được không (UC-18 [E3]); nhân viên có ô "Mật khẩu mới" trong hộp thoại hồ sơ (UC-18 bước 2) mà không có mật khẩu cũ | A) Email sửa được, đổi mật khẩu luôn qua `/api/me/password` | Email tùy chọn | **A**; xác nhận lại nhân viên | FE form hồ sơ |
| **D-10** | Hủy đặt giữ dùng `DELETE .../cancel` nhưng thực chất đổi trạng thái | A) giữ theo SDD; B) đổi `POST/PUT` | A | **A** để khớp SDD (đổi sau cần sửa SDD/Test) | Test case phải khớp |
| **D-11** | OTP sai/hết hạn/đã dùng: mã HTTP | 400 hoặc 409 | Ghi 409 `INVALID_OTP` | 400 (dữ liệu nhập sai) hoặc 409 — cần chốt | Test TC-AUTH |
| **D-12** | Đăng xuất (FR-AUTH-05) và "Ghi nhớ đăng nhập" (FR-AUTH-04) | A) JWT không trạng thái, đăng xuất ở client; B) endpoint logout + thu hồi; thêm `RememberMe` vào `LoginRequest` nếu đổi thời hạn token | Không có | **A** (SDD không có endpoint; đủ cho 1 thư viện nhỏ) | Nhỏ |
| **D-13** | Giờ mở cửa hiển thị ở màn hình đăng nhập (FR-AUTH-08, BR-37): `OpenTime/CloseTime` ở SystemConfigs nhưng endpoint đọc công khai không có | A) `GET /api/public/opening-hours`; B) cố định ở client | Không có | **A** khi làm Phase 3 | Thấp |
| **D-14** | KPI "Lượt mượn tháng này" vs kỳ chọn (3/6 tháng, năm); "Phạm vi" của hộp thoại xuất | A) KPI tính theo kỳ chọn; B) luôn theo tháng hiện tại | A, phạm vi = `Range` | **A**; xác nhận | Báo cáo |
| **D-15** | Người nhận email thử SMTP | A) email của Admin đang đăng nhập; B) nhập địa chỉ | Không body | **A** | Nhỏ |
| **D-16** | Audit Log có lọc (người dùng/hành động/thời gian)? | A) chỉ phân trang; B) thêm `AuditLogQuery` | A (`PagedQuery`) | **B** khi cần — tài liệu chỉ yêu cầu "tra cứu" | Nhỏ |
| **D-17** | `TargetScreen` của thông báo: tập giá trị; số chưa đọc đi cùng danh sách | A) liệt kê màn hình/tab; B) chuỗi tự do | Chuỗi tự do | **A** trước khi FE làm điều hướng | FE điều hướng |
| **D-18** | Nền tảng/CSDL mâu thuẫn tài liệu (Web vs WPF; PostgreSQL vs SQL Server) | Chốt trong SRS/SDD | Contracts không phụ thuộc | Chốt sớm (ảnh hưởng ví dụ Test Plan, không ảnh hưởng DTO) | Tài liệu |
| **D-19** | Quy ước thời gian | A) mọi `DateTimeOffset` là UTC; B) giờ địa phương | `DateTimeOffset` (UTC là đề xuất) | **A**; hiển thị đổi múi giờ ở client | BE lưu `timestamptz`/UTC |
| **D-20** | Phase đề xuất (ma trận §5): đọc `GET /api/admin/config` ở Phase 1, Audit ghi từ Phase 1 | Chấp nhận / đổi | Đã ghi | Chấp nhận | Thứ tự BE |
