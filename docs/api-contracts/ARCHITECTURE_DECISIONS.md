# LIBERO — Quyết định kiến trúc và nghiệp vụ (đã chốt cho hợp đồng v2.1.0)

> Ngày 24/10/2026. Tổng hợp mọi mục chờ xác nhận từ `CONTRACT_CHANGELOG.md` (D-01…D-20), `SE104_REUSE_AUDIT.md` (D-A1…D-A8) và các khoảng trống mới tìm thấy khi đối chiếu prototype (D-21…D-27). Người dùng đã ủy quyền chọn phương án hợp lý; mọi quyết định có thể điều chỉnh khi có bằng chứng mới (ghi vào changelog).

**Trạng thái:** `Decided` = phù hợp tài liệu chính thức/prototype, FE và BE làm theo. `Provisional` = mặc định thực dụng, tài liệu thiếu hoặc mâu thuẫn; làm theo nhưng đổi được, thay đổi phải qua changelog. `Blocked` = không thể tiếp tục nếu chưa có quyết định. `Not applicable` = không áp dụng cho LIBERO.

**Thứ tự ưu tiên khi nguồn mâu thuẫn:** (1) SRS/SDD/Business Rules cho yêu cầu chính thức; (2) prototype cho luồng màn hình và hành vi UI; (3) SE104 chỉ là tham chiếu kỹ thuật.

| Trạng thái | Số mục |
|---|---|
| Decided | 20 |
| Provisional | 19 |
| Blocked | 0 |
| Not applicable | 2 |
| **Tổng** | **41** |

**Không có mục `Blocked`.** Các mục `Provisional` không chặn bắt đầu; BE agent cần xác minh D-A2 (gói trên net10) ngay ở bước tạo project.

## Bảng tổng hợp

