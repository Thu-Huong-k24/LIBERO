<sub>[← 2. Yêu cầu kinh doanh](02-yeu-cau-kinh-doanh.md) | [4. Quy tắc nghiệp vụ →](04-quy-tac-nghiep-vu.md)</sub>

# 3. Mô tả tổng quan

## 3.1 Góc nhìn sản phẩm

LIBERO là hệ thống độc lập theo kiến trúc **3-Tier Client–Server**. Ứng dụng Desktop (WPF) là Client phục vụ Thủ thư, Admin và Độc giả (tại Kiosk hoặc máy cá nhân), giao tiếp với Web API (ASP.NET Core, .NET 10) qua HTTPS/JSON khi triển khai (HTTP cục bộ khi dev). Web API thực thi toàn bộ quy tắc nghiệp vụ, kiểm soát truy cập theo vai trò (RBAC) và truy cập cơ sở dữ liệu PostgreSQL tập trung qua EF Core. Hệ thống tích hợp dịch vụ email SMTP để gửi OTP và thông báo tự động.

```mermaid
%% file: d01_architecture
flowchart LR
  subgraph T1["Tầng trình bày"]
    WPF["WPF Desktop Client<br/>.NET 8<br/>Reader / Kiosk<br/>Librarian • Admin"]
    DEV["Thiết bị ngoại vi<br/>Máy quét mã vạch<br/>Máy in"]
  end
  subgraph T2["Tầng ứng dụng - ASP.NET Core Web API (.NET 10)"]
    API["API Host<br/>JWT • RBAC<br/>Validation"]
    SVC["Service Layer<br/>Auth • Loan • Reservation<br/>Inventory • Report<br/>Notification • Config"]
    REPO["Repository Layer<br/>EF Core 10 + Npgsql<br/>Transaction • FOR UPDATE"]
    JOB["Background Jobs<br/>Hết hạn giữ • Quá hạn<br/>Nhắc hạn • Sao lưu"]
    API --> SVC --> REPO
    JOB --> SVC
  end
  subgraph T3["Tầng dữ liệu và dịch vụ ngoài"]
    DB[("PostgreSQL 16<br/>14 bảng")]
    SMTP["SMTP Server<br/>OTP • Thông báo"]
    REDIS["Redis Cache<br/>tùy chọn"]
  end
  DEV -.- WPF
  WPF -- "HTTPS / JSON + JWT" --> API
  REPO --> DB
  SVC -- "STARTTLS 587" --> SMTP
  SVC -. "cache" .-> REDIS
```

*Hình 1: Kiến trúc 3 tầng của LIBERO*

Ba đặc trưng thiết kế chi phối toàn bộ tài liệu:

- **Nghiệp vụ đặt ở server, không đặt ở client.** Mọi kiểm tra điều kiện mượn/đặt giữ/phạt (BR-01, BR-03, BR-07, BR-15) và kiểm tra quyền (BR-32) chạy ở tầng dịch vụ; client chỉ hiển thị kết quả, nên client bị sửa vẫn không vượt được quyền.
- **Mỗi giao dịch nghiệp vụ là một transaction.** Mượn, trả, đặt giữ, hủy/từ chối đặt giữ, thu phạt phải nguyên tử (BR-38) và dùng khóa bi quan khi tranh chấp bản sao cuối (BR-39).
- **Tham số nghiệp vụ đọc từ CSDL, không hard-code.** MaxBooks, LoanDays, FineRate, ReserveHours lấy từ bảng SystemConfigs cho từng giao dịch (BR-35, NFR-14).

### 3.1.1 Thành phần hệ thống

