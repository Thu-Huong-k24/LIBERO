# LIBERO — Quy tắc làm việc cho agent

Hệ thống quản lý thư viện: WPF client (`src/LIBERO`), ASP.NET Core API (`src/LIBERO.Api`, đang xây), hợp đồng dùng chung (`src/LIBERO.Contracts`), PostgreSQL (`database/`).
Trả lời và viết tài liệu bằng tiếng Việt, giữ tên kiểu/hàm/route bằng tiếng Anh như trong mã.

## 1. Quy tắc quan trọng nhất: mỗi task phải có test

Một task chỉ được coi là **xong** khi đủ cả bốn điều kiện sau. Thiếu một điều kiện thì không được báo "xong", "hoàn tất" hay "đã triển khai".

1. **Có test đi kèm cho module vừa làm**, viết trong cùng PR/commit với mã. Không để "viết test sau".
2. **Test đã chạy và pass** (xem lệnh ở mục 3). Phải chạy thật, không suy đoán kết quả.
3. **Build sạch** cho các project bị ảnh hưởng, không thêm cảnh báo mới.
4. **Báo cáo trung thực:** nêu lệnh đã chạy, số test pass/fail, và phần nào chưa kiểm tra được (vd. chưa chạy WPF, chưa có Docker).

Nếu không thể chạy test (thiếu Docker, thiếu SDK…), nói rõ là **chưa kiểm chứng**, không viết như đã đạt.

**Module có endpoint chỉ xong khi đã nối UI.** Ngoài bốn điều kiện trên, một module (lát cắt) chỉ được báo "xong" khi phần WPF tương ứng đã nối vào API thật, không để tích hợp dồn về cuối. Cụ thể:
- Có `ApiXxxService` trong `src/LIBERO/Services/Api/`, implement đúng interface UI đang dùng; ViewModel và View không phải sửa vì lý do tích hợp.
- Có test ở `tests/LogicHarness` (viết trong `tests/LIBERO.LogicTests/`, chạy qua `dotnet run --project tests/LogicHarness`) cho adapter (DTO của Contracts → model UI, id `int` ↔ `string`, `ApiError` → kết quả cho UI).
- Cờ cấu hình của nhóm bật được và tắt được; tắt thì UI quay về mock mà không lỗi.
- Đã chạy tay luồng chính trên WPF với API và dữ liệu seed, và báo rõ "đã chạy tay luồng X". Chưa chạy thì ghi "chưa chạy WPF", không báo "đã tích hợp".
- `src/LIBERO` build xanh.

Backend-only hoặc job nền không có màn hình tương ứng thì ghi rõ "không có UI" trong báo cáo. Chi tiết các story nối UI: `docs/BACKEND_PRODUCT_BACKLOG.md` §3.0 và Phụ lục A (EP-F).

### Test tối thiểu theo loại module

| Loại | Phải có |
|---|---|
| **Endpoint API** | Test happy path đúng DTO của Contracts; test từng mã lỗi trong `CONTRACT_MAPPING.md` (đúng HTTP + `ApiError.Code`; 400 có `FieldErrors`); test **401** (không token) và **403** (sai vai trò); nếu dữ liệu theo chủ sở hữu thì test **truy cập chéo** (người này đọc/sửa dữ liệu người kia → bị chặn). |
| **Quy tắc nghiệp vụ (BR-xx)** | Ít nhất một test cho mỗi BR được module chạm tới, gồm cả trường hợp biên (vd. trả đúng ngày hạn = không phạt, trễ 1 ngày lịch = 1 × FineRate). |
| **Thao tác tranh chấp** (đặt giữ, mượn, trả, hủy, từ chối, hết hạn, thu phạt, gia hạn) | Test **đồng thời** trên PostgreSQL thật: hai request cùng lúc → đúng một thành công, một nhận 409; tồn kho không bao giờ âm. |
| **Service / domain logic** | Unit test không cần DB cho phần tính toán và máy trạng thái. |
| **ViewModel (WPF)** | Test logic trong bộ `tests/LIBERO.LogicTests`; không test được XAML/giao diện bằng bộ này. |
| **Adapter nối UI (`ApiXxxService`)** | Test chạy qua `tests/LogicHarness` (viết trong `tests/LIBERO.LogicTests/`): ánh xạ DTO → model UI, đổi id `int` ↔ `string`, từng loại lỗi (401, 403, 400 có `FieldErrors`, 409 theo `Code`, 500, mất mạng) → kết quả cho UI. |
| **Sửa lỗi (bug fix)** | Viết test tái hiện lỗi **trước**, thấy nó fail, rồi mới sửa. |

Tên test ghi mã yêu cầu liên quan, ví dụ `FR_DESK_05_BR_05_ReturnOnDueDate_NoFine`, và commit message cũng ghi mã FR/BR/UC.
Không xóa hoặc làm yếu test đang có để cho qua; nếu test sai thì sửa và giải thích lý do.

## 2. Nguồn sự thật và thứ tự ưu tiên

1. Quyết định của chủ dự án.
2. **`src/LIBERO.Contracts` v2.2.0** là hợp đồng duy nhất giữa FE và BE (route, DTO, mã lỗi, enum). Chi tiết: `docs/api-contracts/CONTRACT_MAPPING.md`.
3. SRS ở `docs/libero-srs/` (quy tắc nghiệp vụ BR-01…45 ở `docs/04-*`, use case ở `docs/05-*`, đọc theo `docs/libero-srs/AGENTS.md`).
4. `docs/BUSINESS_DECISIONS.md`, `docs/api-contracts/ARCHITECTURE_DECISIONS.md`.
5. Mã hiện có, rồi prototype HTML (chỉ tham khảo giao diện).

