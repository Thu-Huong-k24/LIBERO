# PR-9 — [BE-006, BE-008] Dịch vụ Audit Log, thông báo trong ứng dụng và `IEmailSender`

Nhánh: `feat/BE-006-008-audit-notify` → `master` (Draft, chưa mở PR; chưa commit lúc viết log)

Phụ thuộc: BE-002 (DbContext, PR-5), BE-003 (`ICurrentUser`, PR-6), outbox `email_outbox` (PR-8). Nhánh rẽ ra từ `master` (`e8b973a`, đã gồm PR-8).

Căn cứ: BR-11, BR-25, BR-28, BR-36; D-17, D-29; NFR-05. Backlog: Ngày 3, người A: BE-008 (dịch vụ tạo thông báo và `IEmailSender` bản log/no-op) và BE-006 (dịch vụ Audit Log) — "Hai dịch vụ dùng được cho story khác".

## Đã làm

### Audit Log (`src/LIBERO.Api/Auditing/`, BE-006)
- `IAuditLogWriter.Add(AuditEntry)`: thêm một dòng vào `audit_logs` trong **cùng `DbContext`** với giao dịch nghiệp vụ; chỉ lưu khi người gọi `SaveChanges`, nên nghiệp vụ rollback thì log cũng mất.
- `AuditEntry(Action, EntityType, EntityId, Details, ActorUserId)`. Người thực hiện lấy từ JWT của request; không có request (job nền) là "hệ thống" (null); `ActorUserId` ghi đè khi người thực hiện khác người của request (ví dụ đăng nhập sai, chưa có JWT). IP và User-Agent tự lấy từ request, User-Agent cắt còn 500 ký tự.
- `AuditActions`: hằng tên hành động tiếng Việt (khóa/mở khóa, đổi vai trò, đổi cấu hình, thu phạt, nhập kho, import/export… theo BR-36), khớp nhãn prototype/WPF.
- Chặn secret: `Details` phải là đối tượng JSON; khóa chứa `password`, `otp`, `token`, `secret`, `hash` (kể cả lồng trong đối tượng/mảng) bị từ chối bằng `ArgumentException`; giới hạn 16 KB; `Action`/`EntityType`/`EntityId` tối đa 100 ký tự. Dòng log được dựng và kiểm tra hết **trước** khi chạm `DbContext`, nên entry sai không để lại gì trong change tracker.

### Thông báo (`src/LIBERO.Api/Notifications/`, BE-008)
- `INotificationService.Add(userId, content)` và `AddForRoleAsync(role, content)` (chỉ tài khoản **đang hoạt động** của vai trò đó, ví dụ báo Admin khi tài khoản bị khóa do đăng nhập sai, BR-28). Cùng quy tắc "thêm vào `DbContext`, caller lưu".
- `NotificationContent` kiểm tra: `TargetScreen`/`TargetTab` đúng `NotificationTargets` và tab thuộc đúng màn hình (D-17), tiêu đề tối đa 150, nội dung tối đa 500 ký tự, `TargetRefId` tối đa 50, tab/ref cần có màn hình.

### Email (`src/LIBERO.Api/Notifications/`, BE-008 + D-29)
- `IEmailSender.QueueAsync(EmailMessage)`: là **hàng đợi**, không gửi đồng bộ và không làm hỏng giao dịch vì SMTP. Trả `false` khi `DedupeKey` đã có. Kiểm tra: địa chỉ trần hợp lệ (không nhận dạng "Tên <địa chỉ>" hay nhiều địa chỉ), chủ đề một dòng (chặn chèn header qua `\r\n`) tối đa 200 ký tự.
- `LoggingEmailSender` (**bản mặc định**, bản log/no-op theo backlog): không gửi, không lưu, **không ghi nội dung email** vào log (có thể là OTP), địa chỉ nhận bị che (`a***@domain`).
- `OutboxEmailSender` (chưa là mặc định, sẽ đổi khi có worker, BE-009): ghi `email_outbox` bằng `INSERT … ON CONFLICT DO NOTHING` ngay trong giao dịch đang mở của người gọi; ngoài giao dịch thì bị từ chối. Trùng khóa không ném lỗi và không làm hỏng giao dịch nghiệp vụ (khác với vi phạm unique lúc `SaveChanges`). Chưa đặt làm mặc định vì chưa có worker xóa thân email OTP sau khi gửi: ghi vào outbox mà không có worker sẽ để mã OTP nằm lại trong DB.
- `AddLiberoAuditing()` và `AddLiberoNotifications()` (dùng `TryAdd`) đăng ký trong `Program.cs`.

### Sửa harness test
- `tests/LIBERO.Api.Tests/Infrastructure/PostgresFixture`: bộ test có hơn 500 test, mỗi test một DB riêng và mỗi DB một pool Npgsql riêng, nên vượt trần mặc định 100 kết nối của PostgreSQL (`53300: too many clients already`), làm hỏng 34 test không liên quan khi thêm test mới. Sửa: container chạy `max_connections=400`, chuỗi kết nối test dùng `Maximum Pool Size=12`, `Connection Idle Lifetime=2`, `Connection Pruning Interval=1`. Hai lần chạy liên tiếp sau sửa đều xanh.

