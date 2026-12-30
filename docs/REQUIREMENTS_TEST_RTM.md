# LIBERO — Requirements Test RTM

> Phiên bản 1.3 · 30/12/2026 · Theo Test Plan 2.4. Truy vết từng yêu cầu trong
> phạm vi (FR, BR, DR, AC, UC, NFR) tới test case (workbook) hoặc test tự động (tên test). Không thay thế
> `CONTRACT_TRACEABILITY_MATRIX.md`.

## Quy ước

- `Passed (manual)`: ca thủ công trong `MANUAL_TEST_M1_M5.md` đạt (Trúc Anh chạy
  18/12/2026, nhóm xác nhận lại 21/12/2026; X-04…X-08 nhóm chạy 21/12/2026).
- `Passed (API)`: test xUnit (PostgreSQL thật qua Testcontainers) hoặc TC-* gắn
  với test đó pass từ đợt `TR-20261221-03` và được xác nhận lại ở `TR-20261230-08` (`TestResults/TR-08/api-tests.trx`).
- `Passed (LogicHarness)`: kiểm tra logic WPF pass trong `LogicHarness` (cập nhật tới `TR-20261230-08`).
- `Passed (NFR / Load)`: kiểm hiệu năng API bằng `k6` trong `PERFORMANCE_REPORT.md` (29/12/2026).
- `Một phần`: có test pass cho một phần yêu cầu; phần còn lại ghi trong ô. Vẫn
  tính là có test case khi đo bao phủ.
- `Not Executed`: ca đã thiết kế, chưa chạy.
- Ngoài phạm vi (Test Plan 2.3 §4.2) không tính vào bao phủ.

Bảng theo nhóm của bản 1.0 đã bỏ vì trùng và lệch với bảng dòng-một dưới đây.

## RTM dòng-một

### FR trong phạm vi (66)