Khi hai nguồn mâu thuẫn, theo thứ tự trên và ghi lại mâu thuẫn, không tự chọn im lặng. Backlog backend: `docs/BACKEND_PRODUCT_BACKLOG.md`.

Không tự đổi DTO, route, mã lỗi, enum hay công thức nghiệp vụ. Cần đổi thì sửa `LIBERO.Contracts`, ghi `CONTRACT_CHANGELOG.md`, tăng `<Version>` và `ContractVersion.Current`, và nói rõ trong mô tả thay đổi.
Công thức nghiệp vụ chỉ có một nguồn: SRS mục 4.4. Số ngày quá hạn tính theo **ngày lịch giờ Asia/Ho_Chi_Minh** (D-05), dữ liệu lưu UTC.

## 3. Lệnh build và test

```powershell
dotnet build src/LIBERO.Contracts
dotnet build src/LIBERO.Api                      # khi project đã tồn tại
dotnet build src/LIBERO                          # WPF, chỉ build được trên Windows
dotnet run --project tests/LogicHarness          # test logic client/mock, thoát mã 1 nếu có test fail
dotnet test tests/LIBERO.Api.Tests               # test backend (project do BE-005 tạo)
docker compose up -d                             # PostgreSQL dev (cổng 5433)
```

- Test backend dùng Testcontainers PostgreSQL, cần Docker Desktop đang chạy. Không mock `DbContext` cho test có khóa/transaction, vì mock không tái hiện được `SELECT … FOR UPDATE`.
- `LIBERO.Api` không được tham chiếu WPF; ba project phải build độc lập.
- Bộ `LogicHarness` **không** kiểm tra XAML, bố cục hay màu sắc; đừng báo giao diện "đã kiểm tra" chỉ vì nó pass.

## 4. Quy tắc cho backend (`LIBERO.Api`)

- Mọi thao tác ghi tranh chấp chạy trong **một transaction**, khóa `BookCopy` theo `BookCopyId` tăng dần rồi mới khóa `Book` (BR-38, BR-39).
- Danh tính lấy từ JWT, request không nhận `UserId`. Phân quyền theo vai trò **và** kiểm quyền sở hữu ở service (BR-32).
- Không trả mật khẩu, hash, OTP hay App Password trong bất kỳ response nào. Mật khẩu băm BCrypt, App Password SMTP mã hóa khi lưu.
- Lỗi trả `ApiError` đúng `Code` trong `ApiErrorCodes`; thông báo cho người dùng bằng tiếng Việt theo BR.
- Mọi bảng lưu thời gian dạng `timestamptz` UTC. Schema chuẩn là `database/scripts/0001_init_schema.sql`; không sửa schema mà không cập nhật migration và `database/tests`.
- Ghi Audit Log cho các hành động theo BR-36.
- Khi sửa endpoint, cập nhật cột "Trạng thái BE" trong `CONTRACT_MAPPING.md` thành "Đã triển khai" **chỉ khi** test của endpoint đó đã pass.

## 5. Quy tắc cho client WPF (`src/LIBERO`)

- Mock service phải trả và nhận đúng DTO của Contracts và mô phỏng đúng mã lỗi, để thay bằng API thật không đổi ViewModel.
- Xử lý lỗi dùng chung: 401 về đăng nhập; 403 `ACCOUNT_LOCKED` thông báo rồi đăng xuất; 400 hiện `FieldErrors` cạnh ô nhập; 409 hiện toast theo `Code`.
- Menu và nút ẩn theo vai trò chỉ là tiện ích; server mới là hàng rào bảo mật.

## 6. An toàn và quy trình

- **Không commit secret:** JWT key, mật khẩu SMTP, mật khẩu Admin, chuỗi kết nối thật. Dùng user-secrets hoặc biến môi trường. `.env` đã nằm trong `.gitignore`.
- Không tái sử dụng mã SE104 ngoài danh mục cho phép trong `docs/api-contracts/SE104_REUSE_AUDIT.md` §5.1.
- Không sửa `database/archive/` (chỉ để lưu vết).
- Làm trên nhánh riêng `feat/BE-xxx-ten-ngan` (xxx là mã story trong backlog), merge qua PR có người review. Không commit hay push khi chưa được yêu cầu.
- Thao tác khó đảo ngược (xóa dữ liệu, `docker compose down -v`, force push, reset DB dùng chung) phải hỏi trước.
- Khi tài liệu không đủ để quyết định, dùng mặc định `Provisional` trong `ARCHITECTURE_DECISIONS.md` hoặc hỏi lại; không tự suy diễn quy tắc nghiệp vụ.

## 7. Cách báo cáo khi xong một task

Ghi ngắn gọn, đúng theo mẫu:

```
Task: BE-xxx <tên>
Đã làm: <việc chính, file chính>
Test: <tên/số test mới>; lệnh đã chạy: <lệnh>; kết quả: <n pass / m fail>
Nối UI: <ApiXxxService nào, cờ nào, đã chạy tay luồng nào trên WPF; hoặc "không có UI">
Chưa kiểm chứng: <nếu có, vd. chưa chạy trên WPF, chưa chạy test đồng thời vì thiếu Docker>
Ảnh hưởng: <Contracts/DB/tài liệu có đổi không>
```
