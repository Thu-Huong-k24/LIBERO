# PR-5 — [BE-002] DbContext, entity 15 bảng, migration đầu, helper khóa hàng, kiểm schema EF khớp script SQL

Nhánh: `feat/BE-002-dbcontext` → `master`

Phụ thuộc: BE-001 (PR-2), BE-004/BE-003 (PR-3), BE-310 (PR-4). Nhánh này rẽ ra từ `feat/BE-310-domain-logic`. Theo `master` cục bộ (đang ở `09eb715`, cũng là merge-base), các PR trước chưa merge, nên diff so với `master` gồm cả phần của chúng. Phần riêng của PR này là commit `d1fc26e`.

Căn cứ: DR, BR-26, BR-28, BR-31, BR-35, BR-36, BR-38, BR-39, BR-40, BR-04, BR-13, BR-15, BR-18; D-A1, D-A2, D-06, D-19; rủi ro #5 (schema SQL và migration EF có thể lệch) trong `docs/BACKEND_PRODUCT_BACKLOG.md`.

## Đã làm

### Entity và cấu hình EF (`src/LIBERO.Api/Data/`)
- 15 entity khớp từng cột của `database/scripts/0001_init_schema.sql`: `User`, `PasswordResetOtp`, `AuditLog`, `SystemConfig`, `Category`, `Author`, `Book`, `BookAuthor`, `BookCopy`, `Reservation`, `Loan`, `Fine`, `Review`, `Wishlist`, `Notification`.
- Khóa BIGINT ↔ `long` (Contracts dùng `int`, adapter sau này đổi kiểu có kiểm tràn). Enum của Contracts lưu dạng chuỗi đúng giá trị CHECK trong SQL. Thời gian là `DateTimeOffset` UTC (`timestamptz`, D-19).
- Cấu hình mỗi bảng ở `Data/Configurations/` khai báo tường minh tên khóa chính/ngoại, CHECK, index một phần, thứ tự DESC, default và sequence `reservation_code_seq`/`loan_code_seq`. Tên cột snake_case do `LiberoDbContext` đổi tự động.
- Bỏ `ForeignKeyIndexConvention` để EF không tự thêm index mà script không có.
- `DefaultSql(...)`: giữ default trong DDL nhưng luôn ghi giá trị của entity. Tránh lỗi EF coi `false` hoặc enum đầu tiên là "chưa gán" rồi để DB điền `TRUE`.
- `AddLiberoDatabase` đọc `ConnectionStrings:Default` lười (thiếu thì chỉ báo lỗi khi dùng DB, không chặn khởi động). Không bật `EnableRetryOnFailure` vì không dùng được với transaction do mã gọi mở (BR-38).
- Cờ `Database:Initialization` = `None` (mặc định) hoặc `Migrate`, nối vào `Program.cs`. `DesignTimeDbContextFactory` cho `dotnet ef`, không chứa secret thật.

### Migration `InitialSchema` (`Data/Migrations/`)
- Sinh bằng `dotnet ef`, rồi bổ sung bằng SQL thô những thứ EF không mô hình hóa được:
  - index biểu thức `uq_categories_name_lower` (D-06) và `ix_books_title_lower`;
  - khóa ngoại composite `fk_loans_reservation_match` (BR-13), vì nó tham chiếu cột nullable `reservations.book_copy_id`;
  - hàm và trigger `audit_logs` chỉ-thêm (BR-36).
- `Down` đảo ngược đầy đủ, bỏ khóa ngoại của `loans` trước khi bỏ `reservations`.
- Cài `dotnet-ef` 10.0.15 bằng `dotnet-tools.json` ở thư mục gốc (`dotnet tool restore`).