| Requirement | Case | Trạng thái |
| --- | --- | --- |
| FR-AUTH-01 | M1-01, M1-02 | Passed (manual) |
| FR-AUTH-02 | M1-03, M1-04 | Passed (manual) |
| FR-AUTH-03 | `LoginEndpointTests.BR_28_Login_FifthWrongAttempt_Returns401ButLocksAccountWithReasonAndTimestamp`, `BR_28_Login_LockingAccount_NotifiesOnlyActiveAdminsOnce`, `AdminUsersUpdateLockEndpointsTests.BR_28_BR_36_Unlock_RestoresActive_ClearsReasonAndFailedLoginCount_AndAudits` | Passed (API); chưa có ca WPF riêng |
| FR-AUTH-04 | X-04; X-08; LogicHarness `RememberLoginTests` | Passed (manual) phần hiện/ẩn mật khẩu; phần "Ghi nhớ đăng nhập" Passed (LogicHarness, TR-20261221-04) + Passed (manual, X-08) |
| FR-AUTH-05 | X-02 | Passed (manual) |
| FR-AUTH-06 | M1-05…M1-07 | Passed (manual) |
| FR-AUTH-07 | E104-01…E104-03, TC-AUTH-001…003 | Passed (manual) + Passed (API) |
| FR-AUTH-08 | E110-01, E110-02 | Passed (manual) |
| FR-ACC-01 | M1-08, M1-09 | Passed (manual) |
| FR-ACC-02 | M1-10, M1-11 | Passed (manual) |
| FR-USER-01 | M4-07 | Passed (manual) |
| FR-USER-02 | M4-08 | Passed (manual) |
| FR-USER-03 | M4-12, X-02 | Passed (manual) |
| FR-USER-04 | M4-09…M4-11 | Passed (manual) |
| FR-CAT-01 | M1-12, M1-13 | Passed (manual) |
| FR-CAT-02 | M1-14 | Passed (manual) |
| FR-CAT-03 | `CatalogEndpointsTests.BE_201_FR_CAT_03_SearchBooks_PaginatesCorrectly` | Passed (API); chưa có ca WPF riêng |
| FR-CAT-04 | M1-15 | Passed (manual) |
| FR-CAT-05 | M1-14, M2-03, M2-04 | Passed (manual) |
| FR-CAT-06 | X-05; LogicHarness `Phase8Tests` (lọc Yêu thích theo từ khóa, không khớp, xóa lọc) | Passed (LogicHarness) + Passed (manual) |
| FR-RES-01 | M2-01, M2-02 | Passed (manual) |
| FR-RES-02 | M2-03, M2-04; `ReservationEndpointsTests.BE_301_AC_05_BR_38_BR_39_ConcurrentLastCopyReservations_OneCreated_One409_NonNegativeStock` | Passed (manual) + Passed (API), gồm tranh chấp bản cuối (AC-05) |
| FR-RES-03 | M2-05 | Passed (manual) |
| FR-RES-04 | M2-06 | Passed (manual) |
| FR-RES-05 | M2-07…M2-09 | Passed (manual) |
| FR-RES-06 | M5-07 | Passed (manual) |
| FR-WISH-01 | M1-16 | Passed (manual) |
| FR-WISH-02 | M1-16 | Passed (manual) |
| FR-REV-01 | E208-02 | Passed (manual) |
| FR-REV-02 | E208-01…E208-03 | Passed (manual) |
| FR-LOAN-01 | M3-06 | Passed (manual) |
| FR-LOAN-02 | `MyLoansAndFinesEndpointsTests.BE_304_NFR_06_LoansMine_ReturnsOnlyCallersLoans_NewestFirst_SupportsOnlyActiveAndPaging` | Một phần: API lịch sử đã pass; điều hướng tới đánh giá trên WPF Missing |
| FR-LOAN-03 | M3-11 | Passed (manual) |
| FR-LOAN-04 | E307-01 | Passed (manual) |
| FR-LOAN-05 | TC-LOAN-001…003 | Passed (API); phần hiển thị WPF của TC-LOAN-001 nhóm xác nhận đạt 21/12/2026 |
| FR-REN-01 | M3-07, M3-12, M5-03 | Passed (manual) |
| FR-DESK-01 | M3-01, M3-02, M3-13, M5-02 | Passed (manual) |
| FR-DESK-02 | M3-05 | Passed (manual) |
| FR-DESK-03 | M3-03, M3-04 | Passed (manual); phần in phiếu mượn ngoài phạm vi (Test Plan 2.3 §4.2) |
| FR-DESK-04 | M3-08, M3-09 | Passed (manual) |
| FR-DESK-05 | M3-09, TC-DESK-001…004 | Passed (manual) + Passed (API) |
| FR-DESK-06 | M3-10 | Passed (manual) |
| FR-DESK-07 | M5-01 | Passed (manual); phần in biên nhận ngoài phạm vi (Test Plan 2.3 §4.2) |
| FR-BOOK-01 | M4-01 | Passed (manual) |
| FR-BOOK-02 | M4-02, M4-03, M4-06 | Passed (manual) |
| FR-BOOK-03 | M4-04, M4-05; `CatalogEndpointsTests.SYS_DF06_*` | Passed (manual) + Passed (API) + Passed (LogicHarness) (đã mở sửa bản sao lẻ qua API ở `PUT /api/books/copies/{barcode}`) |
| FR-BOOK-04 | E210-01, E210-02 | Passed (manual) |
| FR-BOOK-05 | `CatalogEndpointsTests.BE_203_FR_BOOK_02_BR_19_D_06_D_25_BR_36_CreateBook_ValidRequest_CreatesBookCopiesAndAuditLog` (tên thể loại mới được tạo cùng sách), `BE_203_D_06_CreateBook_ReusesExistingCategoryAndAuthor_AccentAndCaseInsensitive` | Passed (API) |
| FR-BOOK-07 | LogicHarness `BookExportTests` (xuất CSV toàn kho không phân trang, theo bộ lọc, thoát ký tự, lỗi ghi file) | Một phần: xuất CSV ở client Passed (LogicHarness, TR-20261221-05); Excel, chọn cột và `GET /api/books/export` ngoài phạm vi |
| FR-BOOK-08 | `CatalogEndpointsTests.BE_202_BR_21_GetBookById_InactiveBook_Returns404ForReader_AndReturnsDetailForLibrarian`, `LoanServiceTests.FR_DESK_02_BR_21_Create_InactiveBook_IsNotFound_AndChangesNothing`, `DataModelTests.BE_002_UsersWithHistoryCannotBeDeleted` | Một phần: hành vi đầu sách vô hiệu hóa đã pass; chặn xóa cứng đầu sách có lịch sử chưa có test riêng |
| FR-RPT-01 | E307-01 | Passed (manual) |
| FR-RPT-02 | E307-01 | Passed (manual) |
| FR-RPT-03 | E307-02 | Passed (manual) |
| FR-RPT-04 | E307-02 | Passed (manual) |
| FR-RPT-05 | LogicHarness `Phase7Tests` (CSV báo cáo có BOM, đủ các phần, lỗi ghi file), `Phase7VmTests` (`ReportsViewModel.ExportCommand` ghi file, báo toast) | Một phần: xuất CSV ở client Passed (LogicHarness); PDF/Excel, chọn nội dung và `GET /api/reports/export` ngoài phạm vi |
| FR-CFG-01 | M5-04, M5-05 | Passed (manual) |
| FR-CFG-02 | M5-06 | Passed (manual) |
| FR-CFG-03 | M5-08 | Passed (manual) |
| FR-NTF-01 | E111-01 | Passed (manual) |
| FR-NTF-02 | E111-02 | Passed (manual) |
| FR-NTF-03 | TC-NTF-001…003 | Passed (API); chuỗi Mailpit đầu-cuối nhóm xác nhận đạt 21/12/2026 |
| FR-JOB-01 | M5-07, TC-DESK-006…007 | Passed (manual) + Passed (API) |
| FR-UI-01 | X-03 | Passed (manual) |
| FR-UI-02 | X-06; LogicHarness `Phase7VmTests.Routes`, `DemoAccountTests` (menu và route theo vai trò) | Passed (LogicHarness) + Passed (manual) |
| FR-UI-03 | X-01 | Passed (manual) |
| FR-UI-04 | X-07; LogicHarness (`IsEmpty`, `IsFilteredEmpty` ở Yêu thích, Thông báo, Tra cứu) | Passed (LogicHarness) + Passed (manual) |