| Thành phần | Công nghệ | Trách nhiệm | Ràng buộc bởi |
| --- | --- | --- | --- |
| WPF Client | .NET 8, WPF, MaterialDesignThemes 5.1.0; biểu đồ vẽ bằng control riêng (`TrendChart`) | Kết xuất 23 màn hình; điều hướng theo vai trò; toast/empty state; gọi API qua HTTPS; giữ token phiên làm việc. | FR-UI-01…04, NFR-11, NFR-12 |
| API Host | ASP.NET Core (.NET 10) | Routing REST; xác thực JWT; kiểm tra RBAC; validate đầu vào; đóng gói response lỗi chuẩn. | BR-32, BR-41…BR-45, NFR-06 |
| Service Layer | C#, Dependency Injection | Nghiệp vụ Mượn/Trả/Đặt giữ/Gia hạn/Phạt/Kho/Báo cáo/Cấu hình; quản lý transaction. | BR-01…BR-23, BR-38 |
| Repository Layer | EF Core 10 + Npgsql 10 | Truy cập dữ liệu, sinh mã vạch, tính lại tồn kho, khóa bi quan, ghi Audit Log. | DR-01…DR-12, BR-40 |
| Database | PostgreSQL 16 (docker, host port 5433) | Lưu 16 bảng theo `database/scripts/0001_init_schema.sql` (có email_outbox, book_authors; không có refresh_tokens); thực thi UNIQUE/CHECK/FK; index tìm kiếm. [HIỆU CHỈNH D-21] | DR-01…DR-12 |
| Background Jobs | Hosted Service (timer) | Hết hạn đặt giữ, nhắc trả, nhắc đơn sắp hết hạn, đánh dấu quá hạn và tính phạt tạm (mục 9.6); sao lưu 02:00 chưa hiện thực. | UC-20, FR-RES-06, FR-JOB-01, NFR-10 |
| Notification | SMTP client (MailKit) + bảng email_outbox | Gửi OTP và email thông báo qua hàng đợi email_outbox, gửi lại khi lỗi; tham số SMTP đọc từ SystemConfigs. | BR-11, FR-CFG-02 |
| Cache (tùy chọn) | Redis | Cache danh mục tra cứu và kết quả báo cáo; không cache số liệu tồn kho đang giao dịch. Không bắt buộc ở bản 1.0. | NFR-02, NFR-03 |

### 3.1.2 Pipeline xử lý một request

Mọi request từ WPF client đi qua 7 bước theo đúng thứ tự. Thứ tự này là bắt buộc vì quy tắc ưu tiên khi xung đột (mục 4.9): ràng buộc toàn vẹn (BR-38/39/40) thắng, rồi phân quyền (BR-32), rồi điều kiện nghiệp vụ, rồi tiện ích giao diện.

```mermaid
%% file: d03_pipeline
flowchart LR
  S1["1. Transport<br/>HTTPS + JSON<br/>Bearer JWT"] --> S2["2. Authentication<br/>JWT hợp lệ?"]
  S2 -- "không" --> E1(["401"])
  S2 --> S3["3. Authorization<br/>RBAC theo vai trò"]
  S3 -- "không đủ quyền" --> E2(["403"])
  S3 --> S4["4. Validation<br/>kiểu, độ dài, định dạng"]
  S4 -- "sai" --> E3(["400"])
  S4 --> S5["5. Business rules<br/>hạn mức, nợ phạt, tồn kho"]
  S5 -- "vi phạm" --> E4(["409"])
  S5 --> S6["6. Transaction<br/>FOR UPDATE, commit<br/>lỗi thì rollback"]
  S6 --> S7["7. Side effects<br/>Audit Log, Notification,<br/>email, trả DTO"]
```

*Hình 2: Pipeline xử lý một request và mã lỗi tương ứng*

## 3.2 Tính năng sản phẩm

- Xác thực, đăng ký, khôi phục mật khẩu bằng OTP, khóa tài khoản khi đăng nhập sai.
- Tra cứu danh mục sách, trạng thái tồn kho tự động, chi tiết sách, yêu thích, đánh giá.
- Đặt giữ sách có xác nhận của thủ thư (mặc định 72 giờ), kiểm soát tranh chấp bản cuối.
- Mượn/trả tại quầy bằng thẻ độc giả và mã vạch; gia hạn online; tự tính phạt quá hạn/hỏng/mất; thu phạt tiền mặt.
- Quản lý kho sách và bản sao vật lý; import/export Excel.
- Quản trị người dùng, cấu hình nghiệp vụ, SMTP, Audit Log.
- Dashboard theo vai trò, báo cáo thống kê, xuất PDF/Excel.
- Thông báo trong ứng dụng và email tự động; tác vụ nền theo lịch.
- Chế độ Kiosk cho máy tra cứu công cộng. **[BỔ SUNG]**