### Helper khóa hàng (`Data/RowLockExtensions.cs`, BR-38, BR-39)
- `LockBookCopiesAsync`, `LockCopiesOfBookAsync`, `LockBooksAsync`, `LockReservationAsync`, `LockLoanAsync` chạy `SELECT … FOR UPDATE`. Id luôn sắp tăng dần và `ORDER BY` cùng khóa. Thứ tự toàn hệ thống: bản sao → đơn/phiếu → đầu sách.
- Gọi ngoài transaction thì ném `InvalidOperationException`, vì khóa sẽ nhả ngay khi câu lệnh kết thúc.
- Thực thể đã được EF theo dõi được nạp lại sau khi khóa, nên thấy giá trị mới nhất mà giao dịch khác vừa commit. Hệ quả: phải khóa trước khi sửa.

### Tài liệu
- `src/LIBERO.Api/README.md`: thêm mục "Cơ sở dữ liệu và EF Core (BE-002)" (cấu hình, phần EF không mô hình hóa được, lệnh migration, test cần Docker).
- `CLAUDE.md` và `docs/BACKEND_PRODUCT_BACKLOG.md` nằm chung commit này: quy tắc "mỗi module chỉ xong khi đã nối UI" (`ApiXxxService`, cờ nhóm, test adapter ở `LogicHarness`, dòng "Nối UI" trong mẫu báo cáo) và phân bổ story `FE-xxx` theo ngày/mốc. Không thuộc phạm vi BE-002, người review có thể xem riêng.

## Test
Có 43 test mới (tổng 345 trong `tests/LIBERO.Api.Tests`). Chạy trên PostgreSQL thật bằng Testcontainers (`postgres:16-alpine`, cùng bản với `docker-compose.yml`), **cần Docker đang chạy**.

- `Data/SchemaParityTests` (4):
  - tạo hai DB trống, một từ script SQL, một từ migration, rồi so catalog PostgreSQL: cột (kiểu, null, default, identity), khóa chính/ngoại, CHECK, index, sequence, trigger, hàm. Lệch là fail và nêu phía nào thiếu gì;
  - mô hình EF không lệch snapshot migration (`HasPendingModelChanges`);
  - migrate lặp lại không lỗi;
  - `Down` xóa sạch rồi `Up` lại được.
- `Data/DataModelTests` (24):
  - enum lưu chuỗi; `false` không bị default `TRUE` đè; mã `RS-1001`/`RS-1002` và `TX-…` do DB sinh; thời gian UTC (offset khác 0 bị Npgsql từ chối); jsonb và inet;
  - ràng buộc chặn dữ liệu sai, kiểm đúng SQLSTATE và tên ràng buộc: BR-40 (tồn không vượt tổng, không âm, mỗi phiếu một khoản phạt mỗi loại), BR-26 (email chữ thường, duy nhất), BR-28 (khóa tài khoản cần lý do và thời điểm), D-06 (thể loại trùng tên không phân biệt hoa thường), BR-18 (bản sao Damaged/Lost phải Withdrawn), BR-39 (một bản sao một đơn đang mở), BR-15 (một đơn đang mở mỗi độc giả mỗi đầu sách, hủy rồi đặt lại được), BR-04 (bản sao giữ phải thuộc đúng đầu sách, đơn đang mở phải giữ bản sao), BR-38 (một bản sao một phiếu đang mở), BR-13 (phiếu từ đơn phải cùng độc giả và bản sao), BR-36 (audit chỉ-thêm), BR-35 (tham số nghiệp vụ là số dương), BR-31 (một OTP chưa dùng mỗi người), người dùng đã có lịch sử không xóa được.
- `Data/RowLockTests` (10):
  - ngoài transaction thì ném lỗi; trả về tăng dần dù yêu cầu lộn xộn hoặc trùng; bỏ qua id không tồn tại; chỉ khóa bản sao của đúng đầu sách;
  - giao dịch thứ hai bị chặn tới khi giao dịch đầu commit rồi thấy trạng thái đã commit;
  - nạp lại thực thể đang theo dõi bị cũ;
  - **ca đối chứng:** khóa thô hai bên ngược thứ tự thì PostgreSQL báo `40P01` deadlock;
  - ba worker × 25 vòng xin cùng 5 bản sao theo thứ tự xuôi, ngược, ngẫu nhiên không bao giờ deadlock.
