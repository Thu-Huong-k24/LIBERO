<sub>[← 8. Yêu cầu dữ liệu](08-yeu-cau-du-lieu.md) | [10. Yêu cầu phi chức năng →](10-yeu-cau-phi-chuc-nang.md)</sub>

# 9. Thiết kế quy trình xử lý

Chương này mô tả cách hệ thống hiện thực các luật nghiệp vụ ở tầng server: pipeline xử lý request, hai luồng giao dịch quan trọng nhất (mượn, trả), kiểm soát đồng thời và các tác vụ nền. Trình tự và sơ đồ hoạt động tương ứng nằm tại mục 5.4 (UC-10, UC-11, UC-20).

## 9.1 Pipeline xử lý một request

Mọi request đi qua cùng một pipeline 7 bước (xem sơ đồ ở mục 2.4): TLS → xác thực JWT → phân quyền RBAC → kiểm tra dữ liệu đầu vào → Service (luật nghiệp vụ, transaction) → Repository (EF Core) → định dạng phản hồi/lỗi thống nhất. Lỗi nghiệp vụ được ánh xạ sang mã HTTP và thông báo chuẩn ở mục 7.5.

## 9.2 Luồng mượn sách tại quầy (UC-10)

| Bước | Hành động | Kiểm tra | Nếu vi phạm |
| :-: | :-: | :-: | :-: |
| 1 | Thủ thư nhập mã thẻ (UserCode) → bấm "Kiểm tra thẻ" (`GET /api/readers/{code}/eligibility`). | User tồn tại; role = Reader; status = Active; không có Fine Unpaid; không có phiếu Overdue (BR-07, BR-17); số đang mượn < MaxBooks. | 404 / 409 "Tài khoản của bạn đã bị khóa…"; 409 "Độc giả còn nợ phạt, chưa thể mượn" (BR-29, BR-05, BR-12). |
| 2 | Hệ thống trả về thẻ: họ tên, đang mượn x/5, nợ phạt. | Hiển thị số còn được thêm = 5 − đang mượn − phiếu tạm. | Nút quét bị vô hiệu hóa khi còn lại = 0 (BR-12). |
| 3 | Thủ thư quét Barcode/ISBN thêm từng cuốn vào phiếu tạm. | BookCopy tồn tại; status Available hoặc Reserved cho chính độc giả này; đầu sách đang lưu hành (IsActive). | 409 "Sách đang được người khác đặt giữ"; 404; 409 "Bản sao ngừng lưu hành" (BR-07, BR-13, BR-21). |
| 4 | Bấm "Xác nhận mượn" (`POST /api/loans`). | Mở transaction; khóa dòng độc giả, các dòng BookCopy (id tăng dần), đơn giữ liên quan, rồi Book; kiểm tra lại hạn mức và tồn kho. | Rollback toàn bộ phiếu, 409 Conflict (BR-38, BR-39). |
| 5 | Hệ thống tạo Loan (mã TX-xxxx), DueDate = BorrowDate + LoanDays. | RenewCount = 0; status Borrowed. | – |
| 6 | BookCopy.status → Borrowed; nếu đến từ đơn giữ thì Reservation.status → Completed. | BR-13. | – |
| 7 | Book.available_copies −= n; ràng buộc 0 ≤ available ≤ total. | BR-09, BR-40. | Rollback. |
| 8 | Ghi AuditLog, trả danh sách phiếu mượn (`CreateLoansResponse`). | FR-DESK-03, BR-36. In phiếu chưa hiện thực ở client. | – |

## 9.3 Luồng trả sách và thu phạt (UC-11)

