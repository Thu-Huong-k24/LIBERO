# LIBERO — Test Report

> Mẫu báo cáo. Không điền `Passed` nếu không có bằng chứng chạy. Mỗi đợt chạy
> tạo một mục mới, không ghi đè kết quả cũ.

## Đợt TR-20261230-08 (hiện hành): xử lý toàn bộ lỗi High và Low còn mở (`SYS-DF06`, `CR-36/39/40`, `ST-06/08`, `DOC-04/05`)

Chạy trên **PR #60** (đã pass CI run [`52757799562`](https://github.com/Thu-Huong-k24/LIBERO/actions/runs/52757799562) và merge vào `master` ở `7022979`, tách từ `cdd138c`). Người chạy: Antigravity agent, GitHub Actions CI & test tay WPF của nhóm. Ngày 30/12/2026.

| Nhóm | Passed | Failed | Skipped | Bằng chứng / Ghi chú |
| --- | ---: | ---: | ---: | --- |
| API xUnit (Testcontainers PostgreSQL + Mailpit — local & CI `backend`) | 1.795 | 0 | 0 | Local `TestResults/TR-08/api-tests.trx` (`5m 33s`) & CI `backend` job `163290790035` (`5m 31s`): **1.795/1.795 Pass**, coverage **95,5% line** (`6.305/6.599`), **84,6% branch** (`1.745/2.062`) cho `LIBERO.Api` (`95,8%`) + `LIBERO.Contracts` (`90,4%`) |
| LogicHarness (local & CI `client`) | 1.855 | 0 | 0 | Local `dotnet run --project tests/LogicHarness -c Release` & CI `client` job `163290789723` (`logic-harness.log`): `TỔNG: 1855 đạt, 0 lỗi (1855 kiểm tra)` |
| NUnit Lab 3 (`LIBERO.NUnitTests`) | 72 | 0 | 0 | `dotnet test labs/Lab3_Lab4/Lab3_Automation_Test/LIBERO.NUnitTests/LIBERO.NUnitTests.csproj -c Release`: **72/72 Pass** |
| Build `-warnaserror` (Contracts, Api, Api.Tests) & build WPF (`Release`) | – | – | – | 0 warning, 0 error (local & CI) |
| XAML check (`python tools/xaml_check.py src/LIBERO`) | – | – | – | 0 lỗi (9 chú ý) |
| CI PR Log (`pr-log`) | – | – | – | CI job `163290789452` (`PR-60.md`): pass |
| Manual WPF (`[Module4 -4]` / `SYS-DF06`, kiểm tra tay `ST-06`, `ST-08`) | Đạt | 0 | 0 | Nhóm chạy tay trực tiếp `LIBERO.exe` kết nối `LIBERO.Api` + PostgreSQL dev-seed ngày 30/12/2026: sửa bản sao lẻ lưu DB (`[Module4 -4]`), tìm kiếm nhanh trên các màn bổ sung (`ST-06`) và cấu hình tham số (`ST-08`) đều đạt |

### Thay đổi chính và trạng thái defect

- **High — `SYS-DF06` (`Closed`):** Nâng `LIBERO.Contracts` lên `v2.3.0` (`UpdateBookCopyRequest`, `BookCopyDto.ShelfLocation`/`Notes`), thêm `#56 GET /api/books/{id}/copies` và `#57 PUT /api/books/copies/{barcode}` (`CatalogQueries`, `BookAdminService`, `BooksController`), nối `ApiBookService` và mở lại chỉnh sửa trong `BookCopiesDialogViewModel`/`ManageBooksViewModel`. API xUnit, LogicHarness và chạy tay trực tiếp `[Module4 -4]` trên WPF đều đạt.
- **Low — `CR-36`, `CR-39`, `CR-40`, `ST-06`, `ST-08`, `DOC-04`, `DOC-05` (`Closed`):**
  - `CR-36`: `MailKitSmtpMailer.BuildMessage` dùng `MailboxAddress.TryParse` (ném `ArgumentException` thay vì `ParseException`) và `EmailOutboxDispatcher` bắt thêm `FormatException` để đánh dấu `Failed` thay vì dừng lô.
  - `CR-39`: `ApiFactory` bổ sung `Jobs:Enabled=false`.
  - `CR-40`: `ReservationReminderService` phân biệt thông báo/email cho đơn `Pending` (đang chờ xác nhận) với `Confirmed` (đến quầy nhận sách) theo BR-13.
  - `ST-08`: Đồng bộ `SystemSettingsRules` với `SystemConfigService` & SRS §4.6 (`MaxBooks 1–50`, `LoanDays 1–90`, `FineRate > 0`).
  - `ST-06`: Bật `CanSearch` trên thanh tìm kiếm trên cùng cho `ReaderDashboardViewModel`, `LibrarianDashboardViewModel`, `AdminDashboardViewModel`, `ReportsViewModel`, `DeskViewModel` (cả 3 tab) và đồng bộ chuyển tab trong `ShellViewModel`.
  - `DOC-04`, `DOC-05`: Cập nhật `LIBERO_Test_Plan.md` (v2.4), `TEST_CASE_WORKBOOK.md` (v1.2) và `REQUIREMENTS_TEST_RTM.md` (v1.3, bổ sung bảng UC-01…20 và NFR-01…14).
