# LIBERO – Test Plan

Hệ thống quản lý thư viện trực tuyến **LIBERO** – môn Kiểm chứng phần mềm, UIT.
GVHD: Nguyễn Thị Thanh Trúc. Nhóm: 24520085 Bùi Hồ Trúc Anh · 24520638 Bùi Thị Thu Hương · 24520812 Đỗ Đăng Khoa · 24520675 Nguyễn Gia Huy.

> Phiên bản 2.4 · 30/12/2026 · Đồng bộ với SRS v1.0 (đã hiệu chỉnh đến D-22) và repo (nhánh `fix/high-low-open-defects`, sau PR #59). Quy ước mã định danh (FR, BR, UC, DR, NFR, AC, SCR) theo SRS.

---
## 1. Giới thiệu

### 1.1. Mục đích

Kế hoạch này xác định mục tiêu, phạm vi, chiến lược, môi trường, công cụ, dữ liệu, tiêu chí vào/ra, quản lý lỗi, vai trò, lịch và rủi ro của hoạt động kiểm thử hệ thống LIBERO trong khuôn khổ môn Kiểm chứng phần mềm. Tài liệu là kế hoạch, không phải báo cáo: trạng thái chạy từng test case (Passed, Failed, Blocked, Not Executed) được ghi trong Test Report và workbook test case, không ghi ở đây.

### 1.2. Tài liệu tham chiếu

| Tài liệu | Phiên bản | Nội dung dùng |
| --- | --- | --- |
| SRS tổng hợp (LIBERO_SRS) | 1.0 (12/2026) | 72 FR, 45 BR, 20 UC, 12 DR, 14 NFR, 12 AC, 23 màn hình, ma trận truy vết (chương 12) |
| Phụ lục B của SRS | 1.0 | Nhật ký quyết định D-01…D-22: các điểm đã được làm rõ hoặc hiệu chỉnh |
| Phụ lục D của SRS | 1.0 | Câu hỏi mở còn chờ nhóm xác nhận (ảnh hưởng tới kỳ vọng của một số test case) |
| MANUAL_TEST_M1_M5.md (repo) | Hiện hành | 75 ca kiểm thử thủ công trên WPF với API thật, 4 ca X-04…X-07 cho các FR chỉ có trên WPF và ca X-08 cho ghi nhớ đăng nhập |
| Workbook test case và RTM | `TEST_CASE_WORKBOOK.md`, `REQUIREMENTS_TEST_RTM.md` | Danh mục 80 case manual và 32 case bổ sung; RTM dòng-một cho FR, BR, DR, AC, UC, NFR. Số liệu 261 case / 103 UTCID của bản 1.0 không có trong repo và không dùng làm căn cứ |
| Mã nguồn và schema (repo, sau PR #59) | Hiện hành | Nguồn thực tế về công nghệ, schema, cấu hình xác thực, job nền, môi trường (Mailpit), endpoint quản lý bản sao (`#56`, `#57`) |

### 1.3. Kiểm soát tài liệu

| Mục | Nội dung |
| --- | --- |
| Phiên bản | 2.4 (thay thế bản 2.3, 2.2, 2.1, 2.0 và bản tháng 11/2026) |
| Ngày | 30/12/2026 |
| Người soạn | Nhóm LIBERO |
| Trạng thái | Chờ GVHD xem xét |
| Thay đổi so với bản 1.0 | Đồng bộ với SRS v1.0 và với hiện thực trong repo (tới sau PR #59); tách trạng thái thực thi khỏi kế hoạch; thêm quản lý lỗi, vai trò, lịch, rủi ro, sản phẩm bàn giao, kỹ thuật thiết kế test theo BR, ngưỡng tiêu chí kết thúc; danh sách test case cần bổ sung; Phụ lục A về sai lệch giữa SRS v1.0 và repo |
| Thay đổi ở bản 2.4 | Đồng bộ DOC-04: ghi nhận `Coverlet` (`coverlet.collector` + `tools/coverage/run-coverage.sh`) và công cụ đo tải `k6` (`tools/loadtest/`); bỏ máy in và TLS khỏi ENV-5 (đã thuộc ngoài phạm vi §4.2); cập nhật tham chiếu tới D-22, `LIBERO.Contracts v2.3.0` và các bản sửa sau PR #59 (đóng `SYS-DF02`, `SYS-DF05`, `SYS-DF06`, `CR-36`, `CR-39`, `CR-40`, `ST-06`, `ST-08`); bổ sung bảng UC và NFR trong RTM |
| Thay đổi ở bản 2.3 | FR-BOOK-07, FR-RPT-05 trở lại phạm vi ở phần xuất CSV ở client (66 FR); FR-AUTH-04 trở lại đủ phạm vi vì đã sửa "Ghi nhớ đăng nhập" (DEF-02), thêm ca X-08; phần in phiếu/biên nhận của FR-DESK-03, FR-DESK-07 và NFR-07 (HTTPS) ra ngoài phạm vi; NFR-12 theo cửa sổ tối thiểu 1100 px; ENV-1 cần cả .NET 8 và .NET 10 SDK; Phụ lục A cập nhật sau khi SRS sửa theo D-19…D-21 |
| Thay đổi ở bản 2.2 | Sửa lịch tác vụ nền theo mã thực tế (khớp SRS mục 9.6); ghi nhận đồng hồ giả lập (`TimeProvider`) trong test tự động; thay số liệu 103 UTCID bằng bộ test thực có (xUnit, LogicHarness); ENV-2 cần Docker; bỏ Coverlet và Excel; đưa FR-BOOK-06, FR-BOOK-07, FR-RPT-05, BR-23, NFR-10 và phần "Ghi nhớ đăng nhập" của FR-AUTH-04 ra ngoài phạm vi vì chưa hiện thực |

## 2. Tổng quan dự án

LIBERO là hệ thống quản lý thư viện kiến trúc 3 tầng Client–Server: ứng dụng Desktop WPF cho Độc giả, Thủ thư và Admin; Web API chạy trên .NET 10 (ASP.NET Core) với xác thực JWT và phân quyền RBAC ba vai trò; PostgreSQL truy cập qua EF Core 10 và Npgsql 10; email gửi qua SMTP và ghi vào bảng email_outbox; các tác vụ nền chạy trong Hosted Service theo lịch của SRS mục 9.6 (chi tiết ở mục 9).

Quy mô yêu cầu theo SRS v1.0 (đây là căn cứ của kế hoạch này):

| Loại | Số lượng | Ghi chú |
| --- | --- | --- |
| Use case | 20 | UC-01 … UC-20 |
| Yêu cầu chức năng (FR) | 72 (66 trong phạm vi kiểm thử) | 66 FR gốc + 6 FR bổ sung. 6 FR chưa được hiện thực trong repo nên ngoài phạm vi: FR-AUTH-09 (refresh token), FR-KIO-01…04 (Kiosk), FR-BOOK-06 (import Excel/CSV). Một phần: FR-BOOK-07 và FR-RPT-05 chỉ kiểm phần xuất CSV ở client (chưa có Excel/PDF, chọn cột/nội dung, endpoint API); FR-DESK-03 và FR-DESK-07 không kiểm phần in phiếu, in biên nhận (chưa hiện thực); xem Phụ lục A |
| Business Rule (BR) | 45 (44 trong phạm vi) | BR-17 đã có định nghĩa (D-04); BR-15, BR-31 được bổ sung điều kiện (D-06, D-09). BR-23 (import Excel) ngoài phạm vi cùng FR-BOOK-06 |
| Yêu cầu dữ liệu (DR) | 12 (11 trong phạm vi) | DR-12 gắn với refresh_tokens, chưa hiện thực |
| Yêu cầu phi chức năng (NFR) | 14 (11 trong phạm vi) | NFR-12 nay là WPF desktop (D-01, D-21). Ngoài phạm vi: NFR-07 (HTTPS, chỉ có khi triển khai), NFR-09 (độ sẵn sàng), NFR-10 (BackupJob chưa hiện thực) |
| Tiêu chí nghiệm thu (AC) | 12 (11 trong phạm vi) | AC-11 (Kiosk) chưa hiện thực |
| Màn hình (SCR) | 23 |  |
| Bảng CSDL (schema thực tế) | 16 | Có email_outbox và password_reset_otps; không có refresh_tokens (SRS v1.0 giả định có) |

Thông số hiện thực quan trọng cho kiểm thử: JWT có hiệu lực 480 phút và không dùng refresh token; tác vụ nền theo lịch SRS mục 9.6, riêng BackupJob chưa có. Trạng thái triển khai: WPF Client đã nối API thật theo từng nhóm chức năng qua cờ cấu hình (`Use*` trong `libero.settings.json`), tắt cờ thì quay về mock service; Backend đã có API, bộ kiểm thử tự động xUnit và bộ LogicHarness cho logic phía client. Mức hoàn thiện từng chức năng được xác định theo Test Report, không suy ra từ kế hoạch.

## 3. Mục tiêu kiểm thử

1. Xác nhận mỗi yêu cầu trong phạm vi (FR, BR, UC, DR, NFR, AC) hoạt động đúng theo SRS v1.0.
2. Kiểm tra luật nghiệp vụ bằng phân vùng tương đương, giá trị biên, bảng quyết định và chuyển trạng thái (mục 5.3).
3. Kiểm tra phân quyền phía server (AC-02) và phân biệt đúng mã 401 và 403; kiểm tra toàn vẹn dữ liệu và giao dịch, gồm tranh chấp bản sao cuối (AC-04, AC-05).
4. Chạy và duy trì bộ kiểm thử tự động mức Unit và API, bổ sung case cho các yêu cầu mới (mục 4.3).
5. Đạt độ bao phủ yêu cầu 100% trong RTM cho 66 FR trong phạm vi: mỗi FR có ít nhất một test case, và mỗi test case truy được về FR, BR hoặc UC.
6. Báo cáo trung thực theo bốn trạng thái: đã thiết kế, đã cài đặt, đã chạy, bị chặn; nêu rõ nguồn bằng chứng của từng kết quả.

## 4. Phạm vi kiểm thử

### 4.1. Trong phạm vi

19 module. Số case theo Test Plan 1.0 (261 case) chỉ để lưu vết: workbook lịch sử không có trong repo nên không dùng làm căn cứ. Danh mục case hiện hành là `TEST_CASE_WORKBOOK.md` (80 case thủ công và 32 case bổ sung ở mục 4.3), cộng với các test tự động được RTM truy vết theo tên. Cột "Cần cập nhật" cho biết nội dung mà các case hiện có phải được rà soát lại.

| Module | Tên | Use case | FR liên quan | Số case (Plan 1.0, chưa đối chiếu) | Cần cập nhật |
| --- | --- | --- | --- | --- | --- |
| AUTH | Xác thực và đăng ký | UC-01, 02, 03 | FR-AUTH-01…08 | 40 | BR-31 (OTP sai ≥ 5 lần), 401/403 (D-14); JWT 480 phút, không refresh token |
| ACC | Hồ sơ và mật khẩu cá nhân | UC-18 | FR-ACC-01, 02 | 7 | – |
| USER | Quản lý người dùng | UC-04 | FR-USER-01…04 | 14 | – |
| CAT | Danh mục và chi tiết sách | UC-05, 06 | FR-CAT-01…06 | 17 | – |
| RES | Đặt giữ sách | UC-06, 07, 16 | FR-RES-01…06 | 23 | BR-15 đặt giữ trùng (D-06) |
| WISH | Yêu thích | UC-08 | FR-WISH-01, 02 | 4 | Endpoint mới /wishlist (D-11) |
| REV | Đánh giá sách | UC-09 | FR-REV-01, 02 | 8 | Endpoint mới /reviews (D-11) |
| LOAN | Theo dõi mượn của Độc giả | UC-19 | FR-LOAN-01…05 | 6 | FR-LOAN-05 phạt tạm tính (D-04) |
| REN | Gia hạn | UC-12 | FR-REN-01 | 8 | – |
| DESK | Mượn và trả tại quầy | UC-10, 11 | FR-DESK-01…07 | 37 | OverdueDays theo ngày lịch (D-05), BR-07 và BR-17 |
| BOOK | Quản lý sách và kho | UC-13 | FR-BOOK-01…05, 07, 08 | 23 | FR-BOOK-07 chỉ phần xuất CSV; FR-BOOK-06 và BR-23 ngoài phạm vi (mục 4.2) |
| RPT | Báo cáo và Dashboard | UC-14 | FR-RPT-01…05 | 8 | FR-RPT-05 chỉ phần xuất CSV (mục 4.2) |
| CFG | Cấu hình hệ thống và Audit Log | UC-15 | FR-CFG-01…03 | 11 | – |
| NTF | Thông báo | UC-17 | FR-NTF-01…03 | 7 | email_outbox; kiểm email qua Mailpit |
| JOB | Tác vụ nền | UC-20 | FR-JOB-01 | 11 | Lịch theo SRS mục 9.6; kích hoạt khi chạy tay theo mục 9 |
| SEC | Bảo mật và phân quyền | xuyên suốt | NFR-05, NFR-06, BR-32 | 14 | 401 và 403 tách rõ (D-14) |
| DATA | Toàn vẹn dữ liệu và giao dịch | xuyên suốt | DR-01…11, BR-38…40 | 8 | DR-09…DR-11; schema 16 bảng |
| UI | Giao diện chung | UC-01, xuyên suốt | FR-UI-01…04 | 8 | – |
| NFR | Phi chức năng | xuyên suốt | NFR-01…06, 08, 11…14 | 7 | NFR-11, 12, 13 viết lại theo WPF (D-01, D-16, D-21); NFR-07, 09, 10 ngoài phạm vi |
| Tổng (Plan 1.0) |  |  |  | 261 |  |

### 4.2. Ngoài phạm vi (ở giai đoạn này)

| Hạng mục | Lý do |
| --- | --- |
| Thanh toán trực tuyến | Nghiệp vụ chỉ có thu tiền mặt (BR-16). |
| Chế độ Kiosk (FR-KIO-01…04, AC-11, KioskIdleMinutes) | Repo ghi Kiosk ngoài phạm vi và chưa có endpoint tương ứng; case Kiosk không thiết kế ở giai đoạn này. |
| Refresh token (FR-AUTH-09, DR-12) | Repo không dùng refresh token; chỉ kiểm hành vi JWT 480 phút. |
| Import danh mục sách từ Excel/CSV (FR-BOOK-06, BR-23); export kho dạng Excel và chọn cột (phần còn lại của FR-BOOK-07); xuất báo cáo PDF/Excel và chọn nội dung (phần còn lại của FR-RPT-05) | Client chỉ có xuất CSV cố định cột cho kho sách (theo bộ lọc) và báo cáo (theo kỳ). API chưa có endpoint `/api/books/import`, `/api/books/export`, `/api/books/import/template`, `/api/reports/export` ("Chưa triển khai" trong `CONTRACT_MAPPING.md`). |
| In phiếu mượn (FR-DESK-03) và in biên nhận (FR-DESK-07) | Client WPF chưa có chức năng in và chưa có máy in trong môi trường kiểm thử. Phần còn lại của hai FR vẫn trong phạm vi. |
| HTTPS và chuyển hướng 308 (NFR-07) | Chỉ có khi triển khai sau reverse proxy TLS; API dev chạy `http://localhost:5080` (SRS D-21). |
| Sao lưu tự động hằng ngày (NFR-10, BackupJob) | Repo chưa có BackupJob. |
| Đồng hồ điều khiển được khi chạy tay | Ứng dụng đang chạy dùng giờ hệ thống; khi chạy tay dùng SQL hỗ trợ để đặt dữ liệu thời gian (mục 9). Test tự động thì có đồng hồ giả lập (`TimeProvider`). |
| Chạy trên trình duyệt, responsive web | Không còn áp dụng: client duy nhất là WPF (D-01). NFR-12 được kiểm theo thu phóng cửa sổ (chiều rộng tối thiểu 1100 px) và nút thu gọn sidebar (SRS D-21). |
| Hành vi nội bộ của SMTP, hệ điều hành, driver máy quét | Bên thứ ba; chỉ kiểm điểm tích hợp. |
| Độ sẵn sàng ≥ 99% (NFR-09) | Chỉ đo được sau triển khai; ghi nhận là không thực hiện được trong môn học. |
| Tự động hóa kiểm thử giao diện (FlaUI, Appium) | Không đủ môi trường và thời gian; kiểm thử UI thực hiện thủ công theo test case. |
| Chế độ offline, nhiều chi nhánh, ứng dụng di động, sách điện tử | Ngoài phạm vi sản phẩm (SRS mục 2.6.2 và 2.6.3). |

### 4.3. Test case cần bổ sung cho yêu cầu mới

Các yêu cầu bổ sung hoặc hiệu chỉnh ở SRS v1.0 và hành vi thực tế của repo chưa có test case tương ứng. Số lượng là ước tính khi thiết kế.

| Nhóm case (mã đề xuất) | Yêu cầu | Nội dung kiểm | Kỹ thuật | Ước tính |
| --- | --- | --- | --- | --- |
| TC-DESK-0xx | AC-08, BR-05, D-05 | Trả sách đúng ngày DueDate không phạt; trả sau 1 ngày lịch phạt 1 × FineRate mỗi cuốn; trả lúc 23:59 và 00:01 quanh nửa đêm Asia/Ho_Chi_Minh | BVA | 4 |
| TC-AUTH-0xx | AC-09, BR-31 | OTP nhập sai lần 4 vẫn hợp lệ; lần 5 vô hiệu; yêu cầu OTP mới được chấp nhận | BVA, chuyển trạng thái | 3 |
| TC-AUTH-0xx | BR-41, D-A3, D-14 | JWT hết hạn sau 480 phút: 479 phút còn hợp lệ, 481 phút bị từ chối 401; không có endpoint refresh | BVA | 3 |
| TC-RES-0xx | AC-10, BR-15 | Đơn Pending hoặc Confirmed cùng đầu sách trả 409 ERR_DUP_RESERVATION; đơn Expired, Cancelled, Rejected thì cho đặt lại (chờ xác nhận D-06) | Bảng quyết định | 4 |
| TC-LOAN-0xx | FR-LOAN-05, AC-12, BR-17 | Phiếu Overdue hiển thị phạt tạm tính = OverdueDays × FineRate; chưa có bản ghi Fine cho tới khi trả sách | EP | 3 |
| TC-DESK-0xx | BR-07, BR-17 | Độc giả có phiếu Overdue không mượn được; job MarkOverdue chuyển Borrowed sang Overdue | Bảng quyết định | 3 |
| TC-SEC-0xx | D-14, AC-02 | Không token hoặc token hết hạn: 401; token hợp lệ ngoài quyền: 403; tài khoản Locked: 403 ERR_ACCOUNT_LOCKED | Bảng quyết định | 4 |
| TC-DATA-0xx | DR-09, DR-10 | Level thông báo, kiểu giá trị cấu hình, khoảng hợp lệ của tham số | EP, BVA | 5 |
| TC-NTF-0xx | FR-NTF-01…03, FR-AUTH-07 | Gửi OTP và thông báo tạo bản ghi email_outbox; Mailpit nhận đúng nội dung; lỗi gửi được ghi nhận mà không hỏng giao dịch | EP | 3 |
| Tổng ước tính |  |  |  | 32 |

## 5. Chiến lược kiểm thử

### 5.1. Cách tiếp cận

- **Theo rủi ro:** module có rủi ro cao được thiết kế case kỹ hơn và chạy trước (mục 6).
- **Theo yêu cầu:** mọi case gắn với FR, BR hoặc UC; RTM là nguồn đối chiếu duy nhất (mục 18).
- **Tự động hóa ở mức rẻ nhất có thể:** logic nghiệp vụ ở Unit, hành vi endpoint ở API; chỉ kiểm thủ công những gì cần giao diện hoặc môi trường chưa tự động hóa được.
- **Bằng chứng có phân loại:** mỗi kết quả ghi loại kiểm thử, môi trường và nguồn bằng chứng (log, ảnh, báo cáo xUnit).

### 5.2. Các mức kiểm thử

| Mức | Phạm vi | Cách thực hiện | Môi trường |
| --- | --- | --- | --- |
| Unit | Logic nghiệp vụ không cần DB: công thức phạt, gia hạn, lịch Việt Nam, máy trạng thái, quy tắc mượn (`tests/LIBERO.Api.Tests/Domain`, `Persistence`) | xUnit, chạy bằng `dotnet test`; thời gian giả lập bằng `TimeProvider` | ENV-1 |
| API | Các endpoint REST: đầu vào/đầu ra, xác thực, phân quyền, mã lỗi, ràng buộc DB, đồng thời | xUnit trên `WebApplicationFactory` với PostgreSQL thật qua Testcontainers; bổ sung kiểm tay qua Swagger | ENV-2, ENV-3 |
| Logic client | ViewModel và adapter `ApiXxxService` của WPF: ánh xạ DTO, id `int` ↔ `string`, xử lý 401/403/400/409/500/mất mạng, lọc, trạng thái rỗng | `dotnet run --project tests/LogicHarness`, thoát mã 1 nếu có kiểm tra lỗi; không kiểm XAML, bố cục, màu sắc | ENV-1 |
| Thành phần/UI | Màn hình và thành phần WPF: validation, điều hướng, tương tác, hiển thị | Thủ công theo test case; kết quả từ mock chỉ xác nhận giao diện | ENV-4 |
| Tích hợp | Client ↔ API ↔ CSDL, SMTP (Mailpit), job nền | Thủ công và tự động từng phần trên môi trường tích hợp; dùng SQL hỗ trợ cho dữ liệu thời gian | ENV-3, ENV-3M, ENV-5 |
| Hệ thống/Nghiệm thu | AC-01 … AC-12 | Kịch bản đầu-cuối theo từng AC | ENV-5 |

Nguyên tắc: kết quả từ mock service không được coi là bằng chứng cho backend thật; kết quả API Test không chứng minh luồng đầu-cuối trên WPF.

### 5.3. Kỹ thuật thiết kế test gắn với Business Rule

| Business Rule | Nội dung | Kỹ thuật | Giá trị kiểm tiêu biểu |
| --- | --- | --- | --- |
| BR-01, BR-12 | Hạn mức mượn (MaxBooks = 5) | BVA | 4, 5, 6 cuốn (kể cả phiếu tạm) |
| BR-03 | Gia hạn: 4 điều kiện, tối đa 1 lần, +7 ngày | Bảng quyết định | Đủ và thiếu từng điều kiện; RenewCount 0 và 1 |
| BR-05 | Phạt quá hạn theo ngày lịch | BVA | OverdueDays = 0, 1, nhiều ngày; quanh nửa đêm |
| BR-06 | Đền bù hỏng/mất = 100% giá + 20.000 ₫ | EP | Tốt, Hỏng, Mất; kết hợp với phạt trễ |
| BR-08 | Nhãn tồn kho | BVA | N = 0, 1, 3, 4 |
| BR-04, BR-14 | Vòng đời đặt giữ, hạn giữ 72 giờ | Chuyển trạng thái, BVA | Pending → Confirmed → Completed; Expired ở 72h |
| BR-28, BR-29 | Khóa tài khoản sau 5 lần sai | BVA | Lần sai thứ 4 và 5 |
| BR-31 | OTP 6 chữ số, 5 phút, dùng một lần, sai tối đa 4 lần | BVA, chuyển trạng thái | 4:59 và 5:01 phút; lần sai thứ 4 và 5 |
| BR-32 | Phân quyền 3 vai trò | Bảng quyết định | Vai trò × chức năng theo ma trận SRS mục 4.8 |
| BR-38, 39, 40 | Transaction, khóa bi quan, ràng buộc CHECK | Kiểm thử đồng thời, EP | Hai request cùng đặt bản cuối; available_copies không âm |

### 5.4. Các loại kiểm thử

| Loại | Áp dụng cho | Khả thi khi |
| --- | --- | --- |
| Chức năng | Mọi module | ENV-2 trở lên |
| Biên (BVA) và phân hoạch tương đương (EP) | BR-01, 05, 06, 08, 28, 31 và các trường nhập | ENV-1, ENV-2 |
| Tiêu cực | Dữ liệu sai, thiếu, vượt biên, thao tác ngoài quyền | ENV-2 |
| Bảo mật và phân quyền | SEC, NFR-05, NFR-06 | ENV-2 |
| Chuyển trạng thái | Reservation, Loan, BookCopy, OTP, trạng thái job nền | ENV-1, ENV-3 |
| Toàn vẹn dữ liệu | DATA, DR-01…12 | ENV-3 |
| Đồng thời | Tranh chấp bản sao cuối (AC-05) | ENV-3, cần công cụ chạy song song |
| Giao diện | UI, SCR-01…23 | ENV-4 |
| Tích hợp | Client–API–CSDL, SMTP, job nền | ENV-3M, ENV-5 |
| Hiệu năng | NFR-01…04 | ENV-5 (công cụ tải) |

## 6. Ưu tiên theo rủi ro

| Mức | Nhóm chức năng | Lý do | Hệ quả khi chạy |
| --- | --- | --- | --- |
| Cao | DESK (mượn/trả/thu phạt), RES (tranh chấp bản cuối), SEC, DATA | Sai tiền phạt, sai tồn kho hoặc lộ quyền gây hậu quả trực tiếp; đồng thời khó tái hiện | Chạy trước; case ưu tiên Cao phải chạy đủ |
| Trung bình | AUTH, REN, BOOK, JOB, CFG, LOAN | Ảnh hưởng luồng chính nhưng có thể phát hiện và sửa sớm | Chạy sau nhóm Cao |
| Thấp | CAT, WISH, REV, RPT, NTF, UI, ACC, USER | Ít ảnh hưởng nghiệp vụ cốt lõi | Chạy khi còn thời gian; có thể rút gọn |

## 7. Môi trường kiểm thử

| Mã | Cấu hình | Dùng cho | Yêu cầu chuẩn bị |
| --- | --- | --- | --- |
| ENV-1 | Windows, .NET 8 SDK (WPF, LogicHarness) và .NET 10 SDK (API, test API) | Unit Test, Logic client | Build thành công |
| ENV-2 | ENV-1 + API test host (môi trường `Testing`) + Docker Desktop cho Testcontainers | API Test | Docker đang chạy; mỗi test tạo DB PostgreSQL riêng, tách khỏi dữ liệu thật |
| ENV-3 | ENV-2 + PostgreSQL + dữ liệu seed (schema 16 bảng) | API với CSDL thật, toàn vẹn dữ liệu, đồng thời | Script seed và reset (mục 9) |
| ENV-3M | ENV-3 + Mailpit, bật bằng docker compose --profile mail up -d | Kiểm email OTP, thông báo, email_outbox | Docker chạy được; cấu hình SMTP trỏ tới Mailpit |
| ENV-4 | WPF Client, có mock service khi backend chưa sẵn sàng | UI Test | Ghi rõ mỗi lần chạy dùng mock hay API thật |
| ENV-5 | ENV-3M + SQL hỗ trợ dữ liệu thời gian (job nền theo lịch mục 9) + công cụ đo tải k6 (`tools/loadtest/`) | Tích hợp, tác vụ nền, hiệu năng, nghiệm thu | Cần Docker và `k6` trong PATH; máy in và TLS nằm ngoài phạm vi (§4.2) |

## 8. Công cụ

Các quyết định dưới đây là đề xuất của kế hoạch, nhóm xác nhận khi duyệt.

| Công cụ | Mục đích | Quyết định | Phương án thay thế |
| --- | --- | --- | --- |
| .NET 10 SDK, dotnet test, VSTest Adapter | Build và chạy test | Dùng | – |
| xUnit | Unit Test và API Test | Dùng | – |
| Testcontainers (PostgreSQL 16, Mailpit) | DB thật cho API Test, kiểm thử đồng thời, gửi email thật | Dùng; cần Docker Desktop | Ghi Blocked cho test cần DB nếu Docker không chạy |
| LogicHarness | Test logic ViewModel và adapter WPF | Dùng | – |
| Swagger | Kiểm tay API | Dùng | – |
| Markdown trong repo | Test case, RTM, kết quả (`TEST_CASE_WORKBOOK.md`, `REQUIREMENTS_TEST_RTM.md`, `TEST_REPORT.md`) | Dùng | Xuất ra Excel khi cần nộp |
| GitHub Actions | Chạy build và test mỗi PR; lưu `api-tests.trx` và log LogicHarness làm artifact | Dùng | Chạy tay và lưu file trong `TestResults/` |
| Git và GitHub | Quản lý mã nguồn, tài liệu và log PR | Dùng | – |
| Coverlet (đo coverage) | Đo độ bao phủ mã | Dùng (`coverlet.collector` + `tools/coverage/run-coverage.sh` + ReportGenerator trên CI) | – |
| Mailpit | Bắt email SMTP (môi trường chuẩn hóa của repo) | Dùng, bật bằng docker compose --profile mail up -d | Ghi nhận Blocked cho case email nếu Docker không chạy |
| Script SQL hỗ trợ | Tạo dữ liệu thời gian (lùi DueDate, ExpirationDate) để kích hoạt job nền | Dùng | – |
| k6 | Đo tải 50–100 client (NFR-02, NFR-03, NFR-04) qua `tools/loadtest/` | Dùng trên ENV-5 | Chạy mức tải nhỏ bằng script và ghi giới hạn |
| FlaUI, Appium | Tự động hóa UI | Không dùng giai đoạn này | Kiểm thử UI thủ công |

Cấu hình chi tiết và cách dùng từng công cụ nằm trong tài liệu Kiểm thử tự động.

## 9. Chiến lược dữ liệu test

- **Loại dữ liệu:** hợp lệ, không hợp lệ, biên, và dữ liệu phục vụ kiểm tra phân quyền. Chỉ dùng dữ liệu giả lập hoặc đã ẩn danh.
- **Bộ seed tối thiểu cho ENV-3:** Reader hoạt động; Reader bị Locked; Reader còn Fine Unpaid; Reader có phiếu Overdue; Reader đang mượn 4 và 5 cuốn; Librarian; Admin.
- **Sách và bản sao:** đầu sách có số bản khả dụng N = 0, 1, 3, 4; đầu sách chỉ còn 1 bản (cho kiểm thử tranh chấp); đầu sách đã có phiếu mượn (cho kiểm tra vô hiệu hóa thay vì xóa).
- **Đặt giữ:** đơn ở từng trạng thái Pending, Confirmed, Expired, Cancelled, Rejected, Completed.
- **Thời gian (test tự động):** mã dùng `TimeProvider`, test thay bằng đồng hồ giả lập để kiểm biên ngày lịch, hạn giữ 72 giờ, OTP 5 phút và lịch job mà không phải chờ.
- **Thời gian (chạy tay):** ứng dụng dùng giờ hệ thống. Dùng script SQL lùi mốc thời gian của dữ liệu (ví dụ SQL A, SQL B trong `MANUAL_TEST_M1_M5.md`), rồi kích hoạt job. Lịch job trong `CirculationJobsHostedService` (khớp SRS mục 9.6), kiểm mỗi phút:

  | Job | Lịch | Cách kích hoạt khi chạy tay |
  | --- | --- | --- |
  | ExpireReservations | Lần đầu khi API khởi động, sau đó mỗi 10 phút | Khởi động lại API hoặc chờ tối đa 10 phút |
  | ReservationExpiryReminder | Lần đầu khi API khởi động, sau đó mỗi giờ | Khởi động lại API |
  | MarkOverdueLoans | Mỗi ngày 1 lần, sau 01:00 giờ Việt Nam | Khởi động lại API sau 01:00 (mốc lần chạy chỉ lưu trong bộ nhớ); chờ 10 phút không có tác dụng |
  | DueReminder | Mỗi ngày 1 lần, sau 08:00 giờ Việt Nam | Khởi động lại API sau 08:00 |

  Tắt toàn bộ job bằng cấu hình `Jobs:Enabled=false`. Case OTP hết hạn dùng SQL lùi thời điểm tạo OTP.
- **Khôi phục:** mỗi bộ test đặt trạng thái đầu bằng script seed hoặc transaction rollback và dọn lại sau khi chạy; không dùng chung dữ liệu giữa các bộ test.
- **Bí mật:** không đưa mật khẩu thật, token thật, App Password SMTP vào dữ liệu test hoặc bằng chứng.

## 10. Tiêu chí bắt đầu

| Mức | Điều kiện bắt đầu |
| --- | --- |
| Chung | Test Plan được duyệt; truy cập được repo; SRS v1.0 là bản tham chiếu; điểm cần làm rõ mức nghiêm trọng của module liên quan đã xử lý hoặc ghi nhận. |
| Unit | ENV-1 build thành công. |
| API | ENV-2 chạy được; endpoint của module đã triển khai; với case cần CSDL thì ENV-3 đã nạp seed. |
| UI | ENV-4 chạy được; ghi rõ mock hay API thật. |
| Tích hợp và nghiệm thu | ENV-5 sẵn sàng; smoke test API và UI đạt. |

Không yêu cầu toàn bộ hệ thống hoàn thiện mới bắt đầu kiểm thử; điều kiện được đánh giá theo từng mức.

## 11. Tiêu chí kết thúc

Các ngưỡng dưới đây là mục tiêu đề xuất, GVHD và nhóm xác nhận khi duyệt.

| Tiêu chí | Ngưỡng |
| --- | --- |
| Case ưu tiên Cao trong phạm vi có thể thực thi | 100% đã chạy; case không chạy được phải Blocked kèm lý do và người duyệt |
| Tỷ lệ Passed của case ưu tiên Cao đã chạy | ≥ 95% |
| Lỗi Critical | 0 lỗi còn mở |
| Lỗi High | 0 lỗi còn mở, hoặc có chấp thuận ngoại lệ bằng văn bản |
| Bao phủ yêu cầu trong RTM | 100% trong 66 FR thuộc phạm vi có ít nhất 1 test case |
| Bao phủ BR | 100% trong 44 BR thuộc phạm vi có ít nhất 1 test case, hoặc được ghi nhận lý do không kiểm được |
| Kết quả tự động | Có báo cáo xUnit và file bằng chứng kèm theo |
| Báo cáo cuối | Thống kê Passed, Failed, Blocked, Not Executed; nêu giới hạn môi trường, phạm vi và case thiếu bằng chứng |

## 12. Tiêu chí tạm dừng và tiếp tục

| Tạm dừng khi | Tiếp tục khi |
| --- | --- |
| Môi trường không ổn định, build thất bại, hoặc dữ liệu test không hợp lệ | Nguyên nhân khắc phục, môi trường xác nhận ổn định |
| Hơn 30% case của một bộ test bị chặn cùng một nguyên nhân | Nguyên nhân khắc phục và smoke test liên quan đạt |
| Có lỗi Critical chặn luồng chính (đăng nhập, mượn, trả) | Lỗi được sửa và xác nhận lại |

## 13. Quản lý lỗi

### 13.1. Mức độ nghiêm trọng

| Mức | Định nghĩa | Ví dụ |
| --- | --- | --- |
| Critical | Mất dữ liệu, sai tiền hoặc tồn kho, lộ quyền, hoặc chặn luồng chính | Hai độc giả cùng mượn bản cuối; phạt tính sai; Reader xem được chức năng Admin |
| High | Chức năng chính sai hoặc không dùng được, có cách tránh khó | Không gia hạn được dù đủ điều kiện |
| Medium | Chức năng phụ sai hoặc thiếu, có cách tránh | Lọc danh mục sai trạng thái nhãn |
| Low | Giao diện, chính tả, thông báo chưa đúng nội dung | Sai chữ ở toast |

### 13.2. Quy trình

1. Ghi lỗi gồm: mã, tiêu đề, module, mã test case, mức độ, bước tái hiện, kết quả mong đợi và thực tế, bằng chứng, môi trường.
2. Trạng thái: New → Assigned → Fixed → Verified → Closed; có thể Rejected hoặc Deferred kèm lý do.
3. Lỗi Critical và High được báo ngay cho người phụ trách module; Low gộp theo đợt.
4. Sau khi sửa phải chạy lại test case gốc và các case liên quan (hồi quy) trước khi đóng.
5. Nơi theo dõi: GitHub Issues với nhãn theo mức độ và module, hoặc một sheet Defect trong workbook; nhóm chọn một và dùng nhất quán.

## 14. Vai trò và trách nhiệm

| Vai trò | Trách nhiệm | Người phụ trách |
| --- | --- | --- |
| Trưởng nhóm kiểm thử | Duyệt kế hoạch, theo dõi tiến độ, quyết định tạm dừng và ngoại lệ | Bùi Thị Thu Hương |
| Thiết kế test case | Viết và rà soát test case, cập nhật RTM, thiết kế case cho yêu cầu mới | Bùi Thị Thu Hương, Bùi Hồ Trúc Anh |
| Kiểm thử tự động (Unit, API) | Viết và chạy xUnit, LogicHarness, báo cáo kết quả | Bùi Hồ Trúc Anh, Đỗ Đăng Khoa |
| Kiểm thử thủ công (UI, tích hợp) | Thực thi case thủ công, ghi bằng chứng | Bùi Hồ Trúc Anh, Nguyễn Gia Huy |
| Môi trường và dữ liệu | Dựng ENV-1…5, seed và reset dữ liệu | Đỗ Đăng Khoa |
| Quản lý lỗi | Phân loại, theo dõi và xác nhận đóng lỗi | Nguyễn Gia Huy |

Nhóm có 4 thành viên nên một người có thể giữ nhiều vai trò; người viết test case của một module không nên là người duy nhất rà soát chính case đó.

## 15. Lịch kiểm thử

Lịch theo tuần tương đối kể từ ngày Test Plan được duyệt (Tuần 1); ngày cụ thể do nhóm gán theo kế hoạch môn học.

| Giai đoạn | Công việc | Thời lượng | Sản phẩm |
| --- | --- | --- | --- |
| 1. Chuẩn bị | Duyệt kế hoạch; lập workbook và RTM; thiết kế ~32 case mới; dựng ENV-3, ENV-3M và seed | Tuần 1 | Workbook, RTM, case mới |
| 2. Unit và API | Chạy xUnit và LogicHarness; bổ sung test API cho yêu cầu mới | Tuần 2 | Báo cáo xUnit, log LogicHarness |
| 3. Chức năng nhóm rủi ro cao | DESK, RES, SEC, DATA (mức API và thủ công); chạy 80 ca thủ công, ca nhóm rủi ro cao trước | Tuần 3 | Kết quả và lỗi |
| 4. Chức năng còn lại và UI | Các module còn lại; UI trên ENV-4 | Tuần 4 | Kết quả và lỗi |
| 5. Tích hợp, nghiệm thu | ENV-5 nếu sẵn sàng: SMTP, scheduler, tải, AC-01…12 | Tuần 5 | Kết quả AC |
| 6. Hồi quy và báo cáo | Chạy lại lỗi đã sửa, chốt RTM, viết Test Report | Tuần 6 | Test Report |

## 16. Rủi ro và giảm thiểu

| Rủi ro | Khả năng | Ảnh hưởng | Giảm thiểu |
| --- | --- | --- | --- |
| ENV-5 không kịp chuẩn bị (Docker tải, `k6`) | Trung bình | Case hiệu năng bị chặn | Ưu tiên API và thủ công; ghi Blocked kèm lý do; dùng script `tools/loadtest/run-loadtest.sh` trên container tạm |
| Không điều khiển được đồng hồ khi chạy tay | Trung bình | Khó kiểm tay case hạn giữ, quá hạn | Biên thời gian kiểm bằng test tự động với `TimeProvider` giả lập; chạy tay dùng SQL hỗ trợ và khởi động lại API theo bảng lịch job ở mục 9 |
| SRS v1.0 và repo lệch nhau (refresh token, Kiosk, số bảng, import/export, BackupJob) | Cao | Case sai kỳ vọng hoặc kiểm thứ không có | Phụ lục A; thống nhất với nhóm: cập nhật SRS hoặc đưa vào backlog |
| Chạy WPF nhầm chế độ mock (cờ `Use*` tắt) | Trung bình | UI Test không phản ánh hành vi thật | Ghi rõ mock hay thật; không dùng kết quả mock làm bằng chứng backend |
| Điểm chờ xác nhận ở SRS Phụ lục D thay đổi kỳ vọng | Trung bình | Phải sửa case | Đánh dấu case phụ thuộc; rà soát lại khi nhóm chốt |
| Tranh chấp bản cuối khó tái hiện | Trung bình | Bỏ sót lỗi Critical | Dùng test song song ở ENV-3, lặp nhiều lần |
| Workbook lịch sử 261 case / 103 UTCID không có trong repo | Thấp | Không đối chiếu được số liệu của bản 1.0 | Đã lập workbook và RTM mới trong repo; bao phủ được đo theo RTM mới |
| Thiếu nhân lực hoặc thời gian | Trung bình | Không chạy hết | Theo mức ưu tiên ở mục 6; cắt từ nhóm Thấp |

## 17. Sản phẩm bàn giao

- Test Plan (tài liệu này).
- `TEST_CASE_WORKBOOK.md`: 80 case thủ công và 32 case bổ sung ở mục 4.3, kèm trạng thái và bằng chứng.
- `MANUAL_TEST_M1_M5.md`: kịch bản và kết quả chạy từng ca thủ công.
- `REQUIREMENTS_TEST_RTM.md`: RTM dòng-một theo SRS v1.0 cho FR, BR, DR, AC, UC và NFR.
- Báo cáo thực thi xUnit (`api-tests.trx`), log LogicHarness và bằng chứng thủ công (ảnh, log).
- Danh sách lỗi và trạng thái (mục Defect trong `TEST_REPORT.md`).
- `TEST_REPORT.md`: kết quả từng đợt chạy.

## 18. Truy vết

- Nguồn đối chiếu: ma trận truy vết ở SRS chương 12 (FR → UC, màn hình, API, bảng, BR) và RTM của workbook (FR → test case).
- Mỗi test case có cột: mã case, module, FR, BR, UC, kỹ thuật thiết kế, mức ưu tiên, môi trường, loại kiểm thử.
- Khi SRS thay đổi, cập nhật RTM trước, sau đó mới sửa test case; thay đổi được ghi trong log PR của kho tài liệu.
- Báo cáo bao phủ: FR có test case / 66 FR trong phạm vi; BR có test case / 44 BR trong phạm vi; AC đã chạy / 11 AC trong phạm vi.

## 19. Phê duyệt

| Vai trò | Họ tên | Chữ ký | Ngày |
| --- | --- | --- | --- |
| Giảng viên hướng dẫn | Nguyễn Thị Thanh Trúc |  |  |
| Trưởng nhóm | Bùi Thị Thu Hương  |  |  |
| Thành viên | Bùi Hồ Trúc Anh |  |  |

## Phụ lục A. Sai lệch giữa SRS v1.0 và hiện thực trong repo

Bảng dưới liệt kê các điểm SRS v1.0 (bản gốc) khác repo và ảnh hưởng tới kiểm thử. Ngày 21/12/2026 SRS đã được hiệu chỉnh theo D-19, D-20, D-21 (Phụ lục B của SRS); cột "Trạng thái SRS" cho biết điểm nào đã đồng bộ. Phần chưa hiện thực vẫn là yêu cầu của SRS và nằm ngoài phạm vi kiểm thử ở mục 4.2. Test Plan này kiểm theo hành vi thực tế của repo.

| STT | SRS v1.0 / Test Plan 1.0 | Repo (thực tế) | Ảnh hưởng tới kiểm thử | Trạng thái SRS |
| --- | --- | --- | --- | --- |
| 1 | .NET 8, EF Core 8, ASP.NET Core 8, LiveCharts | API .NET 10, EF Core 10, Npgsql 10; WPF .NET 8; biểu đồ vẽ bằng control riêng | ENV-1 cần cả .NET 8 và .NET 10 SDK | Đã đồng bộ (D-21) |
| 2 | 15 bảng, có refresh_tokens (D-12, DR-12) | 16 bảng; có email_outbox và password_reset_otps; không có refresh_tokens | Không có DR-12; thêm case ghi email_outbox | Đã đồng bộ (D-20, D-21) |
| 3 | Access token 15 phút, refresh token 7 ngày (FR-AUTH-09) | JWT 480 phút, không dùng refresh token | Thay case refresh bằng case hết hạn 480 phút; FR-AUTH-09 ngoài phạm vi | Đã đồng bộ (D-20) |
| 4 | Chế độ Kiosk, KioskIdleMinutes (FR-KIO-01…04, AC-11) | Ngoài phạm vi, chưa có endpoint | Không thiết kế case Kiosk; FR-KIO-01…04 ngoài phạm vi | Còn là yêu cầu, chưa hiện thực |
| 5 | Test Plan 1.0: MailHog hoặc Papercut | Mailpit, docker compose --profile mail up -d | Dùng Mailpit ở ENV-3M | Không thuộc SRS |
| 6 | SRS mục 9.6: ExpireReservations mỗi 10 phút, MarkOverdue 01:00, DueReminder 08:00, ReservationExpiryReminder mỗi giờ, BackupJob 02:00; Test Plan 1.0: đồng hồ điều khiển được | Bốn job đầu chạy đúng lịch SRS (`CirculationJobsHostedService`); không có BackupJob; test tự động dùng `TimeProvider` giả lập, ứng dụng đang chạy thì không chỉnh được giờ | NFR-10 ngoài phạm vi; chạy tay dùng SQL hỗ trợ và khởi động lại API (mục 9) | Khớp; BackupJob chưa hiện thực |
| 7 | Test Plan 1.0: workbook 261 case / 103 UTCID / RTM | Không có trong repo; đã lập workbook và RTM mới | Số liệu 261 và 103 không dùng làm căn cứ | Không thuộc SRS |
| 8 | Import Excel/CSV (FR-BOOK-06, BR-23), export kho Excel/CSV chọn cột (FR-BOOK-07), xuất báo cáo PDF/Excel (FR-RPT-05) | API chưa có endpoint; WPF xuất CSV ở client cho kho sách và báo cáo | FR-BOOK-06, BR-23 ngoài phạm vi; FR-BOOK-07, FR-RPT-05 kiểm phần xuất CSV (`BookExportTests`, `Phase7Tests`, `Phase7VmTests`) | Còn là yêu cầu; Phụ lục C ghi theo hiện thực (D-22) |
| 9 | FR-AUTH-04: "Ghi nhớ đăng nhập" ghi nhớ mã người dùng | Đã nối: lưu tên đăng nhập (mã hoặc email) vào `%LOCALAPPDATA%\LIBERO\remembered-login.json`, không lưu mật khẩu | FR-AUTH-04 đủ phạm vi; test LogicHarness `RememberLoginTests`, ca X-08 | Đã sửa mã (DEF-02); SRS ghi rõ cách lưu |
| 10 | Mục 7.4, 7.5: tiền tố /api/v1, envelope data/error, Idempotency-Key, mã lỗi ERR_* | Route /api/…, trả thẳng DTO, `ApiError` + `ApiErrorCodes` (Contracts v2.3.0), không Idempotency-Key | Kỳ vọng mã lỗi trong test case theo `ApiErrorCodes` | Đã đồng bộ (D-20; Contracts v2.3.0 thêm #56, #57 cho bản sao lẻ) |
| 11 | In phiếu mượn, in biên nhận (FR-DESK-03, FR-DESK-07) | WPF chưa có chức năng in | Phần in ngoài phạm vi (mục 4.2) | Còn là yêu cầu, chưa hiện thực |
| 12 | NFR-12: sidebar tự thu gọn dưới 821 px; NFR-07: HTTPS + 308 | Cửa sổ tối thiểu 1100 px, sidebar thu gọn bằng nút; API dev chạy HTTP | NFR-12 kiểm theo 1100 px; NFR-07 ngoài phạm vi | Đã đồng bộ (D-21) |