## 3.3 Nhóm người dùng và tác nhân

| Tác nhân | Đặc điểm và quyền chính |
| --- | --- |
| READER (Độc giả) | Sinh viên/giảng viên. Mượn tối đa 5 cuốn cùng lúc, 14 ngày (tham số); tra cứu, đặt giữ, hủy, gia hạn (1 lần, +7 ngày), yêu thích, đánh giá sách đã trả, xem lịch sử và tiền phạt. |
| LIBRARIAN (Thủ thư) | Nhân viên quầy. Xử lý đơn đặt giữ, mượn/trả, thu phạt tiền mặt, quản lý kho sách, xem báo cáo. |
| ADMIN (Quản trị viên) | Quản lý tài khoản, vai trò, khóa/mở khóa, cấu hình tham số và SMTP, Audit Log, xem báo cáo. |
| System (Scheduler) | Tác nhân hệ thống chạy tác vụ nền: hết hạn đặt giữ, nhắc hạn, đánh dấu quá hạn, sao lưu. |
| SMTP Email Server | Tác nhân ngoài: gửi OTP, email xác nhận đặt giữ, nhắc nhở. |

Sơ đồ use case của toàn hệ thống nằm ở mục 5.3; ma trận phân quyền chi tiết ở mục 4.8.

## 3.4 Môi trường vận hành

- **Người dùng cuối:** ứng dụng Desktop WPF trên Windows 10/11 (.NET 8 Desktop Runtime) tại máy quầy thủ thư hoặc máy tra cứu công cộng (Kiosk); đóng gói ClickOnce/MSIX; kết nối máy quét mã vạch (USB HID) và máy in của hệ điều hành.
- **Máy chủ ứng dụng:** ASP.NET Core Web API trên .NET 10 (3-Tier, Repository Pattern), HTTPS qua reverse proxy khi triển khai.
- **Cơ sở dữ liệu:** PostgreSQL 16 lưu tập trung toàn bộ dữ liệu, truy cập qua Entity Framework Core 8 với transaction. Redis Cache là tùy chọn. **[HIỆU CHỈNH D-02]**
- **Dịch vụ email:** SMTP Server (ví dụ smtp.gmail.com, cổng 587) do Admin cấu hình.
- **Triển khai:** cloud hoặc on-premise; sao lưu tự động hằng ngày.

```mermaid
%% file: d02_deployment
flowchart LR
  subgraph N1["Máy quầy thủ thư / Kiosk - Windows 10/11"]
    APP["Ứng dụng WPF<br/>.NET 8 Desktop Runtime<br/>ClickOnce / MSIX"]
    HW["Máy quét mã vạch USB HID<br/>Máy in mặc định của OS"]
  end
  subgraph N2["Server ứng dụng"]
    RP["Reverse proxy HTTPS<br/>TLS, HTTP chuyển 308"]
    KES["ASP.NET Core (.NET 10) - Kestrel<br/>API + Background Jobs"]
    RP --> KES
  end
  subgraph N3["Server dữ liệu"]
    PG[("Container elibrary_postgres<br/>postgres:16-alpine<br/>volume pgdata<br/>host 5433 -> 5432")]
    BK["BackupJob 02:00 (chưa hiện thực)<br/>pg_dump, giữ 7 bản"]
    BK --> PG
  end
  SM["SMTP Server<br/>vd smtp.gmail.com:587"]
  HW --- APP
  APP -- "HTTPS / JSON" --> RP
  KES -- "TCP 5432, Npgsql" --> PG
  KES -- "STARTTLS" --> SM
```

*Hình 3: Sơ đồ triển khai*

