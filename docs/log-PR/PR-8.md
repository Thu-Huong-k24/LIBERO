# PR-8 — [Sửa review BE-302/FE-001 + nền kiến trúc] Outbox, đơn vị công việc chung, rate limiting, `ServiceResult` ở WPF

Nhánh: `fix/review-be302-fe001` → `master` (đã merge, commit `e8b973a`)

Phụ thuộc: PR-6 (BE-003/005, FE-001), PR-7 (BE-302 phần logic). Diff so với `fa15225`: 92 file, +3349/−257 (42 file `src/LIBERO`, 23 `src/LIBERO.Api`, 12 `tests/LIBERO.Api.Tests`, 8 `tests/LIBERO.LogicTests`, 2 `docs/api-contracts`). Log này viết sau khi merge, dựa trên báo cáo lúc làm và số liệu `git diff`.

Căn cứ: BR-11, BR-28, BR-31, BR-34, BR-38, BR-39, NFR-10, NFR-13; D-17, D-A7; các quyết định mới D-28…D-33 trong `ARCHITECTURE_DECISIONS.md`.

## Nguồn của PR
Hai đợt việc:
1. **Sửa 8 phát hiện của review** `e489a36..8734208` (mức High/Medium/Low), mỗi phát hiện đọc lại mã trước khi sửa; một phát hiện (ném `NotSupportedException` ở `ApiClient`) không tái hiện được nên chỉ ghi lại hành vi bằng test.
2. **Đánh giá thiết kế hệ thống** rồi sửa theo chủ dự án: outbox email, ranh giới kiểu id, bản ghi và đơn vị công việc dùng chung, rate limiting, `ServiceResult` cho phương thức đọc ở WPF, và các mục mức Low (Dockerfile, backup, tài liệu triển khai).

## Đã làm

### Sửa review
- `Loans/LoanService`: bản `Reserved` chỉ coi là dùng được khi đơn đang mở hợp lệ; đọc đồng hồ **sau** khi khóa xong (giờ trước khóa có thể cũ khi chờ khóa lâu).
- `Reservations/ReservationService`: cùng sửa đồng hồ; `ExpireDueAsync` phân trang theo keyset (`afterReservationId`) thay vì quét lặp một lô đầu, trả `BatchOutcome(Found, Expired, LastReservationId)`.
- `Middleware/ExceptionHandlingMiddleware`: danh sách header thân/cache bị bỏ khi chuyển sang `ApiError` (không mang `Content-Disposition`, `Cache-Control`… của phản hồi tải tệp đang dở).
- `src/LIBERO/Services/Api`: `ApiClient` bắt `IOException`/`NotSupportedException`; `SessionTokenBinding` xóa token mỗi khi phiên chuyển sang chưa đăng nhập; `ServiceSelector` nhận cờ qua tham số `flags`.

### Nền kiến trúc (`src/LIBERO.Api`)
- **Outbox email (D-29):** bảng `email_outbox` (Pending/Sent/Failed, `dedupe_key` duy nhất có điều kiện, `next_attempt_at`), schema SQL, entity, migration `AddEmailOutbox`. Worker gửi chưa viết.
- **Bản ghi và đơn vị công việc dùng chung (D-30):** `Persistence/` có `ReaderRecord`, `BookRecord`, `CopyRecord`, `ReservationRecord`, `BookStock`, `IUnitOfWork`, `IdConversion`; `Domain/IBusinessParametersProvider`. `IReservationRepository` và `ILoanRepository` cùng kế thừa `IUnitOfWork`.
- **Ranh giới kiểu id (D-28):** DB `long`, Contracts `int`, UI `string`; `IdConversion.ToContract` ném `OverflowException` khi ngoài khoảng `int`.
- **Rate limiting và forwarded headers (D-31):** policy `public-auth` (10 request/60 giây/IP, cấu hình `RateLimiting:PublicAuth`), 429 `ApiError` kèm `Retry-After`; `ForwardedHeaders` tắt mặc định, bật phải khai proxy. Cấu hình đọc qua `IOptions` (lười) để cấu hình ghi đè của host có hiệu lực.
- **Triển khai:** `Dockerfile` (alpine, user không phải root, `HEALTHCHECK /health`), `.dockerignore`, `tools/backup/backup-db.sh` (`pg_dump`, kiểm tra dump đọc được, giữ 7 bản), `.gitattributes` ghim LF cho `*.sh`/`Dockerfile`.