| Ngoài phạm vi | Case | Trạng thái |
| --- | --- | --- |
| FR-AUTH-09 | TC-AUTH-006 | Ngoài phạm vi; đã xác nhận không có route refresh (Passed (API)) |
| FR-KIO-01…04 | – | Ngoài phạm vi: Kiosk chưa hiện thực |
| FR-BOOK-06 | – | Ngoài phạm vi: API import chưa triển khai |

### BR, DR và AC dòng-một

| Requirement | Case | Trạng thái |
| --- | --- | --- |
| BR-01 | M3-03, M5-04, M5-05 | Passed (manual) |
| BR-02 | M3-03 | Passed (manual) |
| BR-03 | M3-07, M3-12, M5-03 | Passed (manual) |
| BR-04 | M2-01, M2-05, M2-06, M5-07 | Passed (manual) |
| BR-05 | M3-09, M3-13, TC-DESK-001…004 | Passed (manual) + Passed (API) |
| BR-06 | M3-10 | Passed (manual) |
| BR-07 | M3-01, M3-02, M3-05, M3-13, TC-DESK-005 | Passed (manual) + Passed (API) |
| BR-08 | M1-14, M4-01 | Passed (manual) |
| BR-09 | M2-06, M2-08, M3-03, M5-07 | Passed (manual) |
| BR-10 | E208-01…E208-03 | Passed (manual) |
| BR-11 | M2-01, M5-06, M5-07, E104-01, TC-NTF-001…003 | Passed (manual) + Passed (API) |
| BR-12 | M3-01 | Passed (manual) |
| BR-13 | M3-04 | Passed (manual) |
| BR-14 | M2-07…M2-09 | Passed (manual) |
| BR-15 | M2-01, M2-02, TC-RES-001…004 | Passed (manual) + Passed (API) |
| BR-16 | M3-11, M5-01, M5-02 | Passed (manual) |
| BR-17 | M3-08, M3-09, TC-LOAN-001…003, TC-DESK-005…007 | Passed (manual) + Passed (API) |
| BR-18 | M3-10 | Passed (manual) |
| BR-19 | M4-04, M4-05 | Passed (manual) |
| BR-20 | M4-02, M4-03, M4-06 | Passed (manual) |
| BR-21 | `LoanReturnServiceTests.BR_21_Return_DeactivatedBookTitle_StillSucceeds`, `ReservationServiceTests.BR_21_Create_InactiveBook_NotFound_NoNewTransactionOnDeactivatedTitle`, `CatalogEndpointsTests.BE_202_BR_21_*` | Passed (API) |
| BR-22 | E210-01, E210-02 | Passed (manual) |
| BR-23 | – | Ngoài phạm vi cùng FR-BOOK-06 |
| BR-24 | E208-02, E208-03 | Passed (manual) |
| BR-25 | E111-01, E111-02 | Passed (manual) |
| BR-26 | M1-05…M1-07, M4-08 | Passed (manual) |
| BR-27 | M1-05, M1-10, M1-11, M4-08 | Passed (manual) |
| BR-28 | `LoginEndpointTests.BR_28_*` (16 test: khóa ở lần sai thứ 5, đồng thời, thông báo Admin, Audit), `AdminUsersUpdateLockEndpointsTests.BR_28_BR_36_Unlock_*` | Passed (API) |
| BR-29 | M1-04, M3-02, M4-09, M4-10 | Passed (manual) |
| BR-30 | M4-09…M4-11 | Passed (manual) |
| BR-31 | E104-01…E104-03, TC-AUTH-001…003 | Passed (manual) + Passed (API) |
| BR-32 | M1-01, M1-02, E307-01, X-02, TC-SEC-001…004 | Passed (manual) + Passed (API) |
| BR-33 | M4-08 | Passed (manual) |
| BR-34 | M4-12, X-02 | Passed (manual) |
| BR-35 | M5-04, M5-05, E110-02 | Passed (manual) |
| BR-36 | M5-08 | Passed (manual) |
| BR-37 | E110-01, E110-02 | Passed (manual) |
| BR-38 | M3-03, M3-04, M5-01, `Concurrency.LoanConcurrencyTests.*`, `CirculationJobsTests.BE_309_BR_38_*` | Passed (manual) + Passed (API) |
| BR-39 | M2-03, M2-04, `Data.RowLockTests.BE_002_BR_39_*`, `ReservationEndpointsTests.BE_301_AC_05_BR_38_BR_39_*` | Passed (manual) + Passed (API) |
| BR-40 | M1-16, E111-02, E208-03 | Passed (manual) |
| BR-41 | TC-SEC-001, TC-SEC-002, TC-AUTH-004, TC-AUTH-005 | Passed (API) |
| BR-42 | TC-SEC-003, TC-SEC-004 | Passed (API) |
| BR-43 | `ReaderEligibilityEndpointsTests.BE_302_BR_43_UnknownOrWildcardCode_Returns404`, `ReservationEndpointsTests.BE_301_BR_43_MissingBook_Returns404`, `LoanReturnServiceTests.BR_43_BR_44_*` | Passed (API) |
| BR-44 | TC-RES-001…002, TC-DESK-005, `LoanReturnEndpointsTests.BE_303_BR_21_BR_44_*` | Passed (API) |
| BR-45 | E210-02, E208-03, TC-DATA-005, các test `BR_45_*` (400 + FieldErrors) | Passed (manual) + Passed (API) |
| DR-01 | M1-05, M1-06 | Passed (manual) |
| DR-02 | `RegisterEndpointTests.BR_26_Register_DuplicateIdentityNumber_Returns409_DuplicateIdentityNumber`, `BR_26_Register_SameIdentityNumberAtOnce_ExactlyOneSucceeds_OtherGets409` | Một phần: IdentityNumber duy nhất đã pass; UserCode duy nhất chưa có test riêng |
| DR-03 | M4-02, M4-03 | Passed (manual) |
| DR-04 | M4-05 | Passed (manual) |
| DR-05 | M3-03, M3-08 | Passed (manual) |
| DR-06 | M3-11, M5-01 | Passed (manual) |
| DR-07 | M2-01, M5-07 | Passed (manual) |
| DR-08 | M2-06…M2-09, M5-07 | Passed (manual) |
| DR-09 | TC-DATA-001…004 | Passed (API) (DB) |
| DR-10 | TC-DATA-005 | Passed (API); SRS sửa FineRate > 0 theo D-19 |
| DR-11 | `BookReviewEndpointsTests.BR_10_BR_24_ConcurrentReviews_SameUserConflictAndDifferentUsersAccurateAverage` | Một phần: duy nhất (UserId, BookId) đã pass; giới hạn 1.000 ký tự chưa đối chiếu |
| AC-01 | M1-01, M1-02 | Passed (manual) |
| AC-02 | TC-SEC-001…004 | Passed (API) |
| AC-03 | M3-02, M3-12, M3-13, M5-05 | Passed (manual) |
| AC-04 | M2-03, M2-06, M2-08, M3-03, M3-04, M3-08, M5-07 | Passed (manual) |
| AC-05 | `LoanConcurrencyTests.BE_311_AC_05_BR_38_BR_39_FourLibrariansRaceLastCopy_ExactlyOne201_Three409_ZeroStock`, `ReservationEndpointsTests.BE_301_AC_05_BR_38_BR_39_ConcurrentLastCopyReservations_OneCreated_One409_NonNegativeStock` | Passed (API) (đồng thời trên PostgreSQL thật) |
| AC-06 | M3-09, M3-10 | Passed (manual) |
| AC-07 | M5-04, M5-05 | Passed (manual) |
| AC-08 | TC-DESK-001…004 | Passed (API) |
| AC-09 | E104-02, E104-03, TC-AUTH-001…003 | Passed (manual) + Passed (API) |
| AC-10 | TC-RES-001, TC-RES-002 | Passed (API) |
| AC-11 | Missing | Ngoài phạm vi: Kiosk chưa hiện thực |
| AC-12 | TC-LOAN-001…003 | Passed (API); hiển thị WPF nhóm xác nhận đạt 21/12/2026 |