| ID | Vấn đề | Trạng thái | Quyết định |
|---|---|---|---|
| **D-A1** | CSDL | Provisional | PostgreSQL. Khóa hàng bằng `SELECT … FOR UPDATE` (SQL thô trong transaction); EF Core + provider Npgsql; mọi `DateTimeOffset` lưu `timestamptz` UTC. |
| **D-A2** | Target framework & gói | Provisional | `LIBERO.Contracts` giữ `net8.0` (không multi-target); `LIBERO.Api` dự kiến `net10.0` (LTS), WPF giữ `net8.0-windows`. Điều kiện: BE agent phải `dotnet restore/build` thành công với EF Core, Npgsql provider, JwtBearer, BCrypt trên net10; nếu có gói không khả dụng thì lùi về `net8.0` + gói 8.x (không cần đổi Contracts). |
| **D-A3** | Token và phiên | Provisional | Không refresh token. Access JWT HS256 mang `sub` (UserId), `role`, `jti`; thời hạn cấu hình `Jwt:AccessTokenMinutes` (mặc định 480). Hết hạn → 401 → FE đưa về đăng nhập. |
| **D-12** | Đăng xuất và ghi nhớ đăng nhập | Provisional | Đăng xuất = **phía client**: xóa token (bộ nhớ + kho lưu), không có endpoint. 'Ghi nhớ đăng nhập' (mặc định bật như prototype) = **phía client**: lưu token bằng DPAPI (`ProtectedData`, CurrentUser) để lần mở sau không phải đăng nhập lại cho tới khi token hết hạn; tắt = chỉ giữ trong bộ nhớ. |
| **D-27** | Kiểm tra trạng thái tài khoản khi dùng token cũ | Provisional | BE kiểm `UserStatus == Active` ở mỗi request đã xác thực (hook `OnTokenValidated`) và khi mượn/đặt giữ; tài khoản `Locked` → 403 `ACCOUNT_LOCKED`. |
| **D-A4** | Phân quyền | Decided | `[Authorize(Roles=…)]` theo ma trận BR-32 + kiểm quyền sở hữu ở service (độc giả chỉ thấy dữ liệu của mình; UserId lấy từ token). |
| **D-A5** | Admin ban đầu | Decided | Seed bằng biến môi trường lần chạy đầu nếu chưa có Admin: `LIBERO_BOOTSTRAP_ADMIN_EMAIL`, `LIBERO_BOOTSTRAP_ADMIN_PASSWORD`; `UserCode = AD0001`, buộc dùng mật khẩu ≥ 8 ký tự. Dữ liệu demo chỉ trong script `database/dev-seed` cho môi trường Development, không nằm trong migration. |
| **D-A6** | Credential SMTP lộ trong SE104 | Not applicable | Không thuộc LIBERO. Chủ repo SE104 cần thu hồi/đổi mật khẩu ứng dụng của tài khoản bị lộ. LIBERO lưu SMTP trong `SystemConfigs` (App Password mã hóa). |
| **D-A7** | Job nền (UC-20) | Decided | `BackgroundService`/`IHostedService` trong `LIBERO.Api` (hết hạn đặt giữ mỗi 15 phút, nhắc hạn, cập nhật Overdue, email); mỗi lần chạy trong transaction có khóa; không dùng Hangfire. |
| **D-A8** | Phạm vi tái sử dụng SE104 | Decided | Chỉ mượn các mẫu đã xếp Reuse/Adapt trong `SE104_REUSE_AUDIT.md` §5.1 (#2–#6, #8, #9, #11, #12, #15, #16, #23, #24); không sao chép entity/migration/service nghiệp vụ kho, Redis, Hangfire, AutoMapper, Autofac. |
| **D-01** | Thu phạt tồn đọng | Provisional | Thêm `GET /api/fines` (`FineSearchQuery`: UserCode, Status) và `PUT /api/fines/{id}/collect` (Librarian) → `FineDto`; ghi PaidAt/CollectedBy + Audit 'Thu phạt'. `FineDto` thêm `ReaderUserCode`, `ReaderName`. |
| **D-02** | Bộ mã lỗi `ApiErrorCodes` | Decided | Dùng bộ mã trong `ApiErrorCodes` (đã mở rộng ở 2.1.0). Mọi 4xx trả `ApiError`; lỗi 400 có `FieldErrors`; 409 có `Code`. |
| **D-03** | Mượn từ đơn Confirmed (BR-13) | Decided | `CreateLoansRequest` không có `ReservationId`. Khi quét ISBN với `ForCheckout=true&UserCode=…` server trả bản sao đang giữ cho độc giả đó; khi tạo phiếu mà bản sao ở trạng thái Reserved cho đúng độc giả có đơn Confirmed → trong cùng transaction: đơn → `Completed`, bản sao → `Borrowed`, ghi `Loans.ReservationId`. |
| **D-04** | Độc giả không đủ điều kiện mượn | Decided | `GET /api/readers/{code}/eligibility` → 200 `ReaderEligibilityDto` khi đủ; **409 + `ApiError.Code`** (`ACCOUNT_LOCKED`/`READER_HAS_UNPAID_FINES`/`READER_HAS_OVERDUE_LOANS`/`LOAN_LIMIT_EXCEEDED`) + `Message` tiếng Việt khi không đủ. |
| **D-05** | Quét ISBN tại quầy mượn | Provisional | Prototype cho phép 'Barcode hoặc ISBN'. Quét barcode → `GET /api/books/lookup?barcode=`. Quét ISBN → `GET /api/books/lookup?isbn=&forCheckout=true&userCode=` trả `BookLookupResultDto.Copy` là bản sao server chọn (ưu tiên bản đã giữ cho độc giả; còn lại bản Available có `BookCopyId` nhỏ nhất, tình trạng Good/MinorDamage). Phiếu tạm vẫn giữ `BookCopyId`; không giữ chỗ trước. |
| **D-06** | Tác giả/thể loại | Decided | Thêm/sửa sách gửi `AuthorName`, `CategoryName` (cắt khoảng trắng, so khớp không phân biệt hoa thường/dấu; chưa có thì tạo trong cùng transaction). Lọc danh mục dùng `CategoryId`. Không tạo màn/endpoint CRUD thể loại hay tác giả. |
| **D-07** | Thống kê kho | Provisional | `GET /api/books/inventory/stats` (Librarian) → `InventoryStatsDto`; tính trên toàn kho, không theo bộ lọc. **Đổi so với 2.0:** `DamagedOrLostCopies` tách thành `DamagedCopies` và `LostCopies`. |
| **D-08** | Ảnh bìa, file mẫu, commit import, cột export | Provisional | Ảnh bìa: `POST /api/books/{id}/cover` (multipart, trường `file`, JPG/PNG/WEBP ≤ 5 MB) → `BookDetailDto`; FE lưu sách trước rồi tải ảnh. File mẫu: `GET /api/books/import/template`. Commit import gửi lại các dòng hợp lệ (`BookImportCommitRequest`). Cột export: `BookExportColumns`. |
| **D-09** | Hồ sơ và mật khẩu | Provisional | `UpdateProfileRequest` có `Email` tùy chọn (null = giữ nguyên; trùng → 409). Hộp thoại hồ sơ nhân viên trong prototype có 'Mật khẩu mới' không có mật khẩu cũ → FE cần thêm ô 'Mật khẩu hiện tại' và dùng `PUT /api/me/password` (không đổi mật khẩu qua hồ sơ). |
| **D-10** | Động từ hủy đặt giữ | Decided | Giữ `DELETE /api/reservations/{id}/cancel` như SDD (trả `ReservationDto` trạng thái `Cancelled`). |
| **D-11** | Mã HTTP khi OTP sai | Decided | 400 + `Code=INVALID_OTP` + `FieldErrors.Otp` (sai/hết hạn/đã dùng). **Sửa tài liệu v2** (trước đó ghi 409). |
| **D-13** | Giờ mở cửa công khai | Provisional | `GET /api/public/opening-hours` (không cần token) → `LibraryHoursDto` (07:30, 20:00, ISO 1–6). Chỉ hiển thị; không chặn thao tác (BR-37). FE so với đồng hồ địa phương để hiện 'Đang mở/đóng cửa'. |
| **D-14** | Ngữ nghĩa KPI báo cáo | Provisional | KPI tính theo kỳ chọn (`ReportRange`) và so với kỳ liền trước cùng độ dài; FE đổi nhãn 'tháng này' thành 'trong kỳ' khi kỳ ≠ 1 tháng. 'Phạm vi' của hộp thoại xuất báo cáo = `ReportRange` (mặc định kỳ đang chọn). |
| **D-15** | Gửi email thử SMTP | Provisional | `POST /api/admin/config/smtp-test` không body; gửi tới email của Admin đang đăng nhập bằng cấu hình **đã lưu**; thành công 200, lỗi 502 `SMTP_TEST_FAILED`. |
| **D-16** | Lọc Audit Log | Decided | Chỉ phân trang (`PagedQuery`), mới nhất trước; không bộ lọc. |
| **D-17** | Mục tiêu điều hướng của thông báo | Provisional | `NotificationDto.TargetScreen/TargetTab/TargetRefId` dùng giá trị trong `NotificationTargets` (lấy từ `go:[màn,id,tab]` của prototype). Số chưa đọc trả kèm danh sách (`NotificationListDto`). |
| **D-18** | Nền tảng Web hay WPF | Provisional | Hợp đồng không phụ thuộc client. Triển khai hiện tại: WPF (theo yêu cầu dự án). Cần sửa Vision/Test Plan ghi 'Web'. |
| **D-19** | Quy ước thời gian | Decided | Mọi `DateTimeOffset` do API trả là UTC (offset `+00:00`); FE đổi sang giờ địa phương để hiển thị. Hạn trả/hết hạn tính theo thời điểm tuyệt đối; 'số ngày trễ' tính theo ngày lịch giờ Việt Nam (UTC+7). |
| **D-20** | Thứ tự phase | Decided | Phase 1: Auth, Users, Books/Categories/Copies, Loans, Reservations, Fines (+ đọc config). Phase 2: Wishlist, Reviews, Notifications, Dashboard, Report summary, job nền. Phase 3: ghi config/SMTP, Audit Log (xem), Import/Export, Report export, giờ mở cửa. Ghi Audit Log từ Phase 1. |
| **D-21** | Lịch sử mượn gần đây của một đầu sách | Provisional | `GET /api/books/{id}/loans` (Librarian, `PagedQuery`) → `PagedResult<LoanDto>`. |
| **D-22** | Trạng thái yêu thích và quyền đánh giá | Decided | `BookDetailDto.IsWishlisted` và `CanReview` (bool?, chỉ có với Reader). |
| **D-23** | 'Đối tượng' độc giả (Sinh viên · Khoa CNTT) | Provisional | Không đưa vào contract; FE hiển thị họ tên và mã thẻ. Cần bổ sung SDD (cột trong Users) nếu muốn hiển thị. |
| **D-24** | Thông báo/luồng chỉ có trong prototype | Not applicable | Không triển khai 'Yêu cầu đổi vai trò chờ phê duyệt' (BR-34: Admin đổi trực tiếp) và 'Sách bạn quan tâm có bản mới' (không có BR). Thông báo BE tạo chỉ gồm sự kiện có trong BR-11/BR-25/FR-NTF-03/BR-28/UC-20. |
| **D-25** | Sinh barcode và nhập Excel | Provisional | Barcode liên tiếp = tăng cụm chữ số cuối của `StartBarcode`, giữ độ dài (LB-000123 → LB-000124); không có cụm chữ số → 400 `FieldErrors.StartBarcode`. Import: cột tùy chọn 'Mã vạch bắt đầu' (`BookImportRowDto.StartBarcode`); thiếu thì server sinh tiếp sau mã lớn nhất tiền tố `LB-`. |
| **D-26** | Phạm vi thay đổi 2.0 → 2.1 | Decided | Đổi tên duy nhất: `InventoryStatsDto.DamagedOrLostCopies` → `DamagedCopies` + `LostCopies`. Phần còn lại là bổ sung. |
| **D-28** | Kiểu id ở từng ranh giới | Decided | DB và entity dùng `long` (BIGINT); `LIBERO.Contracts` và các record nghiệp vụ (`ReaderRecord`…) dùng `int`; WPF dùng `string` (`ApiIds`). Đổi kiểu **chỉ** ở adapter, bằng `IdConversion` (`ToContract` ném `OverflowException` khi id ngoài khoảng `int`, không cắt cụt im lặng). |
| **D-29** | Gửi email qua outbox | Decided | Mọi email đi qua bảng `email_outbox` (Pending/Sent/Failed), ghi **cùng transaction** với nghiệp vụ; một worker gửi và thử lại theo `next_attempt_at`. Chống trùng bằng `dedupe_key` duy nhất. Thân email OTP bị xóa ngay sau khi gửi (`body = NULL`, BR-31). |
| **D-30** | Bản ghi và đơn vị công việc dùng chung | Decided | `ReaderRecord/BookRecord/CopyRecord/ReservationRecord` và `BookStock` ở `LIBERO.Api.Persistence`, không thuộc riêng Reservations hay Loans; `IReservationRepository` và `ILoanRepository` cùng kế thừa `IUnitOfWork` để một transaction bao cả hai nghiệp vụ. Có `ArchitectureTests` chặn phụ thuộc vòng giữa các module. |
| **D-31** | Giới hạn tần suất và proxy | Provisional | Endpoint công khai (đăng nhập, OTP, quên mật khẩu) gắn `[EnableRateLimiting("public-auth")]`: mặc định 10 request/60 giây/IP, cấu hình `RateLimiting:PublicAuth`; vượt → 429 `ApiError` (không có `Code`) kèm `Retry-After`. `ForwardedHeaders` **tắt mặc định**, bật phải khai `KnownProxies`/`KnownNetworks`. Con số 10/60 là mặc định thực dụng, SRS không nêu. |
| **D-32** | Job nền và tham số nghiệp vụ | Decided | Bản 1.0 chạy **một** instance API; job nền không có khóa phân tán nên không chạy nhiều instance. Tham số nghiệp vụ (`IBusinessParametersProvider`) đọc lại ở mỗi lần dùng trong transaction, chưa cache; nếu sau này cache phải có cách làm mới ngay khi Admin đổi cấu hình. Không dùng Redis ở 1.0 (SRS ghi tùy chọn). |
| **D-33** | Phương thức đọc của dịch vụ UI | Decided | Mọi phương thức đọc trong `Services/Data` (`Get…`, `Find…`, `Is…`) trả `ServiceResult<T>`, không trả giá trị trần. Không tìm thấy = thành công với `Value = null`; lỗi tải (mất mạng, 500, 403…) = `Success = false`. Trang dùng `ValueOrThrow()` để vào trạng thái lỗi có Thử lại; lệnh và hộp thoại kiểm `Success` và báo toast. |
| **D-34** | Đăng nhập vào tài khoản đang bị khóa | Provisional | `POST /auth/login` kiểm mật khẩu **trước** khi xét khóa. Sai mật khẩu → luôn 401 `INVALID_CREDENTIALS` (không tăng bộ đếm, không ghi thêm Audit/thông báo); đúng mật khẩu mà tài khoản `Locked` → 403 `ACCOUNT_LOCKED` (BR-29). Lần sai thứ 5 vẫn trả 401, lần thử đúng kế tiếp mới là 403. Số lần sai tối đa là hằng số 5 (không đọc `system_configs`). |
| **D-35** | Đổi mật khẩu, hồ sơ và Admin demo | Provisional | `PUT /me/password`: sai mật khẩu hiện tại → 409 `WRONG_CURRENT_PASSWORD` và ghi Audit "Đổi mật khẩu thất bại", **không** tăng `failed_login_count` (không khóa tài khoản); mật khẩu mới phải khác mật khẩu cũ (D-25, 400 trên `NewPassword`). Số điện thoại hồ sơ: 9–15 chữ số. Dev-seed tạo Admin demo `AD0001`, bỏ qua nếu đã có Admin. |
| **D-36** | Giới hạn số bản sao mỗi lần nhập | Provisional | `POST /books`: `CopyCount` từ 1 đến 1000, ngoài khoảng → 400 `FieldErrors.CopyCount` (tránh cấp phát bộ nhớ theo số client gửi → 500). Contracts không đổi. |

## Chi tiết (căn cứ và tác động)

### D-A1 — CSDL  `Provisional`

- **Quyết định:** PostgreSQL. Khóa hàng bằng `SELECT … FOR UPDATE` (SQL thô trong transaction); EF Core + provider Npgsql; mọi `DateTimeOffset` lưu `timestamptz` UTC.
- **Căn cứ:** SRS, SDD, Vision (PostgreSQL) mâu thuẫn Test Plan và Midterm Report (SQL Server). SDD/BR-39 yêu cầu `FOR UPDATE`. Entity/migration SE104 không dùng lại nên đổi provider không mất công. Phải sửa Test Plan phần môi trường.
- **Contract/DTO:** Không đổi
- **Tác động FE:** Không ảnh hưởng (chỉ nói chuyện qua HTTP)
- **Tác động BE:** Chọn provider, migration mới, script `database/`
- **Tác động kiểm thử:** Môi trường test dùng PostgreSQL; sửa Test Plan

### D-A2 — Target framework & gói  `Provisional`

- **Quyết định:** `LIBERO.Contracts` giữ `net8.0` (không multi-target); `LIBERO.Api` dự kiến `net10.0` (LTS), WPF giữ `net8.0-windows`. Điều kiện: BE agent phải `dotnet restore/build` thành công với EF Core, Npgsql provider, JwtBearer, BCrypt trên net10; nếu có gói không khả dụng thì lùi về `net8.0` + gói 8.x (không cần đổi Contracts).
- **Căn cứ:** Cả .NET 8 và 9 hết hỗ trợ 10/11/2026 (Microsoft .NET Blog 29/06/2026). Project `net10.0` tham chiếu được thư viện `net8.0`, và WPF `net8.0` cũng vậy, nên multi-target Contracts chưa cần thiết. Chưa kiểm tra được khả năng restore gói vì môi trường không có `dotnet`.
- **Contract/DTO:** Không đổi (version 2.1.0)
- **Tác động FE:** Không đổi TFM; nâng WPF lên net10 là quyết định riêng sau này
- **Tác động BE:** Kiểm tra gói trước khi viết code
- **Tác động kiểm thử:** Build CI cho cả 3 project

### D-A3 — Token và phiên  `Provisional`

- **Quyết định:** Không refresh token. Access JWT HS256 mang `sub` (UserId), `role`, `jti`; thời hạn cấu hình `Jwt:AccessTokenMinutes` (mặc định 480). Hết hạn → 401 → FE đưa về đăng nhập.
- **Căn cứ:** SDD không có refresh/logout; `LoginResponse` chỉ có `AccessToken` + `Role`. Bề mặt tấn công nhỏ hơn SE104 (S-2).
- **Contract/DTO:** `LoginResponse` giữ nguyên
- **Tác động FE:** Bắt 401 toàn cục → về màn hình đăng nhập
- **Tác động BE:** Phát/kiểm JWT (UTC, `ClockSkew` nhỏ), secret từ user-secrets/env
- **Tác động kiểm thử:** Test token hết hạn/sai khóa/sai role

### D-12 — Đăng xuất và ghi nhớ đăng nhập  `Provisional`

- **Quyết định:** Đăng xuất = **phía client**: xóa token (bộ nhớ + kho lưu), không có endpoint. 'Ghi nhớ đăng nhập' (mặc định bật như prototype) = **phía client**: lưu token bằng DPAPI (`ProtectedData`, CurrentUser) để lần mở sau không phải đăng nhập lại cho tới khi token hết hạn; tắt = chỉ giữ trong bộ nhớ.
- **Căn cứ:** Prototype: `out()` chỉ xóa trạng thái, checkbox 'Ghi nhớ đăng nhập' không gửi gì lên server. Không thêm trường vào `LoginRequest`.
- **Contract/DTO:** Không đổi
- **Tác động FE:** Triển khai lưu/xóa token (không đưa token vào log/crash)
- **Tác động BE:** Không có endpoint
- **Tác động kiểm thử:** Test FE: đăng xuất xóa kho lưu

### D-27 — Kiểm tra trạng thái tài khoản khi dùng token cũ  `Provisional`

- **Quyết định:** BE kiểm `UserStatus == Active` ở mỗi request đã xác thực (hook `OnTokenValidated`) và khi mượn/đặt giữ; tài khoản `Locked` → 403 `ACCOUNT_LOCKED`. Cùng hook so claim `role` của token với `users.role` (BR-34: Admin đổi vai trò trực tiếp); khác nhau → 401 để client đăng nhập lại (bổ sung theo quyết định của chủ dự án, 04/12/2026).
- **Căn cứ:** BR-29: tài khoản bị khóa không mượn/đặt được; JWT không trạng thái sẽ tiếp tục hợp lệ nếu không kiểm. Chỉ ~700 người dùng nên một truy vấn khóa chính mỗi request chấp nhận được.
- **Contract/DTO:** Dùng `ApiErrorCodes.AccountLocked`
- **Tác động FE:** FE xử lý 403 ACCOUNT_LOCKED = đăng xuất + thông báo BR-29
- **Tác động BE:** Middleware/handler kiểm trạng thái
- **Tác động kiểm thử:** Test: khóa tài khoản rồi dùng token cũ

### D-A4 — Phân quyền  `Decided`

- **Quyết định:** `[Authorize(Roles=…)]` theo ma trận BR-32 + kiểm quyền sở hữu ở service (độc giả chỉ thấy dữ liệu của mình; UserId lấy từ token).
- **Căn cứ:** BR-32 là ma trận cố định 3 vai trò; mô hình quyền theo kho của SE104 không áp dụng.
- **Contract/DTO:** Cột Quyền trong CONTRACT_MAPPING
- **Tác động FE:** Menu theo `Role`; vẫn không thay thế kiểm tra server
- **Tác động BE:** Policy/attribute từng controller
- **Tác động kiểm thử:** Test mỗi endpoint × mỗi role (401/403) và truy cập chéo độc giả

### D-A5 — Admin ban đầu  `Decided`

- **Quyết định:** Seed bằng biến môi trường lần chạy đầu nếu chưa có Admin: `LIBERO_BOOTSTRAP_ADMIN_EMAIL`, `LIBERO_BOOTSTRAP_ADMIN_PASSWORD`; `UserCode = AD0001`, buộc dùng mật khẩu ≥ 8 ký tự. Dữ liệu demo chỉ trong script `database/dev-seed` cho môi trường Development, không nằm trong migration.
- **Căn cứ:** Prototype dùng `AD0001`. SE104 seed user mật khẩu yếu vào migration (S-5) — không lặp lại.
- **Contract/DTO:** Không đổi
- **Tác động FE:** Không
- **Tác động BE:** Bootstrap service, không log mật khẩu
- **Tác động kiểm thử:** Test: không có tài khoản mặc định khi thiếu biến

### D-A6 — Credential SMTP lộ trong SE104  `Not applicable`

- **Quyết định:** Không thuộc LIBERO. Chủ repo SE104 cần thu hồi/đổi mật khẩu ứng dụng của tài khoản bị lộ. LIBERO lưu SMTP trong `SystemConfigs` (App Password mã hóa).
- **Căn cứ:** Phát hiện S-1 trong audit.
- **Contract/DTO:** —
- **Tác động FE:** —
- **Tác động BE:** Không sao chép bất kỳ giá trị nào
- **Tác động kiểm thử:** Quét repo không còn secret

### D-A7 — Job nền (UC-20)  `Decided`

- **Quyết định:** `BackgroundService`/`IHostedService` trong `LIBERO.Api` (hết hạn đặt giữ mỗi 15 phút, nhắc hạn, cập nhật Overdue, email); mỗi lần chạy trong transaction có khóa; không dùng Hangfire.
- **Căn cứ:** Chỉ 3–4 job định kỳ, không cần dashboard; Hangfire.SqlServer của SE104 gắn SQL Server.
- **Contract/DTO:** Không có API
- **Tác động FE:** Thấy kết quả qua `ReservationStatus.Expired`, `LoanStatus.Overdue`, thông báo
- **Tác động BE:** Triển khai ở Phase 2
- **Tác động kiểm thử:** Test job với đồng hồ giả

### D-A8 — Phạm vi tái sử dụng SE104  `Decided`

- **Quyết định:** Chỉ mượn các mẫu đã xếp Reuse/Adapt trong `SE104_REUSE_AUDIT.md` §5.1 (#2–#6, #8, #9, #11, #12, #15, #16, #23, #24); không sao chép entity/migration/service nghiệp vụ kho, Redis, Hangfire, AutoMapper, Autofac.
- **Căn cứ:** Audit §5.
- **Contract/DTO:** —
- **Tác động FE:** —
- **Tác động BE:** Quy tắc làm việc
- **Tác động kiểm thử:** Review khi PR

### D-01 — Thu phạt tồn đọng  `Provisional`

- **Quyết định:** Thêm `GET /api/fines` (`FineSearchQuery`: UserCode, Status) và `PUT /api/fines/{id}/collect` (Librarian) → `FineDto`; ghi PaidAt/CollectedBy + Audit 'Thu phạt'. `FineDto` thêm `ReaderUserCode`, `ReaderName`.
- **Căn cứ:** BR-05 khóa độc giả đến khi nợ Paid; BR-16 cho phép Fine ở `Unpaid`; BR-38/BR-36 coi 'Thu phạt' là giao dịch riêng; prototype có khoản 'Chưa thu' (TX-2401), thông báo 'thanh toán tại quầy' và audit 'Thu phạt TX-2404'. Không có đường này thì BR-05 thành khóa vĩnh viễn.
- **Contract/DTO:** `FineSearchQuery` (mới), `FineDto` (+2 trường tùy chọn), `FINE_ALREADY_PAID`
- **Tác động FE:** Cần màn thu phạt cho thủ thư (ví dụ trong tab Mượn/Trả hoặc hồ sơ độc giả) — việc của FE, không có trong prototype hiện tại
- **Tác động BE:** 2 endpoint + audit
- **Tác động kiểm thử:** Test: thu phạt mở khóa mượn/đặt; thu 2 lần → 409

### D-02 — Bộ mã lỗi `ApiErrorCodes`  `Decided`

- **Quyết định:** Dùng bộ mã trong `ApiErrorCodes` (đã mở rộng ở 2.1.0). Mọi 4xx trả `ApiError`; lỗi 400 có `FieldErrors`; 409 có `Code`.
- **Căn cứ:** BR-41…BR-45 chỉ quy định HTTP + thông báo; FE cần phân biệt lý do 409.
- **Contract/DTO:** `ApiErrorCodes`
- **Tác động FE:** Map `Code` → thông báo/toast
- **Tác động BE:** Dùng hằng, không chuỗi tự do
- **Tác động kiểm thử:** Test kiểm `Code`

### D-03 — Mượn từ đơn Confirmed (BR-13)  `Decided`

- **Quyết định:** `CreateLoansRequest` không có `ReservationId`. Khi quét ISBN với `ForCheckout=true&UserCode=…` server trả bản sao đang giữ cho độc giả đó; khi tạo phiếu mà bản sao ở trạng thái Reserved cho đúng độc giả có đơn Confirmed → trong cùng transaction: đơn → `Completed`, bản sao → `Borrowed`, ghi `Loans.ReservationId`.
- **Căn cứ:** BR-07(1) đã cho phép bản sao 'giữ cho chính độc giả'; BR-13 mô tả đúng chuỗi chuyển trạng thái.
- **Contract/DTO:** `BookLookupQuery.ForCheckout/UserCode`
- **Tác động FE:** Gọi lookup kèm UserCode
- **Tác động BE:** Hoàn tất đơn trong transaction mượn
- **Tác động kiểm thử:** Test BR-13; bản đã giữ cho người khác → 409 `COPY_NOT_AVAILABLE`

### D-04 — Độc giả không đủ điều kiện mượn  `Decided`

- **Quyết định:** `GET /api/readers/{code}/eligibility` → 200 `ReaderEligibilityDto` khi đủ; **409 + `ApiError.Code`** (`ACCOUNT_LOCKED`/`READER_HAS_UNPAID_FINES`/`READER_HAS_OVERDUE_LOANS`/`LOAN_LIMIT_EXCEEDED`) + `Message` tiếng Việt khi không đủ.
- **Căn cứ:** SDD SD-05 quy định 409 + lý do.
- **Contract/DTO:** `ApiErrorCodes`
- **Tác động FE:** Hiển thị `Message`; khóa nút xác nhận
- **Tác động BE:** Kiểm theo thứ tự cố định
- **Tác động kiểm thử:** Test từng mã

### D-05 — Quét ISBN tại quầy mượn  `Provisional`

- **Quyết định:** Prototype cho phép 'Barcode hoặc ISBN'. Quét barcode → `GET /api/books/lookup?barcode=`. Quét ISBN → `GET /api/books/lookup?isbn=&forCheckout=true&userCode=` trả `BookLookupResultDto.Copy` là bản sao server chọn (ưu tiên bản đã giữ cho độc giả; còn lại bản Available có `BookCopyId` nhỏ nhất, tình trạng Good/MinorDamage). Phiếu tạm vẫn giữ `BookCopyId`; không giữ chỗ trước.
- **Căn cứ:** Prototype có ví dụ ISBN hết sách ('Sách đã hết hoặc đang được người khác đặt giữ'). Mở rộng lookup sẵn có thay vì thêm endpoint.
- **Contract/DTO:** `BookLookupQuery` (+2 trường), `BookLookupResultDto`
- **Tác động FE:** Hai đường quét; hết sách → 409 `BOOK_UNAVAILABLE`
- **Tác động BE:** Chọn bản sao + xử lý tranh chấp ở POST /api/loans
- **Tác động kiểm thử:** Test đồng thời hai thủ thư cùng chọn bản cuối

### D-06 — Tác giả/thể loại  `Decided`

- **Quyết định:** Thêm/sửa sách gửi `AuthorName`, `CategoryName` (cắt khoảng trắng, so khớp không phân biệt hoa thường/dấu; chưa có thì tạo trong cùng transaction). Lọc danh mục dùng `CategoryId`. Không tạo màn/endpoint CRUD thể loại hay tác giả.
- **Căn cứ:** Prototype: tác giả nhập text, thể loại có '＋ Thêm thể loại mới…'; import Excel theo tên.
- **Contract/DTO:** `CreateBookRequest`, `UpdateBookRequest`, `BookSearchQuery`
- **Tác động FE:** Form như prototype
- **Tác động BE:** Find-or-create, chống trùng đồng thời
- **Tác động kiểm thử:** Test tạo trùng tên

### D-07 — Thống kê kho  `Provisional`

- **Quyết định:** `GET /api/books/inventory/stats` (Librarian) → `InventoryStatsDto`; tính trên toàn kho, không theo bộ lọc. **Đổi so với 2.0:** `DamagedOrLostCopies` tách thành `DamagedCopies` và `LostCopies`.
- **Căn cứ:** Prototype hiển thị 'Hỏng / Mất' là '3 / 1'. Lọc 'Tồn kho' của prototype (Sẵn sàng/Còn ít/Hết sách) = `BookSearchQuery.Status`. Số liệu theo từng sách không có trong prototype nên không thêm.
- **Contract/DTO:** `InventoryStatsDto` (breaking nhẹ so 2.0, chưa ai tiêu thụ)
- **Tác động FE:** Bốn thẻ thống kê
- **Tác động BE:** 1 truy vấn đếm
- **Tác động kiểm thử:** Test số liệu

### D-08 — Ảnh bìa, file mẫu, commit import, cột export  `Provisional`

- **Quyết định:** Ảnh bìa: `POST /api/books/{id}/cover` (multipart, trường `file`, JPG/PNG/WEBP ≤ 5 MB) → `BookDetailDto`; FE lưu sách trước rồi tải ảnh. File mẫu: `GET /api/books/import/template`. Commit import gửi lại các dòng hợp lệ (`BookImportCommitRequest`). Cột export: `BookExportColumns`.
- **Căn cứ:** BR-22, BR-23, prototype (`pk()`, nút 'Tải file mẫu', hộp thoại export).
- **Contract/DTO:** `BookImportCommitRequest`, `BookExportColumns` (mới); không có DTO cho multipart
- **Tác động FE:** Upload bằng `MultipartFormDataContent`
- **Tác động BE:** Lưu file trong thư mục cấu hình; trả `CoverImageUrl`
- **Tác động kiểm thử:** Test >5 MB, sai loại

### D-09 — Hồ sơ và mật khẩu  `Provisional`

- **Quyết định:** `UpdateProfileRequest` có `Email` tùy chọn (null = giữ nguyên; trùng → 409). Hộp thoại hồ sơ nhân viên trong prototype có 'Mật khẩu mới' không có mật khẩu cũ → FE cần thêm ô 'Mật khẩu hiện tại' và dùng `PUT /api/me/password` (không đổi mật khẩu qua hồ sơ).
- **Căn cứ:** UC-18 [E3]; bảo mật: đổi mật khẩu phải xác thực lại.
- **Contract/DTO:** `UpdateProfileRequest`, `ChangePasswordRequest`
- **Tác động FE:** Sửa modal hồ sơ nhân viên
- **Tác động BE:** —
- **Tác động kiểm thử:** Test 409 email, sai mật khẩu hiện tại

### D-10 — Động từ hủy đặt giữ  `Decided`

- **Quyết định:** Giữ `DELETE /api/reservations/{id}/cancel` như SDD (trả `ReservationDto` trạng thái `Cancelled`).
- **Căn cứ:** Khớp SDD/Test Spec; đổi động từ chỉ để đẹp thì không đáng.
- **Contract/DTO:** Không đổi
- **Tác động FE:** Gọi DELETE
- **Tác động BE:** Cài đúng động từ
- **Tác động kiểm thử:** Test

### D-11 — Mã HTTP khi OTP sai  `Decided`

- **Quyết định:** 400 + `Code=INVALID_OTP` + `FieldErrors.Otp` (sai/hết hạn/đã dùng). **Sửa tài liệu v2** (trước đó ghi 409).
- **Căn cứ:** OTP là dữ liệu nhập, không phải xung đột tài nguyên; UC-03 chỉ quy định thông báo.
- **Contract/DTO:** `ApiErrorCodes.InvalidOtp`
- **Tác động FE:** Hiển thị lỗi cạnh ô OTP
- **Tác động BE:** —
- **Tác động kiểm thử:** Test

### D-13 — Giờ mở cửa công khai  `Provisional`

- **Quyết định:** `GET /api/public/opening-hours` (không cần token) → `LibraryHoursDto` (07:30, 20:00, ISO 1–6). Chỉ hiển thị; không chặn thao tác (BR-37). FE so với đồng hồ địa phương để hiện 'Đang mở/đóng cửa'.
- **Căn cứ:** BR-37 và màn hình đăng nhập prototype cần dữ liệu trước khi có token; `GET /api/admin/config` chỉ Admin.
- **Contract/DTO:** `LibraryHoursDto` (mới)
- **Tác động FE:** Gọi khi mở màn hình đăng nhập; mock mặc định 07:30–20:00
- **Tác động BE:** Đọc `OpenTime/CloseTime` từ SystemConfigs; ngày mở là hằng BR-37
- **Tác động kiểm thử:** Test không cần token

### D-14 — Ngữ nghĩa KPI báo cáo  `Provisional`

- **Quyết định:** KPI tính theo kỳ chọn (`ReportRange`) và so với kỳ liền trước cùng độ dài; FE đổi nhãn 'tháng này' thành 'trong kỳ' khi kỳ ≠ 1 tháng. 'Phạm vi' của hộp thoại xuất báo cáo = `ReportRange` (mặc định kỳ đang chọn).
- **Căn cứ:** Prototype có bộ chọn kỳ nhưng nhãn cố định; hero Admin 'tăng 15,6% so với tháng trước' → `MonthlyTrend` phải gồm ít nhất 2 tháng gần nhất.
- **Contract/DTO:** `ReportSummaryDto`, `ReportExportQuery`, `AdminDashboardDto`
- **Tác động FE:** Tính % ở client
- **Tác động BE:** Tính hai kỳ
- **Tác động kiểm thử:** Test số liệu

### D-15 — Gửi email thử SMTP  `Provisional`

- **Quyết định:** `POST /api/admin/config/smtp-test` không body; gửi tới email của Admin đang đăng nhập bằng cấu hình **đã lưu**; thành công 200, lỗi 502 `SMTP_TEST_FAILED`.
- **Căn cứ:** Prototype có nút 'Gửi email thử'; người nhận không được quy định.
- **Contract/DTO:** `ApiErrorCodes.SmtpTestFailed`
- **Tác động FE:** Lưu cấu hình trước khi thử
- **Tác động BE:** Dùng MailKit
- **Tác động kiểm thử:** Test với SMTP giả

### D-16 — Lọc Audit Log  `Decided`

- **Quyết định:** Chỉ phân trang (`PagedQuery`), mới nhất trước; không bộ lọc.
- **Căn cứ:** Prototype tab Audit log là bảng đơn giản; FR-CFG-03 chỉ yêu cầu tra cứu.
- **Contract/DTO:** `AuditLogDto`
- **Tác động FE:** Bảng phân trang
- **Tác động BE:** Index theo `CreatedAt`
- **Tác động kiểm thử:** Test chỉ Admin

### D-17 — Mục tiêu điều hướng của thông báo  `Provisional`

- **Quyết định:** `NotificationDto.TargetScreen/TargetTab/TargetRefId` dùng giá trị trong `NotificationTargets` (lấy từ `go:[màn,id,tab]` của prototype). Số chưa đọc trả kèm danh sách (`NotificationListDto`).
- **Căn cứ:** BR-25, prototype.
- **Contract/DTO:** `NotificationDto` (+`TargetTab`), `NotificationTargets`
- **Tác động FE:** Điều hướng khi mở thông báo
- **Tác động BE:** Ghi đúng giá trị khi tạo thông báo
- **Tác động kiểm thử:** Test

### D-18 — Nền tảng Web hay WPF  `Provisional`

- **Quyết định:** Hợp đồng không phụ thuộc client. Triển khai hiện tại: WPF (theo yêu cầu dự án). Cần sửa Vision/Test Plan ghi 'Web'. **Xác nhận của chủ dự án (04/12/2026): chưa có client Web**; SRS (`02-yeu-cau-kinh-doanh.md`, ghi chú D-01) cũng đã loại phiên bản web khỏi bản 1.0.
- **Căn cứ:** Vision/List of Requirements nói trình duyệt, yêu cầu dự án nói WPF.
- **Contract/DTO:** Không đổi
- **Tác động FE:** —
- **Tác động BE:** —
- **Tác động kiểm thử:** Cập nhật Test Plan

### D-19 — Quy ước thời gian  `Decided`

- **Quyết định:** Mọi `DateTimeOffset` do API trả là UTC (offset `+00:00`); FE đổi sang giờ địa phương để hiển thị. Hạn trả/hết hạn tính theo thời điểm tuyệt đối; 'số ngày trễ' tính theo ngày lịch giờ Việt Nam (UTC+7).
- **Căn cứ:** BR-17: ngày lịch.
- **Contract/DTO:** Không đổi
- **Tác động FE:** Chuyển múi giờ khi hiển thị
- **Tác động BE:** Lưu `timestamptz`; tính ngày lịch theo UTC+7
- **Tác động kiểm thử:** Test ranh giới nửa đêm

### D-20 — Thứ tự phase  `Decided`

- **Quyết định:** Phase 1: Auth, Users, Books/Categories/Copies, Loans, Reservations, Fines (+ đọc config). Phase 2: Wishlist, Reviews, Notifications, Dashboard, Report summary, job nền. Phase 3: ghi config/SMTP, Audit Log (xem), Import/Export, Report export, giờ mở cửa. Ghi Audit Log từ Phase 1.
- **Căn cứ:** Đối chiếu Test Plan; Vision cho phép rút gọn báo cáo nâng cao, import/export.
- **Contract/DTO:** Không đổi
- **Tác động FE:** Dùng mock đến khi endpoint đạt tiêu chí
- **Tác động BE:** Theo phase
- **Tác động kiểm thử:** —

### D-21 — Lịch sử mượn gần đây của một đầu sách  `Provisional`

- **Quyết định:** `GET /api/books/{id}/loans` (Librarian, `PagedQuery`) → `PagedResult<LoanDto>`.
- **Căn cứ:** Prototype: chi tiết sách cho thủ thư có bảng 'Lịch sử mượn gần đây' (Độc giả, Mượn, Hạn trả, Trạng thái); không có endpoint trong SDD.
- **Contract/DTO:** Dùng lại `LoanDto`, `PagedQuery`
- **Tác động FE:** Hiển thị bảng khi vai trò ≠ Reader
- **Tác động BE:** 1 truy vấn
- **Tác động kiểm thử:** Test quyền

### D-22 — Trạng thái yêu thích và quyền đánh giá  `Decided`

- **Quyết định:** `BookDetailDto.IsWishlisted` và `CanReview` (bool?, chỉ có với Reader).
- **Căn cứ:** Prototype: trái tim ở chi tiết sách và ô nhận xét bị khóa 'Bạn chưa mượn và trả sách này' (BR-10).
- **Contract/DTO:** `BookDetailDto`
- **Tác động FE:** Dùng cờ, không tự suy
- **Tác động BE:** Tính cờ ở GET /api/books/{id}
- **Tác động kiểm thử:** Test

### D-23 — 'Đối tượng' độc giả (Sinh viên · Khoa CNTT)  `Provisional`

- **Quyết định:** Không đưa vào contract; FE hiển thị họ tên và mã thẻ. Cần bổ sung SDD (cột trong Users) nếu muốn hiển thị.
- **Căn cứ:** Prototype hiển thị nhưng SDD §3.3 không có cột tương ứng.
- **Contract/DTO:** Không đổi
- **Tác động FE:** Ẩn dòng 'Sinh viên · Khoa' khi nối API
- **Tác động BE:** —
- **Tác động kiểm thử:** —

### D-24 — Thông báo/luồng chỉ có trong prototype  `Not applicable`

- **Quyết định:** Không triển khai 'Yêu cầu đổi vai trò chờ phê duyệt' (BR-34: Admin đổi trực tiếp) và 'Sách bạn quan tâm có bản mới' (không có BR). Thông báo BE tạo chỉ gồm sự kiện có trong BR-11/BR-25/FR-NTF-03/BR-28/UC-20.
- **Căn cứ:** Không có yêu cầu chính thức.
- **Contract/DTO:** Không đổi
- **Tác động FE:** Mock có thể giữ mẫu
- **Tác động BE:** Không tạo
- **Tác động kiểm thử:** —

### D-25 — Sinh barcode và nhập Excel  `Provisional`

- **Quyết định:** Barcode liên tiếp = tăng cụm chữ số cuối của `StartBarcode`, giữ độ dài (LB-000123 → LB-000124); không có cụm chữ số → 400 `FieldErrors.StartBarcode`. Import: cột tùy chọn 'Mã vạch bắt đầu' (`BookImportRowDto.StartBarcode`); thiếu thì server sinh tiếp sau mã lớn nhất tiền tố `LB-`.
- **Căn cứ:** BR-19 chỉ cho ví dụ; BR-23 không có cột mã vạch.
- **Contract/DTO:** `BookImportRowDto.StartBarcode`
- **Tác động FE:** —
- **Tác động BE:** Sinh trong transaction để chống trùng
- **Tác động kiểm thử:** Test trùng barcode đồng thời

### D-26 — Phạm vi thay đổi 2.0 → 2.1  `Decided`

- **Quyết định:** Đổi tên duy nhất: `InventoryStatsDto.DamagedOrLostCopies` → `DamagedCopies` + `LostCopies`. Phần còn lại là bổ sung.
- **Căn cứ:** Chưa có FE/BE nào tiêu thụ 2.0.
- **Contract/DTO:** Xem changelog
- **Tác động FE:** —
- **Tác động BE:** —
- **Tác động kiểm thử:** —

### D-28 — Kiểu id ở từng ranh giới  `Decided`

- **Quyết định:** `long` trong DB/entity, `int` trong Contracts và record nghiệp vụ, `string` trong UI. `IdConversion.ToContract(long)` ném `OverflowException` nếu ngoài `int`; `ToDb(int)` mở rộng. Không chỗ nào khác được tự đổi kiểu id.
- **Căn cứ:** Schema chuẩn dùng BIGINT; Contracts v2.1.0 đã chốt `int`; UI prototype dùng id chuỗi.
- **Contract/DTO:** Không đổi
- **Tác động FE:** `ApiIds` đổi `int` ↔ `string` ở adapter `ApiXxxService`
- **Tác động BE:** Repository EF phải dùng `IdConversion` khi ánh xạ entity → record
- **Tác động kiểm thử:** `IdConversionTests` (biên `int.MaxValue`, vượt khoảng)

### D-29 — Gửi email qua outbox  `Decided`

- **Quyết định:** Bảng `email_outbox` (schema + migration `AddEmailOutbox`). Service chỉ ghi dòng `Pending` trong transaction nghiệp vụ; worker (chưa viết) gửi, đánh dấu `Sent`/`Failed`, thử lại theo `next_attempt_at`. `dedupe_key` duy nhất có điều kiện chống gửi trùng khi job chạy lại. Ràng buộc CHECK: `Sent` bắt buộc có `sent_at`; `Pending` bắt buộc còn `body`.
- **Căn cứ:** Gửi SMTP trong transaction làm giữ khóa hàng lâu (BR-38) và mất email nếu rollback; gửi sau commit thì mất email nếu tiến trình chết.
- **Contract/DTO:** Không có API
- **Tác động FE:** —
- **Tác động BE:** Worker gửi đã có ở BE-009 (`EmailOutboxWorker` + `EmailOutboxDispatcher`, khóa từng dòng `FOR UPDATE SKIP LOCKED`, thử lại 1/5/15/60 phút, tối đa 5 lần); xóa `body` sau khi gửi. `OutboxEmailSender` là `IEmailSender` mặc định. *(Bản trước ghi worker thuộc BE-309; backlog giao cho BE-009 nên đã làm ở BE-009.)*
- **Tác động kiểm thử:** 7 test `BE_009_*` trên PostgreSQL thật + 5 ca trong `sqlite_logic_simulation.py`; luồng gửi: `EmailOutboxDispatcherTests` (PostgreSQL + Mailpit, gồm hai dispatcher chạy song song)

### D-30 — Bản ghi và đơn vị công việc dùng chung  `Decided`

- **Quyết định:** Xem bảng tổng hợp. `IUnitOfWork` có `InTransactionAsync` và `SaveChangesAsync`; hai repository kế thừa nó thay vì tự khai báo lại.
- **Căn cứ:** Loans phụ thuộc kiểu của Reservations (`BookStock`, `IBusinessParametersProvider`) tạo phụ thuộc ngầm; mượn từ đơn đặt giữ cần một transaction duy nhất cho cả hai.
- **Contract/DTO:** Không đổi
- **Tác động FE:** —
- **Tác động BE:** Module mới dùng `Persistence`/`Domain`, không tham chiếu module khác
- **Tác động kiểm thử:** `ArchitectureTests` (reflection)

### D-31 — Giới hạn tần suất và proxy  `Provisional`

- **Quyết định:** Xem bảng tổng hợp. Thứ tự middleware: xử lý lỗi → `UseForwardedHeaders` → `UseRateLimiter` → xác thực, nên request bị chặn không tốn truy vấn DB của hook D-27. Khóa theo IP kết nối; sau reverse proxy mà không bật `ForwardedHeaders` thì mọi người dùng chung một bộ đếm của proxy.
- **Căn cứ:** BR-28 khóa tài khoản sau 5 lần sai nhưng kẻ tấn công có thể dò nhiều tài khoản mỗi tài khoản vài lần, và OTP 6 chữ số (BR-31) dễ bị đoán nếu không giới hạn.
- **Contract/DTO:** 429 không có `ApiError.Code` (không thêm mã mới vào `ApiErrorCodes` nên không đổi Contracts); client xử lý theo HTTP 429 và `Retry-After`
- **Tác động FE:** Xử lý lỗi dùng chung cần hiển thị thông báo cho 429 (hiện chưa có)
- **Tác động BE:** Endpoint công khai mới phải gắn policy; chưa có endpoint nào ở trạng thái này nên policy mới được kiểm bằng endpoint thử
- **Tác động kiểm thử:** `RateLimitingTests` (13 test)

### D-32 — Job nền và tham số nghiệp vụ  `Decided`

- **Quyết định:** Xem bảng tổng hợp. Chạy nhiều instance API cùng lúc sẽ làm job chạy trùng; cần khóa phân tán (ví dụ `pg_advisory_lock`) **trước** khi nâng số instance. Job hiện đã idempotent nhờ khóa hàng, nên chạy trùng không sai dữ liệu nhưng tốn tài nguyên và có thể gửi thông báo lặp (đã có `dedupe_key`).
- **Căn cứ:** Bản 1.0 chỉ cho một thư viện đơn lẻ (SRS §2); Redis chỉ là tùy chọn ở SRS §3.
- **Contract/DTO:** Không đổi
- **Tác động FE:** —
- **Tác động BE:** `Dockerfile` và hướng dẫn triển khai ghi rõ một instance
- **Tác động kiểm thử:** —

### D-33 — Phương thức đọc của dịch vụ UI  `Decided`

- **Quyết định:** Xem bảng tổng hợp. `ServiceFailureException` + `ServiceResult<T>.ValueOrThrow()` (trong `Models/ServiceResult.cs`); `AsyncPageViewModelBase` hiện thông báo của dịch vụ nguyên văn khi gặp `ServiceFailureException`.
- **Căn cứ:** Trả danh sách rỗng khi lỗi làm UI hiện "không có dữ liệu", hoặc coi lỗi kiểm tra thẻ là "không đủ điều kiện" (BR-29), gây quyết định sai ở quầy.
- **Contract/DTO:** Không đổi (chỉ interface phía WPF)
- **Tác động FE:** 9 + 4 + 3 + 3 + 2 + 1 + 1 + 2 phương thức đọc đổi chữ ký; `INotificationService.GetNotifications` vẫn đồng bộ, không có nguồn API (D-17)
- **Tác động BE:** —
- **Tác động kiểm thử:** `ReadFailureTests` (22 kiểm tra) bằng proxy giả lỗi; đã thử đột biến để chắc test bắt được

### D-34 — Đăng nhập vào tài khoản đang bị khóa  `Provisional`

- **Quyết định:** Xem bảng tổng hợp. `LoginService` khóa hàng `users` (`SELECT … FOR UPDATE`), kiểm mật khẩu bằng BCrypt, rồi mới xét `Status`. Tài khoản `Locked` không bị tăng `failed_login_count`.
- **Căn cứ:** Sơ đồ tuần tự UC-01 (`d10_seq_login`) trả 403 ngay khi tài khoản Locked, trước khi kiểm mật khẩu: ai biết email/mã của người khác cũng dò được tài khoản đó đang bị khóa. UC-01 [E3] và BR-29 chỉ yêu cầu chủ tài khoản nhận thông báo khóa, điều vẫn đúng khi họ nhập đúng mật khẩu. Giới hạn tần suất (D-31) vẫn chặn việc dò mật khẩu. Hằng số 5 theo SRS 4.4 ("hằng số"); khóa `MaxFailedLoginAttempts` trong seed hiện không được đọc.
- **Contract/DTO:** Không đổi (vẫn 401 `INVALID_CREDENTIALS` và 403 `ACCOUNT_LOCKED` như CONTRACT_MAPPING #1)
- **Tác động FE:** Không đổi. Người dùng nhập sai mật khẩu vào tài khoản đang bị khóa sẽ thấy thông báo sai thông tin thay vì thông báo khóa
- **Tác động BE:** BE-101; `BE-103` (đổi mật khẩu) và OTP (BE-104) không được tạo ra đường dò trạng thái khóa tương tự
- **Tác động kiểm thử:** `LoginEndpointTests` (`BR_29_*`, `BR_28_BR_38_*`) trên PostgreSQL thật

### D-35 — Đổi mật khẩu, hồ sơ và Admin demo  `Provisional`

- **Quyết định:** Xem bảng tổng hợp. (1) `PUT /me/password` kiểm validate 400 trước khi kiểm mật khẩu hiện tại (400 không bao giờ là cách dò mật khẩu); sai mật khẩu hiện tại là 409, Audit `PasswordChangeFailed` vẫn được lưu dù request trả lỗi, `Details` không chứa mật khẩu. Hàng `users` bị khóa (`SELECT … FOR UPDATE`) khi kiểm và đổi, nên hai request đổi mật khẩu đồng thời với cùng mật khẩu hiện tại chỉ một request thành công. (2) Số điện thoại: bỏ khoảng trắng, 9–15 chữ số (WPF hiện chặn 9–12; Contracts cho tối đa 15; SRS không có định dạng riêng); rỗng = xóa số. (3) `UpdateProfileRequest.Email`: `null` = giữ nguyên, chuỗi trắng là 400; lưu chữ thường (BR-26); trùng email của tài khoản khác (không phân biệt hoa thường) → 409 `DUPLICATE_EMAIL`, kể cả khi hai người cùng đổi sang một email (ràng buộc `uq_users_email` bắt được). (4) `database/dev-seed` tạo Admin demo `AD0001` bằng `ON CONFLICT DO NOTHING`; nếu API đã bootstrap Admin thật trước đó, Admin demo bị bỏ qua và ngược lại bootstrap bỏ qua khi đã có Admin.
- **Căn cứ:** D-34 (`BE-103` không được tạo đường dò trạng thái khóa): đổi mật khẩu cần token hợp lệ nên không lộ gì về tài khoản khác; không tăng bộ đếm đăng nhập vì BR-28 chỉ nói "đăng nhập sai" và để chủ tài khoản gõ nhầm ô "mật khẩu hiện tại" không bị khóa.
- **Rủi ro còn mở:** token bị đánh cắp có thể dò mật khẩu hiện tại qua endpoint này mà không bị khóa hay giới hạn tần suất (chỉ có Audit "Đổi mật khẩu thất bại" để phát hiện). Cân nhắc giới hạn tần suất theo người dùng hoặc đếm lần sai (cần chủ dự án xác nhận vì chạm BR-28). JWT đã cấp vẫn hợp lệ sau khi đổi mật khẩu (không có thu hồi token).
- **Contract/DTO:** Không đổi
- **Tác động FE:** `ApiUserService` chỉ cho sửa hồ sơ của chính người đang đăng nhập; thông báo "khác mật khẩu cũ" cố ý không chứa cụm "hiện tại" để `AccountViewModel` đặt lỗi đúng ô
- **Tác động BE:** BE-103, BE-007
- **Tác động kiểm thử:** `MeEndpointTests`, `DevSeedTests` trên PostgreSQL thật

### D-36 — Giới hạn số bản sao mỗi lần nhập sách  `Provisional`

- **Quyết định:** `POST /books`: `CopyCount` phải từ 1 đến **1000** (`BarcodeSequence.MaxCount`); ngoài khoảng → 400 `FieldErrors.CopyCount` ("Số bản nhập phải từ 1 đến 1000."). `BarcodeSequence.TryGenerate` cũng tự chặn, để không có đường gọi nào cấp phát mảng theo số do client gửi.
- **Căn cứ:** Contracts chỉ có `[Range(1, int.MaxValue)]` nên `CopyCount = 2_000_000_000` làm `new string[count]` ném `OutOfMemoryException` → 500. SRS/BR không nêu mức trần; 1000 là mặc định an toàn (một đợt nhập thực tế thấp hơn nhiều), chủ dự án có thể đổi hằng số.
- **Contract/DTO:** Không đổi (mức trần chỉ kiểm ở server, chưa đưa vào `ValidationLimits`; nếu muốn UI chặn sớm thì cần bump Contracts và ghi `CONTRACT_CHANGELOG.md`)
- **Tác động FE:** `MockBookService` vẫn chỉ chặn `< 1`; `ApiBookService` nhận 400 `FieldErrors.CopyCount` như các lỗi khác
- **Tác động BE:** BE-203
- **Tác động kiểm thử:** `BarcodeSequenceTests`, `CatalogEndpointsTests` (`BE_203_BR_19_D_36_*`)

## Mâu thuẫn tài liệu còn tồn tại (đã chọn mặc định, chưa "sửa" tài liệu gốc)

| Chủ đề | Nguồn A | Nguồn B | Mặc định đang dùng |
|---|---|---|---|
| CSDL | Vision, SRS, SDD: PostgreSQL | Test Plan, Midterm Report: SQL Server | PostgreSQL (D-A1) |
| Nền tảng | Vision, List of Requirements: Web | Yêu cầu dự án: WPF | WPF (D-18) |
| Framework | SDD: ASP.NET Core 8 / EF Core 8 | .NET 8 và 9 hết hỗ trợ 10/11/2026 | API net10.0, Contracts net8.0 (D-A2) |
| Thao tác UC-10/11 | SRS gốc: Librarian, Admin | BR-32: chỉ Librarian | Chỉ Librarian (theo SDD §4) |
| Thông báo mẫu trong prototype | Prototype: 'đổi vai trò chờ duyệt', 'có bản mới' | SRS/BR: không có | Không triển khai (D-24) |
| Redis cache | SRS §3: Redis tùy chọn, không bắt buộc ở 1.0; SE104 audit: không tái sử dụng | NFR-02: "cache Redis cho báo cáo" | Không dùng Redis ở 1.0 (D-32) |
| Tìm kiếm không dấu | SRS §8.7 và NFR-02: cột `search_text` sinh từ `unaccent(lower(…))` có GIN index | Schema đã có cột `search_text` nhưng chưa có extension, chỉ mục hay cách cập nhật cột | Hoãn đến BE-201: chưa đủ thông tin để chọn `pg_trgm` hay `tsvector`, và ai điền cột (trigger hay service) |
| Đăng nhập vào tài khoản Locked | SRS sơ đồ `d10_seq_login`: trả 403 ngay, không kiểm mật khẩu | UC-01 [E3]/BR-29 chỉ yêu cầu chủ tài khoản thấy thông báo khóa; lộ trạng thái khóa cho người chưa biết mật khẩu | Kiểm mật khẩu trước, rồi mới trả 403 (D-34) |
