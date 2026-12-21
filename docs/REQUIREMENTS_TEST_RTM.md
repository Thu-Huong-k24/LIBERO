# LIBERO — Requirements Test RTM

> Phiên bản 1.2 · 21/12/2026 · Theo Test Plan 2.3. Truy vết từng yêu cầu trong
> phạm vi tới test case (workbook) hoặc test tự động (tên test). Không thay thế
> `CONTRACT_TRACEABILITY_MATRIX.md`.

## Quy ước

- `Passed (manual)`: ca thủ công trong `MANUAL_TEST_M1_M5.md` đạt (Trúc Anh chạy
  18/12/2026, nhóm xác nhận lại 21/12/2026; X-04…X-08 nhóm chạy 21/12/2026).
- `Passed (API)`: test xUnit (PostgreSQL thật qua Testcontainers) hoặc TC-* gắn
  với test đó pass trong đợt `TR-20261221-03` (`TestResults/TR-03/api-tests.trx`).
- `Passed (LogicHarness)`: kiểm tra logic WPF pass trong `TestResults/TR-03/logic-harness.log`.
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
| FR-BOOK-03 | M4-04, M4-05 | Passed (manual) |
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

## Tổng hợp bao phủ (Test Plan §11, §18)

| Nhóm | Trong phạm vi | Có test case | Ghi chú |
| --- | ---: | ---: | --- |
| FR | 66 | 66 | Một phần: FR-LOAN-02, FR-BOOK-07, FR-BOOK-08, FR-RPT-05; FR-DESK-03, FR-DESK-07 không kiểm phần in |
| BR | 44 | 44 | BR-23 ngoài phạm vi |
| DR | 11 | 11 | DR-02, DR-11 Một phần; DR-12 ngoài phạm vi |
| AC | 11 | 11 | AC-11 ngoài phạm vi |