| Bước | Hành động | Logic thiết kế |
| :-: | :-: | :-: |
| 1 | Quét Barcode sách trả. | Truy vấn Loan theo BookCopy barcode với status ∈ {Borrowed, Overdue} → suy ra độc giả, ngày mượn, hạn trả, số ngày trễ (FR-DESK-04, BR-17). |
| 2 | Hiển thị phiếu và số ngày trễ. | OverdueDays = max(0, ngày(ReturnDate) − ngày(DueDate)) theo ngày lịch Asia/Ho_Chi_Minh; trả trong chính ngày DueDate thì OverdueDays = 0. [HIỆU CHỈNH D-05: SDD gốc dùng floor ở mục 3.3 nhưng ceil ở mục 3.5, nay thống nhất theo BR-05] |
| 3 | Thủ thư chọn tình trạng: Tốt / Hỏng / Mất. | Hỏng/Mất → branch đền bù (FR-DESK-06). |
| 4 | Tính phạt. | FineLate = OverdueDays × FineRate (5.000đ/cuốn/ngày). FineDamage = 100% × Book.price + 20.000đ phí xử lý. Tổng thu = tổng hai nhánh (BR-05, BR-06). |
| 5 | Xác nhận trả. | Transaction: Loan.status = Returned, ReturnDate = now; BookCopy.status = Available (Tốt) hoặc Withdrawn (Hỏng/Mất); Book.available_copies += 1 chỉ khi tình trạng Tốt (BR-18 thắng BR-09). |
| 6 | Tạo Fine cho từng loại phát sinh. | Mỗi phiếu tối đa một Fine mỗi loại (`fine_type` ∈ Overdue, Damaged, Lost); amount > 0 (BR-40); reason ghi rõ lý do. |
| 7 | Thu tiền mặt. | Request `ReturnLoanRequest.CashCollected`: true → Fine.status = Paid, PaidAt, CollectedBy ngay trong transaction trả; false → Unpaid, thu sau bằng `PUT /api/fines/{id}/collect` (BR-16). |
| 8 | Ghi AuditLog. | BR-36. In biên nhận (FR-DESK-07) chưa hiện thực ở client. |

## 9.4 Kiểm soát đồng thời và transaction

Rủi ro lớn nhất là hai độc giả cùng đặt giữ hoặc mượn bản sao cuối (AC-05). Thiết kế dùng khóa bi quan mức bản ghi (SELECT … FOR UPDATE), không dùng optimistic concurrency, vì yêu cầu là "request đến sau nhận 409" chứ không phải "thử lại".

| Tình huống | Cơ chế khóa | Hành vi khi tranh chấp |
| --- | --- | --- |
| Đặt giữ bản sao cuối | Khóa mọi BookCopy của đầu sách: `SELECT … FROM book_copies WHERE book_id = :bookId ORDER BY book_copy_id FOR UPDATE`, rồi chọn một bản Available | Request đến sau chờ, thấy status ≠ Available thì rollback và nhận 409 CONCURRENCY_CONFLICT (BR-39). |
| Mượn tại quầy nhiều cuốn | Khóa dòng độc giả bằng `FOR NO KEY UPDATE` trước (giữ đúng hạn mức BR-01 khi hai phiếu của cùng độc giả chạy song song), rồi khóa các BookCopy theo book_copy_id tăng dần | Tránh deadlock khi hai phiếu chứa cùng tập sách theo thứ tự khác nhau. |
| Cập nhật available_copies | Khóa dòng Book sau cùng (thứ tự cố định toàn hệ thống: BookCopy → Reservation/Loan/Fine → Book, mỗi loại theo id tăng dần) | Không cho tồn kho âm (CHECK, BR-40). |
| Hủy / xác nhận / từ chối / hết hạn đặt giữ, trả sách, thu phạt | Khóa dòng Reservation, Loan hoặc Fine tương ứng (`FOR UPDATE`) | Hai thao tác song song trên cùng đơn, phiếu hoặc khoản phạt chỉ một thành công, request sau nhận 409. |

Mẫu SQL cho đặt giữ bản sao cuối (PostgreSQL; phần điều kiện viết ở tầng Service):

```sql
BEGIN;

SELECT book_copy_id, status FROM book_copies
 WHERE book_id = :bookId
 ORDER BY book_copy_id
   FOR UPDATE;                       -- chặn request đến sau

-- Service: chọn :copyId là bản có status = 'Available'; không còn bản nào thì ROLLBACK và trả HTTP 409.

UPDATE book_copies SET status = 'Reserved'
 WHERE book_copy_id = :copyId;

UPDATE books SET available_copies = available_copies - 1
 WHERE book_id = :bookId AND available_copies > 0;   -- CHECK, BR-40

INSERT INTO reservations (user_id, book_id, book_copy_id, expiration_date, status)
VALUES (:userId, :bookId, :copyId, now() + make_interval(hours => :reserveHours), 'Pending');  -- BR-04, BR-13, DR-07

COMMIT;
```