### Use Case dòng-một (UC-01 … UC-20)

| Mã UC | Tên Use Case | FR liên quan | Case / Test đối chiếu | Trạng thái |
| --- | --- | --- | --- | --- |
| UC-01 | Đăng nhập & Phân quyền | FR-AUTH-01…05, 08, FR-UI-02 | M1-01…04, E110-01…02, X-02, X-04, X-06, X-08; `LoginEndpointTests`, `JwtAuthTests`, `EndpointAuthorizationMatrixTests` | Passed (manual + API + LogicHarness); FR-AUTH-09, FR-KIO-* ngoài phạm vi |
| UC-02 | Đăng ký tài khoản độc giả | FR-AUTH-06 | M1-05…07, `[Module1 -6]`; `RegisterEndpointTests`, `ValidationTests` | Passed (manual + API + LogicHarness) |
| UC-03 | Khôi phục mật khẩu qua OTP | FR-AUTH-07 | E104-01…03, TC-AUTH-001…003; `ForgotPasswordEndpointTests`, `ResetPasswordEndpointsTests` | Passed (manual + API) |
| UC-04 | Quản lý tài khoản người dùng | FR-USER-01…04 | M4-07…12, X-02; `AdminUsersEndpointTests`, `AdminUsersUpdateLockEndpointsTests` | Passed (manual + API) |
| UC-05 | Tra cứu & Lọc danh mục sách | FR-CAT-01…03, 05, 06 | M1-12…14, X-05; `CatalogEndpointsTests`, `Phase7VmTests` | Passed (manual + API + LogicHarness) |
| UC-06 | Xem chi tiết sách & Đặt giữ online | FR-CAT-04, FR-RES-01, 02 | M1-15, M2-01…04, TC-RES-001…004; `ReservationEndpointsTests` | Passed (manual + API) |
| UC-07 | Hủy đặt giữ sách trực tuyến | FR-RES-03, 04 | M2-05, M2-06; `ReservationEndpointsTests`, `ReservationServiceTests` | Passed (manual + API) |
| UC-08 | Quản lý danh sách yêu thích | FR-WISH-01, 02 | M1-16, X-05; `WishlistEndpointsTests`, `Phase8Tests` | Passed (manual + API + LogicHarness) |
| UC-09 | Viết đánh giá & Nhận xét | FR-REV-01, 02 | E208-01…03; `BookReviewEndpointsTests` | Passed (manual + API) |
| UC-10 | Thực hiện mượn sách tại quầy | FR-DESK-01…03 | M3-01…05, M3-13, M5-02, TC-DESK-005; `CreateLoansEndpointsTests`, `LoanConcurrencyTests` | Passed (manual + API); phần in phiếu ngoài phạm vi |
| UC-11 | Thực hiện trả sách & Thu phạt | FR-DESK-04…07 | M3-08…10, M5-01, TC-DESK-001…004; `LoanReturnEndpointsTests`, `FineCollectionEndpointsTests` | Passed (manual + API); phần in biên nhận ngoài phạm vi |
| UC-12 | Gia hạn mượn sách online | FR-REN-01 | M3-07, M3-12, M5-03; `LoanRenewalEndpointsTests`, `RenewalRulesTests` | Passed (manual + API) |
| UC-13 | Quản lý danh mục sách & Kho | FR-BOOK-01…05, 07, 08 | M4-01…06, E210-01…02, `[Module4 -3]`, `[Module4 -4]`; `CatalogEndpointsTests`, `BookExportTests`, `ApiBookServiceTests` | Passed (API + LogicHarness + manual/UI); FR-BOOK-06 (import Excel) ngoài phạm vi |
| UC-14 | Báo cáo thống kê & Dashboard | FR-RPT-01…05 | E307-01…02; `DashboardEndpointsTests`, `ReportsEndpointsTests`, `Phase7Tests`, `Phase7VmTests` | Passed (manual + API + LogicHarness); xuất PDF/Excel ngoài phạm vi |
| UC-15 | Cấu hình hệ thống & Audit Log | FR-CFG-01…03 | M5-04…06, M5-08, TC-DATA-003…005; `AdminConfigReadEndpointTests`, `AdminConfigWriteEndpointTests`, `AuditLogsEndpointTests` | Passed (manual + API + LogicHarness) |
| UC-16 | Xác nhận / Từ chối đơn đặt giữ | FR-RES-05 | M2-07…09; `ReservationEndpointsTests` | Passed (manual + API) |
| UC-17 | Xem & Quản lý thông báo | FR-NTF-01, 02 | E111-01…02; `NotificationEndpointsTests`, `NotificationServiceTests` | Passed (manual + API) |
| UC-18 | Quản lý hồ sơ cá nhân & Đổi mật khẩu | FR-ACC-01, 02 | M1-08…11; `MeEndpointsTests`, `Phase8Tests`, `WindowShellTests` | Passed (manual + API + LogicHarness) |
| UC-19 | Theo dõi sách đang mượn, lịch sử & tiền phạt | FR-LOAN-01…05 | M3-06, M3-11, TC-LOAN-001…003; `MyLoansAndFinesEndpointsTests` | Một phần: API & tra cứu đạt; điều hướng tới đánh giá trên WPF còn thiếu |
| UC-20 | Xử lý tự động theo lịch | FR-JOB-01, FR-NTF-03, FR-RES-06 | M5-07, TC-DESK-006…007, TC-NTF-001…003; `CirculationJobsTests`, `EmailOutboxDispatcherTests`, `MailpitDeliveryTests` | Passed (manual + API + Mailpit) |