- **Medium giữ nguyên theo phạm vi:** `SYS-DF07` (Import/Export Excel qua API, ngoài phạm vi Test Plan §4.2) và `DOC-06` (chưa bổ sung tài liệu thiết kế test hộp trắng).

Danh sách đầy đủ: [DEFECT_LIST](DEFECT_LIST.md), 83 mục (**81 Closed**, **0 Fixed**, **2 Open Medium** là `SYS-DF07` và `DOC-06` — **0 lỗi High/Low còn mở**).

### Kết luận đợt chạy (đối chiếu Test Plan §11)

- **Đạt đầy đủ tiêu chí kết thúc §11 và đã merge vào `master` (`7022979` via PR #60):** Không còn lỗi Critical, High hoặc Low mở (0 lỗi High/Low mở; chỉ giữ nguyên 2 mục Medium ngoài phạm vi/tài liệu bổ sung là `SYS-DF07` theo §4.2 và `DOC-06`).
- Toàn bộ suite tự động và CI đều đạt **100% (0 Failed, 0 Skipped)**: **1.795/1.795 API xUnit**, **1.855/1.855 LogicHarness**, **72/72 NUnit Lab 3**, CI run [`52757799562`](https://github.com/Thu-Huong-k24/LIBERO/actions/runs/52757799562) (`backend`, `client`, `pr-log` xanh).
- Bộ System Test Lab 4 (`System Test Case.xlsx`): **44 Pass / 1 Fail (`[Module4 -5]` / `SYS-DF07` ngoài phạm vi §4.2) / 0 Untested** trên 45 ca (**100%** Test coverage, **97,78%** Pass coverage); `SYS-DF06` chuyển **Closed**.

---

## Đợt TR-20261229-07 (bổ sung, đã có TR-20261230-08): coverage, đo tải, chạy lại ca WPF còn treo

Chạy trên `master` sau PR #59, kèm thay đổi của đợt này (cùng commit với mục này). Người chạy: Claude Code (agent), theo yêu cầu của nhóm. Ngày 29/12/2026.

| Nhóm | Passed | Failed | Ghi chú |
| --- | ---: | ---: | --- |
| API xUnit (Testcontainers PostgreSQL) | 1.776 | 0 | Gồm ca mới `reader@lib..vn` |
| LogicHarness | 1.831 | 0 | |
| NUnit Lab 3 | 72 | 0 | Bốn test fail của TR-06 đã hết sau PR #59 |
| Ca WPF Module1 -6, Module4 -3 | 2 | 0 | Xem dưới |

Build `-warnaserror` cho Contracts, Api, Api.Tests và build WPF: không lỗi.

**Cách chạy ca WPF:** app WPF và API thật trên PostgreSQL tạm (chỉ `0001_dev_seed.sql`), điều khiển bằng Windows UI Automation và đối chiếu ảnh chụp cửa sổ cùng dữ liệu trong DB. **Đây không phải test tay của thành viên nhóm**, và không chạy lại toàn bộ bộ ca thủ công.

- Module1 -6 đạt. Trong lúc chạy phát hiện server vẫn nhận email `reader@lib..vn` (HTTP 201); đã viết test tái hiện, sửa `AccountRules.ValidateEmail`, kiểm lại.
- Module4 -3 đạt cả trên giao diện lẫn khi gọi API trực tiếp.
- Luồng đặt giữ, xác nhận, cho mượn từ đơn giữ, trả sách: chạy trọn, trạng thái cuối `Completed` / `Returned`.
- SYS-DF02, SYS-DF05 chuyển **Closed**. SYS-DF06, SYS-DF07 vẫn mở.

**Độ phủ mã** (`bash tools/coverage/run-coverage.sh`, gộp test API và LogicHarness, bỏ migration):

| Phần | Dòng |
| --- | ---: |
| `LIBERO.Api` | 95,5% |
| `LIBERO.Contracts` | 81,6% |
| Mã client được LogicHarness biên dịch | 80,8% |
| Chung | 87,4% (nhánh 73,2%) |

Con số client **không** gồm XAML, View và các phần WPF mà LogicHarness không biên dịch.

**Hiệu năng:** xem [PERFORMANCE_REPORT](PERFORMANCE_REPORT.md).

**Lệch phát hiện thêm, chưa xử lý:** màn cấu hình ghi MaxBooks 1–20, LoanDays 1–60, còn SRS mục 4 ghi 1–50 và 1–90.

### Defect tại thời điểm kết thúc đợt

| ID | Severity | Mô tả | Trạng thái |
| --- | --- | --- | --- |
| SYS-DF02 | Medium | Kiểm tra CCCD/thẻ SV, email, số điện thoại | Closed |
| SYS-DF05 | High | Kiểm tra ISBN, giá, năm xuất bản khi thêm/sửa sách | Closed |
| SYS-DF06 | High | Chế độ API chưa hỗ trợ sửa bản sao lẻ (Module4 -4) | **Open** |
| SYS-DF07 | Medium | Import/Export Excel chưa nối API (Module4 -5), ngoài phạm vi | Open |
| DFID001–004 | Medium | `FormValidation` kiểm tra email, số điện thoại | Closed (NUnit 72/72) |
| SYS-DF01, 03, 04, 08, 09 | – | Đã nối WPF | Closed |

Danh sách đầy đủ (gồm cả lỗi từ code review, static testing và rà tài liệu): [DEFECT_LIST](DEFECT_LIST.md), 83 mục, 10 còn mở, trong đó một mục High (SYS-DF06).

Kết quả theo bộ Lab 4: System Test 43 Pass / 2 Fail trên 45 ca; Unit Test 72/72 Pass.

### Kết luận đợt chạy (đối chiếu Test Plan §11)

**Chưa đạt tiêu chí kết thúc:** còn SYS-DF06 (High) mở và chưa có ngoại lệ được duyệt bằng văn bản. Đợt này không chạy lại toàn bộ 80 ca thủ công; kết quả thủ công vẫn là của đợt TR-20261221-04.

## Đợt TR-20261221-06: chạy lại toàn bộ và đối chiếu defect log Lab 4

Chạy lại toàn bộ test tự động trên `master` để chuẩn bị vấn đáp, và đưa các defect trong `labs/Lab3_Lab4/Lab4_PerformTest_And_Report/*Defect Log.xls` vào báo cáo. Các đợt trước (TR-04, TR-05) ghi "không có defect mở" chỉ tính defect của API xUnit, LogicHarness và manual; không tính defect của bộ NUnit Lab 3 và System Test Lab 4. Mục này thay cho câu đó.

| Trường | Giá trị |
| --- | --- |
| SHA / branch | `2354eec` / `master` (cây làm việc có thêm tài liệu chưa commit: `docs/KICH_BAN_DEMO.md`, `docs/HUONG_DAN_CHAY_TEST.md`; mã sản phẩm không đổi) |
| Người chạy | Claude Code (agent), theo yêu cầu của nhóm |
| Ngày (Asia/Ho_Chi_Minh) | 21/12/2026 |
| Máy | `DESKTOP-93BBH64` / Windows 11 Home 10.0.26200 / .NET SDK 10.0.405 |

| Nhóm | Passed | Failed | Blocked | Not Executed | Bằng chứng |
| --- | ---: | ---: | ---: | ---: | --- |
| API xUnit (Testcontainers PostgreSQL) | 1.734 | 0 | 0 | 0 | `TestResults/TR-06/api-tests.log`, `api-tests.trx`: `Passed: 1734, Total: 1734, Duration: 10 m 39 s` |
| LogicHarness | 1.815 | 0 | 0 | 0 | `TestResults/TR-06/logic-harness.log`: `TỔNG: 1815 đạt, 0 lỗi` |
| NUnit Lab 3 (`LIBERO.NUnitTests`) | 68 | **4** | 0 | 0 | `TestResults/TR-06/nunit.trx`: `Failed: 4, Passed: 68, Total: 72` |
| Manual | – | – | – | – | Không chạy lại đợt này; giữ kết quả 80/80 của TR-04 |

Lệnh đã chạy:
- `dotnet build src/LIBERO -c Release` (0 warning, 0 error)
- `dotnet run --project tests/LogicHarness -c Release` (mã thoát 0)
- `dotnet test tests/LIBERO.Api.Tests -c Debug --logger "trx;LogFileName=api-tests.trx" --results-directory TestResults/TR-06 --blame-hang --blame-hang-timeout 5m`
- `dotnet test labs/Lab3_Lab4/Lab3_Automation_Test/LIBERO.NUnitTests/LIBERO.NUnitTests.csproj --logger "trx;LogFileName=nunit.trx" --results-directory TestResults/TR-06`

Bốn test NUnit fail là lỗi thật của `src/LIBERO/Helpers/FormValidation.cs` (regex ở dòng 8 và 9), không phải lỗi môi trường. Test được giữ nguyên, không sửa cho qua.

### Defect

| ID (log Lab) | Mức độ | Test / vị trí | Mô tả | Trạng thái |
| --- | --- | --- | --- | --- |
| DFID001 | Medium | `FormValidationEmailTests.UTCID05_ConsecutiveDotsDomain_ShouldReturnFalse` | `IsValidEmail("reader@lib..vn")` trả `true`: `EmailPattern` không chặn hai dấu chấm liên tiếp | Open (xác nhận fail ở đợt này) |
| DFID002 | Medium | `FormValidationEmailTests.UTCID06_EmailExceeding100Chars_ShouldReturnFalse` | `IsValidEmail` chấp nhận email 101 ký tự, vượt `ValidationLimits.Email` | Open (xác nhận fail ở đợt này) |
| DFID003 | Medium | `FormValidationPhoneTests.UTCID05_ThirteenDigitPhone_ShouldReturnTrue` | `IsValidPhone("0912345678901")` (13 chữ số) trả `false` vì `PhonePattern` là `^\+?\d{9,12}$`; test kỳ vọng `true` | Open (xác nhận fail ở đợt này) |
| DFID004 | Medium (Priority Low) | `FormValidationPhoneTests.UTCID06_PlusPrefixedPhone_ShouldReturnFalseToMatchBackend` | `IsValidPhone("+84912345678")` trả `true` do `\+?` tùy chọn; backend `RegisterService` chỉ nhận chữ số | Open (xác nhận fail ở đợt này) |
| SYS-DF02 | Medium | System Test, Module1 (UC-02, UC-18) | `RegisterService` chấp nhận chuỗi không hợp lệ | Open theo log Lab 4 (16/12); **chưa kiểm lại trong mã ở đợt này** |
| SYS-DF05 | High | System Test, Module4 (UC-13, BR-20) | Validate thêm/sửa sách ở `AddEditBookViewModel` và `BookAdminService` | Open theo log Lab 4 (16/12); **chưa kiểm lại trong mã ở đợt này** |
| SYS-DF06 | High | System Test, Module4 (UC-13) | Chế độ API chưa hỗ trợ sửa bản sao lẻ (`SetCopyConditionAsync`, `UpdateCopyAsync`) | Open theo log Lab 4 (16/12); **chưa kiểm lại trong mã ở đợt này** |
| SYS-DF07 | Medium (Priority Low) | System Test, Module4 (BR-23) | Import/Export danh mục chưa nối API | Open theo log Lab 4; ngoài phạm vi (Test Plan 2.3 §4.2) |
| SYS-DF01, 03, 04, 08, 09 | – | Quên mật khẩu/OTP, đánh giá, chuông thông báo, báo cáo, ghi nhớ đăng nhập | Đã nối WPF | Closed theo log Lab 4 |

Ô ngày của SYS-DF09 trong `System Test Defect Log.xls` đang lưu dạng số `46377.0`, cần sửa định dạng thành ngày.

Chưa kiểm chứng: manual WPF không chạy lại; bốn lỗi System (SYS-DF02, 05, 06, 07) chưa được đối chiếu lại với mã hiện tại; chưa sửa `FormValidation.cs`. Bao phủ theo Test Plan 2.3 không đổi (66/66 FR, 44/44 BR có test case), nhưng **có 4 defect Medium mở ở NUnit Lab 3** và các defect System nêu trên.

---

## Đợt TR-20261221-05 (bổ sung cho TR-20261221-03)

Đợt nhỏ sau khi rà Phụ lục C với giao diện WPF: phát hiện client đã có xuất CSV cho kho sách và báo cáo, nên FR-BOOK-07 và FR-RPT-05 được đưa lại vào phạm vi ở phần xuất CSV (Test Plan 2.3). Chỉ thêm test LogicHarness, mã sản phẩm không đổi.

| Trường | Giá trị |
| --- | --- |
| SHA / branch | `dbf7057` / `fix/def02-srs-sync` (PR #57) |
| Người chạy | Claude Code (agent), theo yêu cầu nhóm |
| Ngày (Asia/Ho_Chi_Minh) | 21/12/2026 |
| Máy | `DESKTOP-93BBH64` / Windows 11 Home 10.0.26200 / .NET SDK 10.0.405 |

| Nhóm | Passed | Failed | Blocked | Not Executed | Bằng chứng |
| --- | ---: | ---: | ---: | ---: | --- |
| LogicHarness | 1.815 | 0 | 0 | 0 | `TestResults/TR-05/logic-harness.log`: `TỔNG: 1815 đạt, 0 lỗi`; thêm 10 kiểm tra `BookExportTests` (FR-BOOK-07) |
| API xUnit | – | – | – | – | Không chạy lại: API không đổi; dùng kết quả TR-20261221-03 (1.734/1.734) |
| Manual | 80 | 0 | 0 | 0 | Như TR-20261221-04 |

Lệnh đã chạy: `dotnet build src/LIBERO -c Release` (0 warning, 0 error); `dotnet run --project tests/LogicHarness -c Release` (mã thoát 0).

Bao phủ theo Test Plan 2.3: 66/66 FR và 44/44 BR trong phạm vi có test case (một phần: FR-LOAN-02, FR-BOOK-07, FR-BOOK-08, FR-RPT-05). Không có defect mở.

---

## Đợt TR-20261221-04 (bổ sung cho TR-20261221-03)

Đợt nhỏ sau khi sửa DEF-02 (ghi nhớ đăng nhập) và đồng bộ SRS, Test Plan 2.3 với repo. Chỉ mã WPF thay đổi, API và schema không đổi nên kết quả API xUnit của TR-20261221-03 vẫn áp dụng.

| Trường | Giá trị |
| --- | --- |
| SHA / branch | `9b35ce3` / `fix/def02-srs-sync` (PR #57) |
| Người chạy | Claude Code (agent), theo yêu cầu nhóm |
| Ngày (Asia/Ho_Chi_Minh) | 21/12/2026 |
| Máy | `DESKTOP-93BBH64` / Windows 11 Home 10.0.26200 / .NET SDK 10.0.405 |

| Nhóm | Passed | Failed | Blocked | Not Executed | Bằng chứng |
| --- | ---: | ---: | ---: | ---: | --- |
| LogicHarness | 1.805 | 0 | 0 | 0 | `TestResults/TR-04/logic-harness.log`: `TỔNG: 1805 đạt, 0 lỗi`; gồm 19 kiểm tra mới `RememberLoginTests` (FR-AUTH-04) |
| API xUnit | – | – | – | – | Không chạy lại: API không đổi; dùng kết quả TR-20261221-03 (1.734/1.734) |
| Manual X-08 (ghi nhớ đăng nhập) | 1 | 0 | 0 | 0 | Nhóm chạy tay trên WPF ngày 21/12/2026: đạt |

Lệnh đã chạy: `dotnet build src/LIBERO -c Release` (0 warning, 0 error); `dotnet run --project tests/LogicHarness -c Release` (mã thoát 0).

Test tái hiện DEF-02 (`RememberLoginTests`) được viết trước, chạy và fail (5 kiểm tra fail: không lưu, không điền sẵn tên đăng nhập) trước khi sửa `LoginFormViewModel`; sau khi sửa thì pass.

| ID | Severity | Mô tả | Trạng thái |
| --- | --- | --- | --- |
| DEF-02 | Low | Ô "Ghi nhớ đăng nhập" không có tác dụng | Closed (đã sửa ở `9b35ce3`, LogicHarness pass, X-08 đạt khi chạy tay, PR #57 đã merge) |

Thay đổi phạm vi theo Test Plan 2.3: FR-AUTH-04 trở lại đủ phạm vi; phần in phiếu/biên nhận của FR-DESK-03, FR-DESK-07 và NFR-07 ra ngoài phạm vi. Bao phủ vẫn 64/64 FR và 44/44 BR có test case. Manual: 80/80 đạt.

---

## Đợt TR-20261221-03

### Thông tin đợt chạy

| Trường | Giá trị |
| --- | --- |
| Mã đợt chạy | `TR-20261221-03` |
| SHA / branch | `87ba77f` / `test/plan-evidence` (commit chứa sửa DEF-01, 21 test mới và CI). Test tự động chạy trên `8240dfd`, trước khi sửa commit message và rebase lên `origin/master` sau khi lịch sử được viết lại; cây mã giống hệt `87ba77f` (cùng tree `2c73e1e`). Không có sửa mã chưa commit. |
| Người chạy | Test tự động: Claude Code (agent), theo yêu cầu nhóm. Test tay WPF: Bùi Hồ Trúc Anh (18/12/2026), nhóm xác nhận lại 21/12/2026 |
| Ngày giờ (Asia/Ho_Chi_Minh) | 21/12/2026, API xUnit 07:13–07:20 |
| Máy / Windows / .NET SDK | `DESKTOP-93BBH64` / Windows 11 Home 10.0.26200 / .NET SDK 10.0.405 |
| Docker / PostgreSQL / Mailpit | Docker Desktop, Engine 29.9.2; `postgres:16-alpine` và `axllent/mailpit:latest` qua Testcontainers |
| Cấu hình WPF | Test tay: WPF với API thật (cờ `Use*` bật) và dev-seed, theo `MANUAL_TEST_M1_M5.md` |

### Kết quả

| Nhóm | Passed | Failed | Blocked | Not Executed | Bằng chứng |
| --- | ---: | ---: | ---: | ---: | --- |
| API xUnit | 1.734 | 0 | 0 | 0 | `TestResults/TR-03/api-tests.trx` |
| LogicHarness | 1.786 | 0 | 0 | 0 | `TestResults/TR-03/logic-harness.log`: `TỔNG: 1786 đạt, 0 lỗi (1786 kiểm tra)` |
| 32 TC bổ sung (§4.3) | 32 | 0 | 0 | 0 | `TEST_CASE_WORKBOOK.md`, mục "Case bổ sung"; phần WPF và chuỗi Mailpit đầu-cuối do nhóm chạy tay |
| 75 case manual M1–M5/E/X-01…03 | 75 | 0 | 0 | 0 | `MANUAL_TEST_M1_M5.md`; người chạy và ngày ở dòng trên. Kịch bản chưa ghi commit và máy chạy tay |
| 4 case manual X-04…X-07 (thêm ở bản 2.2) | 4 | 0 | 0 | 0 | `MANUAL_TEST_M1_M5.md`, mục "X bổ sung"; nhóm chạy tay 21/12/2026; phần logic cũng pass trong LogicHarness |

Build (Release): `src/LIBERO.Contracts` và `src/LIBERO.Api` với `-warnaserror`,
`src/LIBERO` (WPF): đều 0 warning, 0 error.

### Lệnh đã chạy

| Lệnh | Kết quả |
| --- | --- |
| `dotnet build src/LIBERO.Contracts -c Release -warnaserror` | 0 warning, 0 error (chạy lại riêng: lần đầu chạy song song với build WPF nên bị khóa file DLL, không phải lỗi mã) |
| `dotnet build src/LIBERO.Api -c Release -warnaserror` | 0 warning, 0 error |
| `dotnet test tests/LIBERO.Api.Tests -c Release -warnaserror --logger "trx;LogFileName=api-tests.trx" --results-directory TestResults/TR-03 --blame-hang --blame-hang-timeout 5m` | 1.734/1.734 pass, 6 phút 33 giây |
| `dotnet build src/LIBERO -c Release` | 0 warning, 0 error |
| `dotnet run --project tests/LogicHarness -c Release` | `TỔNG: 1786 đạt, 0 lỗi`, mã thoát 0 |

### Bao phủ (theo `REQUIREMENTS_TEST_RTM.md`)

| Nhóm | Trong phạm vi | Có test case | Ghi chú |
| --- | ---: | ---: | --- |
| FR | 64 | 64 | FR-LOAN-02, FR-BOOK-08 Một phần |
| BR | 44 | 44 | BR-23 ngoài phạm vi |
| DR | 11 | 11 | DR-12 ngoài phạm vi |
| AC | 11 | 11 | AC-11 ngoài phạm vi |

Ngoài phạm vi theo Test Plan 2.2 §4.2: FR-AUTH-09, FR-KIO-01…04, FR-BOOK-06,
FR-BOOK-07, FR-RPT-05, BR-23, DR-12, AC-11, NFR-10, phần "Ghi nhớ đăng nhập"
của FR-AUTH-04.

### Defect và ngoại lệ

| ID | Severity | Test case | Mô tả / tái hiện | Trạng thái | Owner |
| --- | --- | --- | --- | --- | --- |
| DEF-01 | Medium (hạ tầng test) | `PostgresFixtureTests.Infra_CreateEmptyDatabase_*` | Xem đợt TR-20261221-02. Bản sửa đã commit ở `87ba77f`; full suite xanh trên commit đó. | Verified, chờ merge PR | Dev |
| DEF-02 | Low | X-04 | Ô "Ghi nhớ đăng nhập" trên màn Đăng nhập không có tác dụng: `LoginFormViewModel.RememberMe` không được đọc ở đâu, đăng xuất thì xóa tên đăng nhập. FR-AUTH-04 yêu cầu ghi nhớ mã người dùng. | Deferred (ngoài phạm vi giai đoạn này) | Dev |
| E-01 | Ngoại lệ tài liệu (Low) | TC-DATA-005 | SRS DR-10 cho `FineRate ≥ 0`; Contracts, API và DB yêu cầu `> 0`. | Closed: nhóm quyết định sửa SRS thành `FineRate > 0` (D-19, mục 4.6, 8.5, 8.6) | Nhóm |
| E-02 | Ngoại lệ tài liệu (Low) | TC-DATA-003/004 | SRS DR-09 mô tả cột `ValueType`; schema không có cột này mà ép kiểu bằng CHECK `jsonb_typeof` theo từng khóa. | Closed: nhóm quyết định sửa SRS theo schema (D-19, mục 8.3.12, 8.5) | Nhóm |

Không có defect Critical hoặc High đang mở.

### Kết luận đợt chạy (đối chiếu Test Plan §11)

| Tiêu chí | Kết quả |
| --- | --- |
| Case trong phạm vi đã chạy | 100%: 79/79 case manual (54 High) và 32/32 TC bổ sung (22 High) |
| Tỷ lệ Passed case High | 100% |
| Lỗi Critical / High còn mở | 0 / 0 |
| Bao phủ FR, BR | 64/64 FR và 44/44 BR có test case |
| Kết quả tự động | TRX và log LogicHarness trong `TestResults/TR-03/`; CI lưu artifact `api-test-results`, `logic-harness-results` |
| Còn lại | Kết quả chạy tay chưa ghi commit và máy chạy; bản `LIBERO_SRS.docx` chưa cập nhật theo D-19 |
| Kết luận | Đạt tiêu chí kết thúc §11 của Test Plan 2.2 |

---

## Đợt TR-20261221-02 (lưu vết, đã được thay bởi TR-20261221-03)

### Thông tin đợt chạy

| Trường | Giá trị |
| --- | --- |
| Mã đợt chạy | `TR-20261221-02` |
| SHA / branch | `e53f519` / `master`, working copy **chưa commit** (sửa `PostgresFixture`, 21 test mới, CI, tài liệu). Phải chạy lại trên SHA của commit/PR trước khi dùng làm bằng chứng nghiệm thu chính thức. |
| Người chạy | Claude Code (agent), theo yêu cầu người dùng |
| Ngày giờ (Asia/Ho_Chi_Minh) | 21/12/2026; TRX cuối kết thúc 01:58 |
| Máy / Windows / .NET SDK | `DESKTOP-93BBH64` / Windows 11 Home 10.0.26200 / .NET SDK 10.0.405 |
| Docker / PostgreSQL / Mailpit | Docker Desktop, Engine 29.9.2, context `desktop-linux`; tài khoản có nhóm `docker-users`; không đặt `DOCKER_HOST`; `docker run --rm hello-world` pass. PostgreSQL `postgres:16-alpine` và `axllent/mailpit:latest` qua Testcontainers. |
| Cấu hình WPF API flags | **Chưa chạy WPF** trong đợt này |

### Kết quả

| Nhóm | Passed | Failed | Blocked | Not Executed | Bằng chứng |
| --- | ---: | ---: | ---: | ---: | --- |
| API xUnit | 1.734 | 0 | 0 | 0 | `TestResults/api-tests.trx` |
| LogicHarness | 1.786 | 0 | 0 | 0 | `TestResults/logic-harness.log`: `TỔNG: 1786 đạt, 0 lỗi (1786 kiểm tra)` |
| 32 TC bổ sung (§4.3) | 32 | 0 | 0 | 0 | `TEST_CASE_WORKBOOK.md`, mục "Case bổ sung": mỗi case gắn test cụ thể trong TRX. Chỉ chứng minh tầng API/Domain/DB. |
| 75 case manual M1–M5/E/X | 0 (đợt này) | 0 | 0 | 75 | Kết quả cũ là `Passed (historical)`, chưa có metadata đợt chạy; đợt này không chạy WPF. |

Build: `src/LIBERO.Contracts`, `src/LIBERO.Api`, `src/LIBERO` (WPF) và
`tests/LIBERO.Api.Tests` đều 0 warning, 0 error.

### Lệnh đã chạy (theo Phase 1–2 của kế hoạch)

| Lệnh | Kết quả |
| --- | --- |
| `docker version`, `docker context ls`, `whoami /groups`, `Get-ChildItem Env:DOCKER*` | Engine 29.9.2; có `docker-users`; không có biến `DOCKER*` |
| `docker run --rm hello-world` | Pass |
| `dotnet build src/LIBERO.Api -c Debug` | 0 warning, 0 error |
| `dotnet test tests/LIBERO.Api.Tests -c Debug --no-build --filter "FullyQualifiedName~JwtAuthTests\|FullyQualifiedName~RateLimitingTests"` | 68/68 pass |
| `dotnet test tests/LIBERO.Api.Tests -c Debug --no-build --filter "FullyQualifiedName~ReservationConcurrencyTests" --blame-hang --blame-hang-timeout 3m` | 10/10 pass (Testcontainers hoạt động) |
| Lần chạy full 1: `dotnet test tests/LIBERO.Api.Tests -c Debug --logger "trx;LogFileName=api-tests.trx" --results-directory TestResults --blame-hang --blame-hang-timeout 5m` | 1.712/1.713 pass; 1 fail hạ tầng (defect DEF-01) |
| Lần chạy full 2 (sau khi sửa DEF-01) | 1.714/1.714 pass |
| Lần chạy full 3 (thêm 20 test cho TC-*) | 1.734/1.734 pass; đây là TRX hiện có |
| `dotnet run --project tests/LogicHarness` | `TỔNG: 1786 đạt, 0 lỗi`, mã thoát 0 |
| `dotnet build src/LIBERO` | 0 warning, 0 error |

Không còn `DockerUnavailableException` hay `Cannot open log for source '.NET Runtime'`
trong cả ba lần chạy full.

### Defect và ngoại lệ

| ID | Severity | Test case | Mô tả / tái hiện | Trạng thái | Owner |
| --- | --- | --- | --- | --- | --- |
| DEF-01 | Medium (hạ tầng test, không phải lỗi sản phẩm) | `CreateLoansEndpointsTests.FR_DESK_02_BR_13_BR_09_Create_FromOwnConfirmedReservation_CompletesIt_AndKeepsStock` (fail ở `InitializeAsync`) | `55006: source database "template1" is being accessed by other users`. `PostgresFixture.CreateEmptyDatabaseAsync` chạy `CREATE DATABASE` sao chép `template1`; khi bộ test tạo DB song song, đôi lúc có phiên khác (autovacuum) đang ở `template1`. Tái hiện tất định bằng `PostgresFixtureTests.Infra_CreateEmptyDatabase_Succeeds_WhileAnotherSessionIsConnectedToTemplate1` (giữ một kết nối vào `template1` rồi tạo DB): fail trước khi sửa. Sửa: `CREATE DATABASE … TEMPLATE template0` (`datallowconn=false`, không ai vào được). Test tái hiện pass sau khi sửa; lớp test gốc 22/22 pass; full suite xanh. | Đã sửa, chờ review/PR | Dev |
| E-01 | Ngoại lệ tài liệu (Low) | TC-DATA-005 | SRS DR-10 ghi `FineRate ≥ 0`; Contracts, API và CHECK của DB yêu cầu `> 0`. Theo thứ tự ưu tiên trong `CLAUDE.md` §2, Contracts thắng; đã ghi ở `SystemConfigService.cs`. Cần chủ dự án xác nhận để sửa SRS hoặc Contracts. | Mở, chờ quyết định | Chủ dự án |
| E-02 | Ngoại lệ tài liệu (Low) | TC-DATA-003/004 | SRS DR-09 mô tả cột `SystemConfigs.ValueType ∈ {int, decimal, bool, string}`; schema chuẩn không có cột này, kiểu được ép bằng `jsonb_typeof` theo từng khóa (`ck_system_configs_*`). Hành vi đã có test; tên trường trong SRS lệch schema. | Mở, chờ quyết định | Chủ dự án |
| E-03 | Ngoại lệ tài liệu (Low) | TC-AUTH-004/005, TC-DATA-003…005 | Workbook 1.0 gán sai mã yêu cầu (BR-27 thay cho BR-41/D-A3; DR-10/DR-11 thay cho DR-09/DR-10). | Đã sửa trong workbook | QA |

Không có defect Critical hoặc High đang mở ở tầng API.

### Kết luận đợt chạy

- Case High: 32 TC bổ sung có 22 case High, đã chạy 22/22 (100%), pass 22/22 (100%).
  75 case manual có 54 case High, đã chạy trong đợt này 0/54; kết quả cũ là
  historical, chưa có metadata.
- Critical/High còn mở: 0 ở tầng API/DB. Tầng WPF chưa chạy nên chưa kết luận được.
- Coverage: xem `REQUIREMENTS_TEST_RTM.md`, mục RTM dòng-một. Còn `Missing`:
  FR-AUTH-04, FR-CAT-06, FR-BOOK-05, FR-BOOK-06/BR-23, FR-BOOK-07, FR-RPT-05,
  FR-UI-02, FR-UI-04. Còn `Một phần`: FR-LOAN-02, FR-BOOK-08, DR-02, DR-11.
- **Chưa đạt điều kiện "hoàn thành Test Plan"**: chưa chạy WPF manual (75 case +
  phần UI của TC-LOAN-001, TC-DESK-007); chưa chạy chuỗi Mailpit đầu-cuối bằng
  `docker compose`; còn yêu cầu Missing ở trên; E-01, E-02 chờ chủ dự án; kết quả
  đang trên working copy chưa commit.

---

## Đợt TR-20261221-01 (lưu vết, đã được thay bởi TR-20261221-02)

### Thông tin đợt chạy

| Trường | Giá trị |
| --- | --- |
| Mã đợt chạy | `TR-20261221-01` |
| SHA / branch | `e53f5195f069ec4702d848b3079cc40ebaab6277` / `master` (working copy) |
| Người chạy | Codex, theo yêu cầu người dùng |
| Ngày giờ (Asia/Ho_Chi_Minh) | 21/12/2026 |
| Máy / Windows / .NET SDK | Windows; .NET SDK 10.0.405 |
| Docker / PostgreSQL / Mailpit | Docker Engine 29.9.2 phản hồi với CLI; Testcontainers bị từ chối truy cập Docker trong đợt chạy đầu |
| Cấu hình WPF API flags | Chưa chạy WPF trong đợt này |

### Kết quả

| Nhóm | Passed | Failed | Blocked | Not Executed | Bằng chứng |
| --- | ---: | ---: | ---: | ---: | --- |
| M1–M5 | 58 | 0 | 0 | 0 | `MANUAL_TEST_M1_M5.md` (cần bổ sung SHA/máy) |
| Mở rộng | 14 | 0 | 0 | 0 | `MANUAL_TEST_M1_M5.md` (cần bổ sung SHA/máy) |
| X | 3 | 0 | 0 | 0 | `MANUAL_TEST_M1_M5.md` (cần bổ sung SHA/máy) |
| 32 TC bổ sung | 0 | 0 | 0 | 32 | `TEST_CASE_WORKBOOK.md` |
| API xUnit | 897 | 0 | 816 | 0 | `TestResults/api-tests-local.trx`; 816 ca là lỗi môi trường, xem bên dưới |
| LogicHarness | Chưa tổng hợp | 0 | 0 | Chưa tổng hợp | Đã khởi chạy sau khi đóng WPF/API; cần lưu log/tổng kết của lần chạy tiếp theo |

### Lệnh và bằng chứng tự động

| Lệnh | Kết quả | Link/tệp bằng chứng | Ghi chú |
| --- | --- | --- | --- |
| `dotnet test tests/LIBERO.Api.Tests --no-restore -c Debug --logger trx` | 1.713 executed: 897 passed, 816 failed | `TestResults/api-tests-local.trx` | 804/816 thất bại do Testcontainers không kết nối được Docker Engine; 9 do quyền Windows Event Log; 3 assertion nhận thông báo Event Log thay vì lỗi cấu hình cần kiểm. Không phân loại là defect nghiệp vụ cho tới khi chạy được trong môi trường chuẩn. |
| `dotnet run --project tests/LogicHarness --no-restore -c Debug` | Đã khởi chạy; chưa lưu được dòng tổng kết | Console của đợt chạy local | Không chứng minh XAML/UI; chạy lại và lưu tổng kết trước nghiệm thu. |
| `dotnet build src/LIBERO -c Release` | Chưa chạy trong đợt báo cáo |  | Chạy trên Windows |

### Defect và ngoại lệ

| ID | Severity | Test case | Mô tả / tái hiện | Trạng thái | Owner |
| --- | --- | --- | --- | --- | --- |
|  |  |  |  |  |  |

### Bổ sung evidence (đợt 01)

| Lệnh | Kết quả thực tế | Artifact |
| --- | --- | --- |
| `docker version` / `docker run --rm hello-world` | Blocked: Docker client không truy cập được `npipe:////./pipe/docker_engine`; `UnauthorizedAccessException`. Đọc `C:\Users\admin\.docker` cũng bị Access denied. | Console 21/12/2026; lỗi lặp lại ở TRX concurrency |
| `dotnet build src/LIBERO.Api -c Debug --no-restore` | Passed: 0 warnings, 0 errors. | Console 21/12/2026 |
| `dotnet test tests/LIBERO.Api.Tests -c Debug --no-build --filter "FullyQualifiedName~JwtAuthTests\|FullyQualifiedName~RateLimitingTests" --logger trx` | Passed: 68 / 68. | `TestResults/api-auth-rate.trx` |
| `dotnet test tests/LIBERO.Api.Tests -c Debug --no-build --filter "FullyQualifiedName~ReservationConcurrencyTests" --logger trx` | Blocked: 0 passed, 10 không khởi tạo Testcontainers; nguyên nhân Docker named pipe bị từ chối. Không có assertion nghiệp vụ được thực thi. | `TestResults/api-reservation-concurrency.trx` |

Phân loại: 10 test concurrency là **Blocked (môi trường Docker)**, không phải 10
defect nghiệp vụ. Các TC phụ thuộc PostgreSQL/Testcontainers, gồm các case
concurrency/AC-05, vẫn chưa thể nghiệm thu trong phiên này.

### Kết luận đợt chạy

- High-priority executed: Chưa tổng hợp độc lập theo priority.
- Tỷ lệ Passed High-priority: Chưa tổng hợp.
- Critical/High còn mở: Chưa thể kết luận vì API suite bị chặn bởi môi trường.
- Coverage FR/BR/AC: xem `REQUIREMENTS_TEST_RTM.md`; chưa đủ bằng chứng để xác
  nhận 100%.