Mức cô lập READ COMMITTED mặc định của PostgreSQL là đủ khi đã dùng FOR UPDATE; không dùng SERIALIZABLE vì tăng tỷ lệ abort mà không thêm bảo đảm cho các luồng đã khóa đúng (NFR-08). **[HIỆU CHỈNH D-18: sửa SQL mẫu của SDD gốc, bỏ cú pháp IF không hợp lệ ngoài PL/pgSQL và nối chuỗi interval]**

## 9.5 Tính toán giá trị nghiệp vụ

Bảng công thức thống nhất nằm ở mục 4.4 và là nguồn duy nhất; mọi tài liệu thiết kế và mã nguồn tham chiếu mục đó.

## 9.6 Tác vụ nền (UC-20)

Tác vụ nền chạy trong Hosted Service của ASP.NET Core. Lịch dưới đây là lịch duy nhất của hệ thống. **[HIỆU CHỈNH D-15: tài liệu gốc ghi lịch khác nhau giữa UC-20 (mỗi 15 phút) và SDD (mỗi 10 phút)]**

| Job | Lịch | Việc thực hiện | FR / BR |
| --- | --- | --- | --- |
| ExpireReservationsJob | Mỗi 10 phút | Đơn Pending/Confirmed có ExpirationDate < now → Expired; BookCopy về Available; available_copies +1; tạo Notification và email. | FR-RES-06, BR-04, BR-09, BR-11 |
| MarkOverdueJob | Hằng ngày 01:00 | Loan Borrowed có DueDate < hôm nay → Overdue; tính phạt tạm; Notification cho độc giả và Librarian. | FR-JOB-01, BR-17, BR-25 |
| DueReminderJob | Hằng ngày 08:00 | Sách đến hạn trong 2 ngày → email nhắc trả. | FR-NTF-03, BR-11 |
| ReservationExpiryReminderJob | Mỗi giờ | Đơn còn ≤ 12 giờ → email nhắc đến nhận. | FR-NTF-03, BR-11 |
| BackupJob | Hằng ngày 02:00 | pg_dump, giữ 7 bản gần nhất. | NFR-10 |

## 9.7 Audit Log

Các sự kiện ghi Audit Log nêu ở mục 4.7. Ghi log nằm trong cùng transaction với thao tác gốc; không có API sửa hoặc xóa (BR-36).

## 9.8 Mô hình lớp

Hai sơ đồ lớp dưới đây biểu diễn mô hình miền (thực thể và quan hệ) và các lớp Service/Repository chính của backend (Repository Pattern, Dependency Injection – NFR-13).

```mermaid
%% file: d04_class_domain
classDiagram
  direction LR
  class User {
    +int userId
    +string userCode
    +string email
    +string identityNumber
    +string role
    +string status
    +int failedLoginCount
  }
  class Category {
    +int categoryId
    +string categoryName
    +bool isActive
  }
  class Author {
    +int authorId
    +string authorName
  }
  class Book {
    +int bookId
    +string isbn
    +string title
    +decimal price
    +int totalCopies
    +int availableCopies
    +decimal ratingAverage
    +bool isActive
    +displayStatus()
  }
  class BookCopy {
    +int bookCopyId
    +string barcode
    +string conditionStatus
    +string status
  }
  class Reservation {
    +string code
    +datetime reservedAt
    +datetime expirationDate
    +string status
  }
  class Loan {
    +string code
    +datetime borrowDate
    +datetime dueDate
    +datetime returnDate
    +int renewCount
    +string status
  }
  class Fine {
    +string fineType
    +int overdueDays
    +decimal amount
    +string reason
    +string status
    +datetime paidAt
  }
  class Review {
    +int rating
    +string comment
  }
  class Wishlist {
    +int userId
    +int bookId
  }
  class Notification {
    +string notificationType
    +string title
    +bool isImportant
    +bool isRead
  }
  class SystemConfig {
    +string configKey
    +json configValue
    +bool isSecret
  }
  class AuditLog {
    +string action
    +string entityType
    +string entityId
    +json details
  }
  Author "*" -- "*" Book : book_authors
  Category "1" --> "*" Book
  Book "1" *-- "*" BookCopy
  User "1" --> "*" Reservation
  Book "1" --> "*" Reservation
  BookCopy "1" --> "0..1" Reservation : giữ
  User "1" --> "*" Loan : độc giả
  User "1" --> "*" Loan : thủ thư lập phiếu
  BookCopy "1" --> "*" Loan
  Reservation "0..1" --> "0..1" Loan : mượn từ đơn giữ
  Loan "1" --> "0..*" Fine
  User "1" --> "*" Review
  Book "1" --> "*" Review
  User "1" --> "*" Wishlist
  Book "1" --> "*" Wishlist
  User "1" --> "*" Notification
  User "1" --> "*" AuditLog
  User "1" --> "*" SystemConfig : updatedBy
```