- `Data/DatabaseInitializationTests` (5): `Migrate` áp migration lên DB trống; `None`/để trống không đụng DB; thiếu chuỗi kết nối không lỗi lúc khởi động mà lỗi rõ khi dùng DB; `Migrate` mà thiếu chuỗi kết nối báo lỗi rõ.

| Lệnh | Kết quả |
|---|---|
| `dotnet test tests/LIBERO.Api.Tests -c Release -warnaserror` | 345 pass / 0 fail |
| `dotnet build` `src/LIBERO.Contracts`, `src/LIBERO.Api` (Release, `-warnaserror`), `src/LIBERO` | 0 warning, 0 error |
| `dotnet dotnet-ef database update` trên một DB tạm ở PostgreSQL dev (cổng 5433) | Áp được `InitialSchema`, 16 bảng (15 bảng + `__EFMigrationsHistory`). DB tạm đã xóa |
| Đọc 15 `DbSet` của `LiberoDbContext` trên DB dev tạo từ script (test tạm, đã xóa) | Đọc được, có dữ liệu seed (5 thể loại, 19 cấu hình) |

Đã thử phá có chủ đích 2 chỗ, cả 2 lần test đều đỏ, sau đó đã khôi phục: sửa bản sao script (đổi một CHECK, một default, một index) thì test so schema fail và chỉ đúng 4 dòng lệch; bỏ việc sắp xếp trong helper (khóa theo thứ tự yêu cầu) thì 2 test đỏ, trong đó có `40P01: deadlock detected`.

## Chưa kiểm chứng / chưa làm
- CI: nhánh này chưa có kết quả CI riêng lúc viết log. Test dùng Testcontainers nên job `backend` cần Docker; runner `ubuntu-latest` có sẵn nhưng chưa thấy chạy thật.
- Nối UI: không có UI. PR này là hạ tầng dữ liệu, chưa có endpoint hay `ApiXxxService`. Chưa chạy WPF, WPF chỉ được build để chắc không bị ảnh hưởng.
- Chưa có repository EF cho `IReservationRepository` (BE-301 phần DB) và chưa có test đồng thời cho thao tác đặt giữ/mượn/trả (BE-311). Helper khóa mới được chứng minh ở mức khóa hàng và thứ tự, chưa ở mức nghiệp vụ.
- Hook `OnTokenValidated` kiểm `UserStatus == Active` (BE-003 phần 2) chưa làm, nay đã có DbContext để làm tiếp.
- Chưa có index GIN và cột `search_text` chuẩn hóa cho tìm kiếm (BE-201); script SQL hiện chưa có.
- `fk_loans_reservation_match` và hai index biểu thức chỉ có trong migration, không có trong mô hình EF; nếu sau này EF hỗ trợ thì nên chuyển vào mô hình.

## Lưu ý cho review
1. **DB dev tạo từ `docker compose` không có `__EFMigrationsHistory`.** Chạy `Database:Initialization=Migrate` trên DB đó sẽ lỗi vì bảng đã tồn tại. Cố ý: `None` cho DB dev, `Migrate` cho DB trống. Chưa làm bước "baseline" tự động.
2. **Hai điểm lệch có chủ ý so với script mà catalog không phân biệt được:** các `UNIQUE` trong EF là unique index thay vì unique constraint (trừ `uq_book_copies_id_book`, vì nó là đích của khóa ngoại composite), và `Loan.ReservationId` không có navigation property.
3. **Kiểu id `long`** (khớp BIGINT) trong khi `ReservationRecord` và Contracts dùng `int`. Chỗ đổi kiểu sẽ nằm ở repository/adapter khi làm BE-301 phần DB.
4. **Test thêm package** `Testcontainers.PostgreSql` 4.17.0 và nhúng `0001_init_schema.sql` vào output của project test. `PostgresFixture` và `Seed` dùng lại được cho BE-005 (người B), dễ trùng ở file csproj của project test khi gộp.

Contracts và `database/scripts/0001_init_schema.sql` không đổi. Không đụng `CONTRACT_MAPPING.md` (chưa có endpoint nào được triển khai).