### Tài liệu
- `src/LIBERO.Api/README.md`: mục "Audit Log, thông báo và email (BE-006, BE-008)" (cách dùng, quy tắc caller phải lưu, khi nào đổi sang outbox) và **sửa nhận định sai** ở mục tìm kiếm không dấu: comment schema đã chọn hướng API tự điền `search_text` (qua `TextNormalizer.BuildBookSearchText`, lớp này chưa viết), không phải "chưa rõ ai điền".

## Test
Có 76 test mới (tổng 561 trong `tests/LIBERO.Api.Tests`, trước PR: 485). Test chạy trên PostgreSQL thật (Testcontainers); các kiểm tra dữ liệu vào sai chạy không cần DB.

- `Auditing/AuditLogWriterTests` (23): ghi đủ người thực hiện/IP/User-Agent/Details (cột `jsonb`); không Details → `{}`; job nền → người thực hiện null; request ẩn danh vẫn giữ IP; `ActorUserId` ghi đè; User-Agent 900 ký tự bị cắt còn 500; **rollback cùng giao dịch → không còn dòng log**; chưa `SaveChanges` thì chưa lưu; bảng chỉ thêm (UPDATE/DELETE bị trigger chặn); 9 khóa nhạy cảm bị từ chối (cả lồng nhau, trong mảng), từ "mật khẩu" trong **giá trị** thì được; entry sai (rỗng, quá dài, Details là chuỗi/mảng/quá 16 KB, `ActorUserId` ≤ 0); biên 100 ký tự; `AuditActions` không trùng và vừa cột, có đủ các hành động BR-36.
- `Notifications/NotificationServiceTests` (29): mọi trường được lưu, mặc định chưa đọc; không target → null; rollback → không còn thông báo; user không tồn tại → lỗi khóa ngoại khi lưu; `AddForRole` chỉ báo Admin đang hoạt động (không báo Admin bị khóa, Librarian, Reader), vai trò không ai → 0; 15 cặp (màn hình, tab) hợp lệ; màn hình lạ, tab của màn khác, màn không có tab bị từ chối; tab/ref không màn hình; tiêu đề/nội dung quá dài, loại không xác định; biên 150/500.
- `Notifications/EmailSenderTests` (20): bản log không chạm DB, không ghi nội dung/địa chỉ đầy đủ, che địa chỉ; địa chỉ nhận sai (6 dạng), chủ đề chèn header, `DedupeKey`/`UserId` sai; outbox: dòng Pending có thân, không user/không khóa không bị coi là trùng, **trùng khóa trả `false` mà giao dịch vẫn dùng và commit được**, khóa trùng với lần chạy trước, rollback giải phóng khóa, ngoài giao dịch bị từ chối và không ghi gì, **3 giao dịch đồng thời cùng khóa → đúng một dòng, không ném lỗi**, user không tồn tại → `PostgresException`; đăng ký mặc định là bản log.
- `Notifications/RegistrationTests` (2): ba dịch vụ resolve được từ host API thật và dùng chung một `DbContext` trong một scope (nên cùng giao dịch với service nghiệp vụ).
- `ArchitectureTests` (+2, và `Domain` thêm vào danh sách cấm phụ thuộc Auditing/Notifications): Auditing, Notifications không phụ thuộc Reservations/Loans và không phụ thuộc lẫn nhau; Reservations/Loans chỉ phụ thuộc interface, không phụ thuộc lớp cài đặt.
- Đã thử phá có chủ đích 5 chỗ, cả 5 đều làm test đỏ (18 test), sau đó đã khôi phục: bỏ lấy người dùng của request (1), tắt chặn khóa nhạy cảm (11), bỏ lọc tài khoản đang hoạt động (1), bỏ `ON CONFLICT` (3), bỏ kiểm tab thuộc màn hình (3).

| Lệnh | Kết quả |
|---|---|
| `dotnet test tests/LIBERO.Api.Tests` (2 lần liên tiếp) | 561 pass / 0 fail |
| `dotnet build src/LIBERO.Api -warnaserror`, `src/LIBERO.Contracts -warnaserror`, `LIBERO.sln` | 0 warning, 0 error |

## Nối UI
Không có UI: backend thuần, chưa có endpoint. Không đụng WPF, `LogicHarness` và `LIBERO.Contracts`, nên không chạy lại `src/LIBERO`.

## Chưa kiểm chứng / chưa làm
- **Chưa có service nghiệp vụ nào gọi ba dịch vụ này.** `ReservationService`/`LoanService` chưa ghi Audit Log (BR-36) hay tạo thông báo/email (BR-11, BR-25); đây là việc của BE-301/BE-302 phần DB, người C sẽ nối vào.
- Chưa có endpoint đọc Audit Log (Admin), đọc/đánh dấu đã đọc thông báo, và worker gửi email (BE-009).
- `OutboxEmailSender` mới được kiểm trên PostgreSQL thật qua test, chưa có luồng gửi thật từ outbox.
- Danh sách `AuditActions` lấy từ nhãn prototype và BR-36; nhãn cho hành động mới (ví dụ đổi mật khẩu thất bại, đăng nhập sai) cần thống nhất khi story tương ứng làm.

## Ảnh hưởng
- **Contracts:** không đổi.
- **DB:** không đổi schema, không có migration mới.
- **Tài liệu:** README của `LIBERO.Api` (thêm mục mới, sửa một nhận định sai).
- **Test harness:** `PostgresFixture` (giới hạn kết nối, xem trên).