| Node | Cấu hình | Ghi chú thiết kế |
| --- | --- | --- |
| Máy quầy thủ thư / Kiosk | Windows 10/11, .NET 8 Desktop Runtime, WPF đóng gói ClickOnce/MSIX | Kết nối HTTPS tới API; dùng máy quét mã vạch như bàn phím nhập liệu. |
| Server ứng dụng | ASP.NET Core .NET 10 (Kestrel) sau reverse proxy HTTPS | NFR-03: chịu 50–100 client đồng thời. |
| Server dữ liệu | Container elibrary_postgres (postgres:16-alpine), volume pgdata, host port 5433 → 5432 | Theo docker-compose.yml hiện tại; sao lưu hằng ngày 02:00 (NFR-10). |
| SMTP server | Ví dụ smtp.gmail.com:587 STARTTLS | Admin cấu hình trong SystemConfigs (FR-CFG-02). |

## 3.5 Quyết định kiến trúc

| Mã | Quyết định | Lý do | Hệ quả / rủi ro |
| --- | --- | --- | --- |
| AD-01 | Giữ toàn bộ quy tắc nghiệp vụ ở server | BR-32 yêu cầu kiểm quyền tại server; client desktop dễ bị bypass. | API phải có endpoint cho mọi thao tác; test cần môi trường server. |
| AD-02 | PostgreSQL 16 là engine CSDL duy nhất | Mã nguồn thật dùng postgres:16-alpine, BIGINT IDENTITY/TIMESTAMPTZ. Vision and Scope bản cũ ghi SQL Server nên đã sửa cho thống nhất (D-02). | Cú pháp CHECK/khóa theo PostgreSQL (FOR UPDATE, không dùng UPDLOCK). |
| AD-04 | Tồn kho lưu dạng suy biến trên books.available_copies thay vì tính lại từ bảng giao dịch | FR-CAT-02/05 cần lọc và hiển thị trạng thái tức thời; tính lại toàn bảng chậm. | Bắt buộc transaction + FOR UPDATE để không lệch (BR-09, BR-39); nên có job đối soát. |
| AD-05 | Schema chuẩn là script `database/scripts/0001_init_schema.sql`, chạy khi khởi tạo container PostgreSQL; EF Core migration tương ứng chỉ áp dụng khi cấu hình `Database:Initialization=Migrate` cho DB trống [HIỆU CHỈNH D-21] | Một nguồn schema cho dev, test và tài liệu. | Entity EF phải khớp script; có test đối chiếu schema (`SchemaParityTests`). |

> Mã AD-03 trong SDD gốc (mẫu "bảng NOTES cha" của hệ thống kho hàng) là phần sót từ tài liệu mẫu khác, không liên quan LIBERO; đã bỏ, các mã còn lại giữ nguyên. Xem D-10.

## 3.6 Giả định và phụ thuộc

- Máy quầy và Kiosk luôn kết nối được mạng tới server (hệ thống không có chế độ offline).
- Máy quét mã vạch hoạt động như bàn phím USB (HID): nhập chuỗi vào ô đang focus rồi gửi Enter.
- Dịch vụ SMTP khả dụng và Admin đã cấu hình; khi SMTP lỗi, nghiệp vụ chính vẫn hoàn tất, lỗi gửi mail được ghi log và cảnh báo Admin.
- Mọi mốc thời gian lưu dạng UTC (TIMESTAMPTZ); quy tắc "ngày" dùng múi giờ Asia/Ho_Chi_Minh (mục 4.4).
- Thư viện mở cửa 07:30–20:00 từ Thứ 2 đến Thứ 7 (BR-37); thông tin này chỉ hiển thị, không chặn thao tác online.
- Máy chủ có thể chạy bằng Docker; sao lưu bằng pg_dump.

---
<sub>[← 2. Yêu cầu kinh doanh](02-yeu-cau-kinh-doanh.md) | [4. Quy tắc nghiệp vụ →](04-quy-tac-nghiep-vu.md)</sub>