### WPF (`src/LIBERO`)
- **D-33:** 25 phương thức đọc trong 8 interface (Book, Loan, Reservation, User, Report, SystemSettings, AuditLog, Favorite) trả `ServiceResult<T>`; không tìm thấy là thành công với `Value = null`, lỗi tải là `Success = false`. `ServiceFailureException` + `ValueOrThrow()` cho trang kế thừa `AsyncPageViewModelBase` (vào trạng thái lỗi có Thử lại, thông báo của dịch vụ hiện nguyên văn). Lệnh và hộp thoại tự kiểm `Success` (lệnh ném lỗi sẽ sập app): `BorrowDesk` (lỗi kiểm tra thẻ không bị coi là "không đủ điều kiện"), `AddEditBook`, `SystemConfig`, `ManageBooks` (xuất), `BookCopies`, `Shell`.

### Tài liệu
- `ARCHITECTURE_DECISIONS.md`: D-28…D-33, ghi chú D-18 (chưa có client Web), hai dòng mâu thuẫn mới (Redis, tìm kiếm không dấu).
- `CONTRACT_MAPPING.md`: ghi chú 429 không có `Code`.
- `src/LIBERO.Api/README.md`, `src/LIBERO/Services/Api/README.md`.

## Test
| Lệnh | Kết quả |
|---|---|
| `dotnet test tests/LIBERO.Api.Tests` | 485 pass / 0 fail |
| `dotnet run --project tests/LogicHarness` | 591 pass / 0 fail |
| `python database/tests/sqlite_logic_simulation.py` | 117/117 |
| `dotnet build` Contracts, Api (`-warnaserror`), `src/LIBERO`, `LIBERO.sln` | 0 warning, 0 error |

Test mới: `RateLimitingTests` (13), `ReadFailureTests` (22, giả lỗi bằng `DispatchProxy`), `ArchitectureTests`, `IdConversionTests`, 7 test `BE_009_*` cho outbox, cùng các test cho từng phát hiện của review. Đã thử phá có chủ đích (đột biến) cho các test của `ServiceResult` ở WPF; 5 kiểm tra đỏ đúng chỗ, đã khôi phục.
Đã kiểm tay: image Docker build được, container chạy, `/health` 200, HEALTHCHECK healthy, tiến trình không chạy root; script backup trên PostgreSQL tạm (xoay vòng, dump lỗi không xóa bản cũ, khôi phục ra đủ dữ liệu).

## Nối UI
Không có endpoint mới và chưa có `ApiXxxService` nào cho nhóm này. Phần `ServiceResult<T>` đổi interface UI để adapter sau này trả lỗi đúng; XAML không đổi (trang dùng lại banner lỗi và nút Thử lại có sẵn). **Chưa chạy WPF.**

## Chưa kiểm chứng
- Chưa chạy WPF, chưa nhìn trạng thái lỗi bằng mắt.
- Policy rate limiting mới kiểm bằng endpoint thử, vì chưa có endpoint đăng nhập/OTP thật; WPF chưa có thông báo riêng cho 429.
- `pg_constraint_tests.sql` chưa cập nhật và chưa chạy cho bảng outbox; `static_consistency_check.py` hỏng từ trước, không đụng.
- Backup chưa có lịch chạy thật; chuyển HTTP → HTTPS và `restart: always` chưa làm; job nền chưa có khóa phân tán nên chỉ chạy một instance.
- Chưa có repository EF nên chưa có bộ test hợp đồng chạy cho cả bản giả lẫn bản EF.
- DB dev `libero-postgres` đang cũ (15 bảng, thiếu `email_outbox`, không có dữ liệu); cần `docker compose down -v` để dựng lại, chưa chạy.

## Ảnh hưởng
- **Contracts:** không đổi (429 không có `Code`).
- **DB:** thêm bảng `email_outbox` (script SQL và migration).
- **Lưu ý:** số hiệu D-28…D-33 trong `ARCHITECTURE_DECISIONS.md` trùng số với D-30/D-31 trong `BUSINESS_DECISIONS.md` (hai tài liệu có chuỗi số riêng); comment `D-30` trong schema và `Catalog.cs` trỏ về tài liệu nào chưa rõ.