*Hình 20: Sơ đồ lớp miền*

```mermaid
%% file: d05_class_service
classDiagram
  direction LR
  class Controllers {
    <<API Host>>
    JWT, RBAC, validation
  }
  class AuthService {
    <<service>>
    login() register()
    requestOtp() verifyOtp() resetPassword()
  }
  class LoanService {
    <<service>>
    checkCard() scan() checkout()
    returnBook() renew() collectFine()
  }
  class ReservationService {
    <<service>>
    reserve() cancel()
    confirm() reject() expire()
  }
  class InventoryService {
    <<service>>
    addBook() addCopies() deactivate()
    importExcel() exportData()
  }
  class ReportService {
    <<service>>
    kpi() trend() topBooks() exportFile()
  }
  class NotificationService {
    <<service>>
    notify() sendEmail()
  }
  class ConfigService {
    <<service>>
    getParams() updateParams() smtp()
  }
  class ExpireReservationsJob {
    <<job>>
  }
  class MarkOverdueJob {
    <<job>>
  }
  class ReminderJobs {
    <<job>>
  }
  class BackupJob {
    <<job, chưa hiện thực>>
  }
  class Repositories {
    <<repository>>
    EF Core 10 - Npgsql
    transaction, FOR UPDATE
  }
  Controllers --> AuthService
  Controllers --> LoanService
  Controllers --> ReservationService
  Controllers --> InventoryService
  Controllers --> ReportService
  Controllers --> ConfigService
  LoanService --> NotificationService
  ReservationService --> NotificationService
  AuthService --> NotificationService
  ExpireReservationsJob --> ReservationService
  MarkOverdueJob --> LoanService
  ReminderJobs --> NotificationService
  AuthService --> Repositories
  LoanService --> Repositories
  ReservationService --> Repositories
  InventoryService --> Repositories
  ReportService --> Repositories
  ConfigService --> Repositories
  NotificationService --> Repositories
  BackupJob --> Repositories
```

**[HIỆU CHỈNH D-21]** Sơ đồ trên là mô hình khái niệm. Lớp tương ứng trong `src/LIBERO.Api`:

| Lớp thiết kế | Lớp trong mã |
| --- | --- |
| Controllers | `AuthController`, `MeController`, `AdminUsersController`, `BooksController`, `CategoriesController`, `WishlistController`, `ReservationsController`, `LoansController`, `ReadersController`, `FinesController`, `NotificationsController`, `DashboardController`, `ReportsController`, `AdminConfigController`, `AuditLogsController`, `PublicController` |
| AuthService | `LoginService`, `RegisterService`, `ForgotPasswordService`, `ProfileService`, `AdminUserService` |
| LoanService | `LoanService` (kiểm tra thẻ, mượn, trả, gia hạn, thu phạt), `LoanQueries` (đọc phiếu, phạt), `LoanMaintenanceService` (đánh dấu quá hạn, nhắc trả) |
| ReservationService | `ReservationService`, `ReservationReminderService` |
| InventoryService | `BookAdminService`, `CatalogQueries`, `BookReviewService`, `WishlistService` |
| ReportService | `DashboardService`, `ReportSummaryService` |
| NotificationService | `NotificationService`, `NotificationReadService`, `EmailOutboxDispatcher`, `EmailOutboxWorker` |
| ConfigService | `SystemConfigService`, `SmtpTestService`, `DbBusinessParametersProvider` |
| ExpireReservationsJob, MarkOverdueJob, ReminderJobs | `CirculationJobsHostedService` (lịch, mục 9.6) gọi `CirculationJobRunner` |
| BackupJob | Chưa hiện thực (NFR-10) |
| Repositories | `LiberoDbContext` (EF Core 10), `EfReservationRepository`, `EfLoanRepository`, `EfUnitOfWork`, `RowLockExtensions` (khóa hàng) |

*Hình 21: Sơ đồ lớp Service và Repository*

---
<sub>[← 8. Yêu cầu dữ liệu](08-yeu-cau-du-lieu.md) | [10. Yêu cầu phi chức năng →](10-yeu-cau-phi-chuc-nang.md)</sub>