### Phi chức năng dòng-một (NFR-01 … NFR-14)

| Mã NFR | Mô tả ngắn | Cách kiểm chứng / Bằng chứng | Trạng thái |
| --- | --- | --- | --- |
| NFR-01 | Chuyển đổi màn hình ≤ 1 giây | Điều hướng trong bộ nhớ ở WPF (`NavigationService`, `X-01`, kiểm chứng định tính trên desktop) | Passed (manual) |
| NFR-02 | Tìm kiếm & lịch sử mượn < 2 giây | Đo tải bằng `k6` (`PERFORMANCE_REPORT.md` §4: p95 Tìm sách 17,2 ms, Lịch sử mượn 26,1 ms ở 100 client) | Passed (NFR / Load) |
| NFR-03 | Đáp ứng đồng thời 50–100 client | Đo tải 50 & 100 VU (`PERFORMANCE_REPORT.md` §4: 0% lỗi trên 9.918 request); khóa tranh chấp `LoanConcurrencyTests`, `ReservationEndpointsTests` | Passed (NFR / Load + API) |
| NFR-04 | 500–700 tài khoản, phân trang server | Đo tải với 725 tài khoản (`PERFORMANCE_REPORT.md`: p95 `GET /api/admin/users` 6,0 ms) + test phân trang `CatalogEndpointsTests`, `AdminUsersEndpointTests` | Passed (NFR / Load + API) |
| NFR-05 | Băm BCrypt, mã hóa App Password SMTP, không lộ bí mật | `SkeletonTests` (BCrypt), `AdminConfigWriteEndpointTests.NFR_05_*`, `EmailOutboxDispatcherTests.NFR_05_*`, `MailKitSmtpMailerTests` | Passed (API) |
| NFR-06 | JWT Bearer & RBAC tại server từng request | `EndpointAuthorizationMatrixTests`, `EndpointAuthorizationAllowedRoleTests`, `JwtAuthTests` | Passed (API) |
| NFR-07 | HTTPS + chuyển hướng 308 | Ngoài phạm vi giai đoạn dev (reverse proxy TLS khi triển khai, Test Plan §4.2) | Ngoài phạm vi |
| NFR-08 | Giao dịch DB & khóa bi quan `FOR UPDATE` | `RowLockTests`, `LoanConcurrencyTests`, `ReservationEndpointsTests`, `CatalogEndpointsTests.SYS_DF06_*` | Passed (API) |
| NFR-09 | Độ sẵn sàng ≥ 99% giờ mở cửa | Chỉ đo sau triển khai (Test Plan §4.2) | Ngoài phạm vi |
| NFR-10 | Sao lưu tự động hằng ngày (`BackupJob`) | Ngoài phạm vi (`BackupJob` chưa hiện thực, Test Plan §4.2) | Ngoài phạm vi |
| NFR-11 | Tiếng Việt, thông báo lỗi rõ, truy cập & XAML | `tools/xaml_check.py` (0 lỗi), kiểm tra `FieldErrors` BR-45, `MANUAL_TEST_M1_M5.md` (X-01, X-03) | Passed (Static + API + manual) |
| NFR-12 | Desktop WPF Windows (.NET 8), tối thiểu 1100 px, thu gọn sidebar | `WindowShellTests`, `DecorLayoutTests`, `X-06`, build Release `src/LIBERO` | Passed (LogicHarness + manual) |
| NFR-13 | Kiến trúc 3 tầng độc lập (API .NET 10 không tham chiếu WPF) | `SkeletonTests.BE_001_NFR_13_Api_Targets_Net10_And_DoesNotReference_Wpf`, build độc lập 3 project trên CI | Passed (API + CI) |
| NFR-14 | Tham số nghiệp vụ & SMTP cấu hình động trong DB | `AdminConfigWriteEndpointTests.BR_35_*`, `DataModelTests.DR_09_*`, M5-04…M5-06 | Passed (API + manual) |

## Tổng hợp bao phủ (Test Plan §11, §18)

| Nhóm | Trong phạm vi | Có test case | Ghi chú |
| --- | ---: | ---: | --- |
| FR | 66 | 66 | Một phần: FR-LOAN-02, FR-BOOK-07, FR-BOOK-08, FR-RPT-05; FR-DESK-03, FR-DESK-07 không kiểm phần in |
| BR | 44 | 44 | BR-23 ngoài phạm vi |
| DR | 11 | 11 | DR-02, DR-11 Một phần; DR-12 ngoài phạm vi |
| AC | 11 | 11 | AC-11 ngoài phạm vi |
| UC | 20 | 20 | UC-01, 10, 11, 13, 14, 19 có phần nhỏ ngoài phạm vi (Kiosk, in phiếu, import/export Excel/PDF) |
| NFR | 11 | 11 | NFR-07, NFR-09, NFR-10 ngoài phạm vi |
