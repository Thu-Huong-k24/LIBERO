<sub>[← 4. Quy tắc nghiệp vụ](04-quy-tac-nghiep-vu.md) | [6. Yêu cầu chức năng →](06-yeu-cau-chuc-nang.md)</sub>

# 5. Đặc tả Use Case

## 5.1 Tác nhân

Danh sách tác nhân (Reader, Librarian, Admin, System Scheduler, SMTP Email Server) nằm ở mục 3.3.

## 5.2 Danh mục Use Case

| Mã UC | Tên Use Case | Tác nhân chính | Màn hình |
| --- | --- | --- | --- |
| UC-01 | Đăng nhập & Phân quyền<br>Login & Authorization | Reader, Librarian, Admin | SCR-01, SCR-23 |
| UC-02 | Đăng ký tài khoản độc giả<br>Register Reader Account | Reader (chưa có tài khoản) | SCR-02 |
| UC-03 | Khôi phục mật khẩu qua OTP<br>Recover Password via OTP | Reader, Librarian, Admin | SCR-03 |
| UC-04 | Quản lý tài khoản người dùng<br>Manage User Accounts | Admin | SCR-19 |
| UC-05 | Tra cứu & Lọc danh mục sách<br>Search & Browse Catalog | Reader, Librarian | SCR-05, SCR-23 |
| UC-06 | Xem chi tiết sách & Đặt giữ online<br>View Details & Reserve Book | Reader | SCR-06 |
| UC-07 | Hủy đặt giữ sách trực tuyến<br>Cancel Reservation | Reader | SCR-07 |
| UC-08 | Quản lý danh sách yêu thích<br>Manage Wishlist | Reader | SCR-06, SCR-09 |
| UC-09 | Viết đánh giá & Nhận xét<br>Review & Rate Book | Reader | SCR-06, SCR-08 |
| UC-10 | Thực hiện mượn sách tại quầy<br>Counter Checkout | Librarian | SCR-12 |
| UC-11 | Thực hiện trả sách & Thu phạt<br>Counter Return & Collect Fine | Librarian | SCR-13 |
| UC-12 | Gia hạn mượn sách online<br>Renew Loan Online | Reader | SCR-08 |
| UC-13 | Quản lý danh mục sách & Kho<br>Manage Book Catalog & Stock | Librarian | SCR-15, SCR-16 |
| UC-14 | Báo cáo thống kê & Dashboard<br>View Analytics & Reports | Librarian, Admin | SCR-11, SCR-17, SCR-18 |
| UC-15 | Cấu hình hệ thống & Audit Log<br>System Config & Audit Log | Admin | SCR-20 |
| UC-16 | Xác nhận / Từ chối đơn đặt giữ<br>Review Reservation Requests | Librarian | SCR-14, SCR-11 |
| UC-17 | Xem & Quản lý thông báo<br>View & Manage Notifications | Reader, Librarian, Admin | SCR-21 |
| UC-18 | Quản lý hồ sơ cá nhân & Đổi mật khẩu<br>Manage Profile & Password | Reader, Librarian, Admin | SCR-10, SCR-22 |
| UC-19 | Theo dõi sách đang mượn, lịch sử & tiền phạt<br>Track Loans, History & Fines | Reader | SCR-04, SCR-08 |
| UC-20 | Xử lý tự động theo lịch<br>Scheduled System Jobs | System (Scheduler) | – |

## 5.3 Sơ đồ Use Case

![Hình 7: Sơ đồ Use Case hệ thống LIBERO (bản gốc của nhóm)](assets/usecase_diagram.png)

*Hình 7: Sơ đồ Use Case hệ thống LIBERO (bản gốc của nhóm)*

## 5.4 Use Case chi tiết

Mỗi use case có các trường: tác nhân chính/phụ, mô tả, tiền/hậu điều kiện, luồng chính, luồng thay thế [Ax], ngoại lệ [Ex], Business Rules, yêu cầu liên quan, màn hình. Đường dẫn API ghi theo hợp đồng ở mục 7.4 (tiền tố /api). **[HIỆU CHỈNH D-08, D-20]**

### 5.4.1 UC-01: Đăng nhập & Phân quyền

| Tên Use Case | UC-01 – Đăng nhập & Phân quyền (Login & Authorization) |
| --- | --- |
| Tác nhân chính | Reader, Librarian, Admin |
| Tác nhân phụ | – |
| Mô tả | Người dùng đăng nhập bằng Email hoặc Mã người dùng và mật khẩu. Hệ thống xác thực, cấp JWT và hiển thị giao diện/menu tương ứng với vai trò (RBAC). |
| Tiền điều kiện | Người dùng đã có tài khoản.<br>Tài khoản ở trạng thái Active. |
| Luồng sự kiện chính | 1. Người dùng mở ứng dụng; hệ thống hiển thị màn hình Đăng nhập cùng giờ mở cửa và trạng thái mở/đóng cửa thư viện.<br>2. Người dùng nhập "Tên đăng nhập / Email" và "Mật khẩu" (có thể bật/tắt hiển thị mật khẩu, tích "Ghi nhớ đăng nhập").<br>3. Người dùng nhấn "Đăng nhập".<br>4. Client gửi POST /api/auth/login.<br>5. Server kiểm tra mật khẩu băm BCrypt và trạng thái tài khoản (Active); reset bộ đếm đăng nhập sai.<br>6. Server tạo JWT chứa UserId và Role trả về Client; Client giữ access token (JWT 480 phút, không có refresh token) trong bộ nhớ của phiên làm việc; không lưu mật khẩu. [HIỆU CHỈNH D-20]<br>7. Client chuyển đến Trang chủ (Reader) hoặc Tổng quan (Librarian/Admin) và dựng sidebar theo vai trò. |
| Luồng thay thế | [A1] Đăng xuất: người dùng chọn "Đăng xuất" từ sidebar hoặc menu tài khoản; token bị hủy và quay về màn hình Đăng nhập.<br>[A2] Quên mật khẩu: nhấn "Quên mật khẩu?" → UC-03.<br>[A3] Chưa có tài khoản: chuyển sang tab "Đăng ký" → UC-02.<br>[A4] Chế độ Kiosk: ứng dụng chạy ở chế độ Kiosk chỉ cho vai trò Reader và tự đăng xuất khi không thao tác (FR-KIO-01…03). [BỔ SUNG D-03] |
| Ngoại lệ | [E1] Sai thông tin đăng nhập: Server trả 401, hiển thị "Tên đăng nhập hoặc mật khẩu không chính xác"; tăng bộ đếm sai.<br>[E2] Sai 5 lần liên tiếp: tài khoản chuyển Locked (BR-28), Admin nhận thông báo.<br>[E3] Tài khoản Locked: Server trả 403 ACCOUNT_LOCKED, hiển thị "Tài khoản của bạn đã bị khóa. Vui lòng liên hệ Admin/Thủ thư".<br>[E4] Token hết hạn khi đang dùng: Server trả 401, Client đưa về màn hình Đăng nhập (BR-41). |
| Hậu điều kiện | Đăng nhập thành công: người dùng vào trang Tổng quan/Trang chủ theo vai trò; menu chỉ hiển thị chức năng được phép.<br>Đăng nhập thất bại: bộ đếm đăng nhập sai tăng thêm 1. |
| Business Rules | BR-28, BR-29, BR-32, BR-37 |
| Yêu cầu liên quan | FR-AUTH-01..05, FR-AUTH-08 |
| Màn hình giao diện | SCR-01, SCR-23 |

```mermaid
%% file: d10_seq_login
sequenceDiagram
  autonumber
  actor U as Người dùng
  participant C as WPF Client
  participant A as API - AuthService
  participant D as PostgreSQL
  U->>C: Nhập mã/email + mật khẩu, nhấn Đăng nhập
  C->>A: POST /auth/login
  A->>D: Tìm user theo email hoặc user_code
  alt Tài khoản Locked
    A-->>C: 403 ACCOUNT_LOCKED
  else Không tồn tại hoặc sai mật khẩu
    A->>D: failed_login_count + 1 nếu user tồn tại
    opt failed_login_count = 5
      A->>D: status = Locked, tạo Notification cho Admin (BR-28)
    end
    A-->>C: 401 INVALID_CREDENTIALS
  else Hợp lệ
    A->>D: failed_login_count = 0
    A-->>C: 200 accessToken (JWT 480 phút), role
    C->>C: Dựng Sidebar theo vai trò, mở Dashboard
  end
```

*Hình 8: Trình tự đăng nhập (UC-01)*

### 5.4.2 UC-02: Đăng ký tài khoản độc giả

| Tên Use Case | UC-02 – Đăng ký tài khoản độc giả (Register Reader Account) |
| --- | --- |
| Tác nhân chính | Reader (chưa có tài khoản) |
| Tác nhân phụ | – |
| Mô tả | Người dùng tự tạo tài khoản Độc giả để sử dụng dịch vụ thư viện. |
| Tiền điều kiện | Người dùng chưa có tài khoản trong hệ thống. |
| Luồng sự kiện chính | 1. Người dùng chọn tab "Đăng ký" tại màn hình Đăng nhập.<br>2. Hệ thống hiển thị biểu mẫu: Họ tên, Email, SĐT, Số CCCD / Thẻ SV, Mật khẩu, Nhập lại mật khẩu.<br>3. Người dùng điền thông tin và nhấn "Tạo tài khoản".<br>4. Client kiểm tra định dạng (Email hợp lệ, CCCD/Thẻ SV, mật khẩu ≥ 8 ký tự, mật khẩu khớp).<br>5. Client gửi POST /api/auth/register.<br>6. Server kiểm tra trùng Email / Số CCCD; nếu chưa tồn tại, băm mật khẩu và tạo tài khoản.<br>7. Hệ thống hiển thị "Đăng ký thành công! Vui lòng đăng nhập" và chuyển về tab Đăng nhập. |
| Luồng thay thế | [A1] Người dùng chuyển lại tab "Đăng nhập" bất kỳ lúc nào mà không lưu dữ liệu. |
| Ngoại lệ | [E1] Sai định dạng hoặc thiếu dữ liệu: lỗi hiển thị trực tiếp tại ô nhập tương ứng.<br>[E2] Trùng Email/CCCD: Server trả 409, hiển thị "Email hoặc Số CCCD này đã được đăng ký".<br>[E3] Mật khẩu nhập lại không khớp. |
| Hậu điều kiện | Tài khoản mới được tạo với vai trò Reader, trạng thái Active; người dùng được yêu cầu đăng nhập. |
| Business Rules | BR-26, BR-27, BR-45 |
| Yêu cầu liên quan | FR-AUTH-06 |
| Màn hình giao diện | SCR-02 |

### 5.4.3 UC-03: Khôi phục mật khẩu qua OTP

| Tên Use Case | UC-03 – Khôi phục mật khẩu qua OTP (Recover Password via OTP) |
| --- | --- |
| Tác nhân chính | Reader, Librarian, Admin |
| Tác nhân phụ | SMTP Email Server |
| Mô tả | Người dùng quên mật khẩu lấy lại quyền truy cập bằng mã OTP gửi qua Email đăng ký, theo 3 bước. |
| Tiền điều kiện | Email nhập vào đã tồn tại trong hệ thống. |
| Luồng sự kiện chính | 1. Tại màn hình Đăng nhập, người dùng nhấn "Quên mật khẩu?"; hệ thống hiển thị Bước 1/3.<br>2. Người dùng nhập Email đăng ký và nhấn "Gửi mã OTP".<br>3. Server kiểm tra Email, tạo OTP 6 chữ số (hiệu lực 5 phút) và gửi qua SMTP; hiển thị thông báo "Mã OTP có hiệu lực 5 phút" và chuyển Bước 2/3.<br>4. Người dùng nhập OTP và nhấn "Xác thực".<br>5. OTP hợp lệ: hệ thống chuyển Bước 3/3.<br>6. Người dùng nhập Mật khẩu mới và Nhập lại mật khẩu, nhấn "Lưu mật khẩu".<br>7. Server lưu mật khẩu mới; hệ thống quay về màn hình Đăng nhập, hiển thị "Đã đặt lại mật khẩu". |
| Luồng thay thế | [A1] Nút "Quay lại" trên mỗi bước đưa người dùng về bước trước hoặc về màn hình Đăng nhập. |
| Ngoại lệ | [E1] Email không tồn tại: "Email không tồn tại trong hệ thống".<br>[E2] OTP sai hoặc hết hạn: "Mã OTP không đúng hoặc đã hết hạn".<br>[E3] Gửi email thất bại (SMTP lỗi): thông báo lỗi và Admin nhận cảnh báo "Gửi email SMTP thất bại".<br>[E4] Mật khẩu mới < 8 ký tự hoặc không khớp. |
| Hậu điều kiện | Mật khẩu mới được băm và lưu; OTP đã dùng bị vô hiệu. |
| Business Rules | BR-27, BR-31 |
| Yêu cầu liên quan | FR-AUTH-07 |
| Màn hình giao diện | SCR-03 |

### 5.4.4 UC-04: Quản lý tài khoản người dùng

| Tên Use Case | UC-04 – Quản lý tài khoản người dùng (Manage User Accounts) |
| --- | --- |
| Tác nhân chính | Admin |
| Tác nhân phụ | – |
| Mô tả | Admin xem danh sách, tạo mới, chỉnh sửa, đổi vai trò, khóa hoặc mở khóa tài khoản trong toàn hệ thống. |
| Tiền điều kiện | Admin đã đăng nhập. |
| Luồng sự kiện chính | 1. Admin chọn "Quản lý người dùng" trên sidebar.<br>2. Hệ thống hiển thị danh sách (phân trang phía server) kèm bộ lọc Vai trò (Reader/Librarian/Admin) và Trạng thái (Active/Locked), ô tìm kiếm theo mã/tên/email.<br>3. Admin tìm tài khoản cần thao tác.<br>4. Đổi vai trò: chọn vai trò mới từ danh sách thả xuống trên dòng người dùng; hệ thống lưu và báo "Đã đổi vai trò".<br>5. Khóa: Admin gạt công tắc "Khóa/mở khóa", nhập "Lý do khóa" và nhấn "Khóa tài khoản".<br>6. Mở khóa: Admin gạt công tắc về Hoạt động; hệ thống báo "Đã mở khóa tài khoản".<br>7. Hệ thống ghi nhận Audit Log cho mọi thay đổi. |
| Luồng thay thế | [A1] Thêm người dùng: nhấn "Thêm người dùng", nhập Họ tên, Email, Vai trò, Mật khẩu tạm thời (≥ 8 ký tự), tùy chọn "Gửi email kích hoạt", nhấn "Tạo tài khoản"; hệ thống sinh mã người dùng theo vai trò.<br>[A2] Chỉnh sửa: nhấn biểu tượng bút chì, sửa Họ tên/Email/Vai trò, nhấn "Lưu thay đổi". |
| Ngoại lệ | [E1] Admin tự khóa mình: "Không thể tự khóa tài khoản Admin đang đăng nhập" (BR-30).<br>[E2] Email không hợp lệ hoặc đã tồn tại: "Email không hợp lệ" / "Email đã tồn tại".<br>[E3] Mật khẩu tạm < 8 ký tự: "Mật khẩu tối thiểu 8 ký tự".<br>[E4] Không có kết quả lọc: hiển thị "Không có người dùng phù hợp". |
| Hậu điều kiện | Thông tin/vai trò/trạng thái tài khoản được cập nhật và ghi Audit Log. |
| Business Rules | BR-26, BR-27, BR-29, BR-30, BR-33, BR-34, BR-36 |
| Yêu cầu liên quan | FR-USER-01..04 |
| Màn hình giao diện | SCR-19 |

### 5.4.5 UC-05: Tra cứu & Lọc danh mục sách

| Tên Use Case | UC-05 – Tra cứu & Lọc danh mục sách (Search & Browse Catalog) |
| --- | --- |
| Tác nhân chính | Reader, Librarian |
| Tác nhân phụ | – |
| Mô tả | Người dùng tìm kiếm và duyệt danh mục sách theo từ khóa, thể loại, trạng thái; xem dạng lưới hoặc bảng, có phân trang. |
| Tiền điều kiện | Người dùng đã đăng nhập (Reader hoặc Librarian). |
| Luồng sự kiện chính | 1. Reader chọn "Tra cứu sách" (hoặc nhập từ khóa ở ô tìm kiếm trên Trang chủ, hoặc bấm từ khóa "Phổ biến").<br>2. Người dùng nhập từ khóa (tên sách, tác giả, ISBN, ký hiệu) và/hoặc chọn Thể loại, Trạng thái (Sẵn sàng, Còn ít, Hết sách).<br>3. Hệ thống lọc tức thời (không phân biệt hoa/thường và dấu tiếng Việt); ISBN khớp cả khi nhập có hoặc không có dấu gạch.<br>4. Client gọi GET /api/books/search?query=...&categoryId=...&status=...&page=...&pageSize=...<br>5. Hệ thống hiển thị "n đầu sách", mỗi sách gồm ảnh bìa, tên, tác giả, nhãn trạng thái (BR-08) và "x / y bản sao".<br>6. Người dùng chuyển giữa dạng lưới / dạng bảng, chọn số dòng trên trang (4, 8, 24) và chuyển trang.<br>7. Người dùng bấm vào một sách để xem chi tiết (UC-06). |
| Luồng thay thế | [A1] Nhấn "Xóa bộ lọc" để đặt lại toàn bộ điều kiện.<br>[A2] Ô lọc nhanh trên Topbar lọc nội dung của màn hình đang mở; nhấn Esc để xóa. |
| Ngoại lệ | [E1] Không có kết quả: "Không tìm thấy sách phù hợp – Thử đổi từ khóa hoặc xóa bộ lọc". |
| Hậu điều kiện | Danh sách đầu sách thỏa điều kiện được hiển thị cùng tổng số kết quả. |
| Business Rules | BR-08 |
| Yêu cầu liên quan | FR-CAT-01..03, FR-CAT-05, FR-CAT-06 |
| Màn hình giao diện | SCR-05, SCR-23 |

### 5.4.6 UC-06: Xem chi tiết sách & Đặt giữ online

| Tên Use Case | UC-06 – Xem chi tiết sách & Đặt giữ online (View Details & Reserve Book) |
| --- | --- |
| Tác nhân chính | Reader |
| Tác nhân phụ | SMTP Email Server |
| Mô tả | Độc giả xem thông tin chi tiết đầu sách và gửi yêu cầu đặt giữ trực tuyến để giữ sách tại quầy trong 72 giờ. |
| Tiền điều kiện | Độc giả đã đăng nhập, tài khoản Active.<br>Đầu sách còn ít nhất 1 bản khả dụng (trạng thái Sẵn sàng hoặc Còn ít). |
| Luồng sự kiện chính | 1. Độc giả chọn một sách; hệ thống hiển thị chi tiết: bìa, tác giả, điểm đánh giá, ISBN, thể loại, năm XB, ký hiệu, vị trí, tổng bản sao, tình trạng "x / y bản sao", tóm tắt và đánh giá.<br>2. Độc giả nhấn "Đặt giữ sách (72 giờ)".<br>3. Hệ thống hiển thị hộp thoại "Đặt giữ sách?" nêu rõ sách sẽ được giữ tại quầy 72 giờ.<br>4. Độc giả nhấn "Xác nhận".<br>5. Server mở transaction, khóa dòng sách (SELECT ... FOR UPDATE), kiểm tra: không nợ phạt, không bị khóa, AvailableCopies ≥ 1, không có đơn trùng (BR-15).<br>6. Server tạo Reservation (Pending, hạn 72 giờ), gán bản sao, giảm AvailableCopies, ghi thông báo cho thủ thư.<br>7. Hệ thống hiển thị "Đặt giữ thành công · email xác nhận đã gửi" và gửi email xác nhận qua SMTP (BR-11). |
| Luồng thay thế | [A1] Độc giả nhấn "Hủy" ở hộp thoại: không tạo đơn.<br>[A2] Độc giả nhấn "Thêm yêu thích" → UC-08. |
| Ngoại lệ | [E1] Sách hết (N = 0): nút "Đặt giữ sách" bị vô hiệu hóa, hiển thị "Hết sách".<br>[E2] Nợ phạt: "Bạn đang nợ tiền phạt. Vui lòng thanh toán trực tiếp tại quầy thủ thư trước khi đặt sách mới".<br>[E3] Tranh chấp đồng thời: Server trả 409, hiển thị "Rất tiếc, cuốn sách này vừa được người khác đặt giữ trước bạn ít giây. Vui lòng chọn sách khác".<br>[E4] Đã có đơn Pending/Confirmed cho đầu sách này: từ chối với 409.<br>[E5] Lỗi gửi email: đơn vẫn được tạo; lỗi được ghi log và cảnh báo Admin. |
| Hậu điều kiện | Đơn đặt giữ (mã RS-xxxx) được tạo ở trạng thái Pending, hạn giữ = thời điểm đặt + 72 giờ.<br>Tồn khả dụng giảm 1; bản sao chuyển Reserved; email xác nhận được gửi. |
| Business Rules | BR-04, BR-05, BR-08, BR-09, BR-11, BR-15, BR-38, BR-39 |
| Yêu cầu liên quan | FR-CAT-04, FR-RES-01, FR-RES-02 |
| Màn hình giao diện | SCR-06 |

```mermaid
%% file: d11_seq_reserve
sequenceDiagram
  autonumber
  actor A as Độc giả A
  actor B as Độc giả B
  participant S as API - ReservationService
  participant D as PostgreSQL
  A->>S: POST /reservations (bookId)
  B->>S: POST /reservations (bookId)
  S->>D: A: BEGIN, SELECT bản sao cuối FOR UPDATE
  D-->>S: A: nhận khóa, status = Available
  S->>D: B: SELECT bản sao cuối FOR UPDATE
  Note over D: B chờ tới khi A kết thúc transaction
  S->>D: A: copy = Reserved, available_copies - 1, INSERT Reservation Pending, COMMIT
  S-->>A: 201 Created, mã RS-xxxx, email xác nhận
  D-->>S: B: nhận khóa, status = Reserved
  S->>D: B: ROLLBACK
  S-->>B: 409 CONCURRENCY_CONFLICT (BR-39)
```

*Hình 9: Trình tự đặt giữ khi hai độc giả tranh bản sao cuối (UC-06)*

### 5.4.7 UC-07: Hủy đặt giữ sách trực tuyến

| Tên Use Case | UC-07 – Hủy đặt giữ sách trực tuyến (Cancel Reservation) |
| --- | --- |
| Tác nhân chính | Reader |
| Tác nhân phụ | – |
| Mô tả | Độc giả chủ động hủy đơn đặt giữ còn hiệu lực để trả sách về kho cho người khác. |
| Tiền điều kiện | Độc giả đã đăng nhập.<br>Đơn đặt giữ đang ở trạng thái Pending hoặc Confirmed, chưa quá 72 giờ và chưa chuyển thành phiếu mượn. |
| Luồng sự kiện chính | 1. Độc giả chọn "Sách đã đặt giữ".<br>2. Hệ thống hiển thị danh sách đơn: Mã, Sách, Còn lại (giờ), Trạng thái ("Đang giữ"/"Đã hủy").<br>3. Độc giả nhấn "Hủy đặt giữ" ở đơn muốn hủy.<br>4. Hệ thống hiển thị hộp thoại "Hủy đặt giữ? Bạn có chắc muốn hủy đơn này? Sách sẽ được trả về kho".<br>5. Độc giả nhấn "Xác nhận".<br>6. Client gửi DELETE /api/reservations/{id}/cancel.<br>7. Server (transaction): đặt Reservation.Status = Cancelled, BookCopy.Status = Available, tăng AvailableCopies.<br>8. Hệ thống hiển thị "Hủy đặt giữ thành công" và cập nhật danh sách. |
| Luồng thay thế | [A1] Độc giả nhấn "Không": đóng hộp thoại, giữ nguyên đơn. |
| Ngoại lệ | [E1] Đơn đã hết hạn/đã hoàn tất/đã bị xử lý: Server trả 409, hiển thị trạng thái hiện tại.<br>[E2] Chưa có đơn nào: hiển thị "Chưa có đơn đặt giữ nào". |
| Hậu điều kiện | Đơn chuyển Cancelled; bản sao về Available; AvailableCopies tăng 1. |
| Business Rules | BR-04, BR-09, BR-38 |
| Yêu cầu liên quan | FR-RES-03, FR-RES-04 |
| Màn hình giao diện | SCR-07 |

### 5.4.8 UC-08: Quản lý danh sách yêu thích

| Tên Use Case | UC-08 – Quản lý danh sách yêu thích (Manage Wishlist) |
| --- | --- |
| Tác nhân chính | Reader |
| Tác nhân phụ | – |
| Mô tả | Độc giả thêm/bỏ các đầu sách quan tâm vào danh sách yêu thích cá nhân. |
| Tiền điều kiện | Độc giả đã đăng nhập. |
| Luồng sự kiện chính | 1. Tại màn hình Chi tiết sách, độc giả nhấn "Thêm yêu thích".<br>2. Client gửi POST /api/wishlist/{bookId}; Server lưu liên kết.<br>3. Nút đổi thành "Bỏ yêu thích".<br>4. Độc giả mở "Yêu thích" trên sidebar để xem danh sách các sách đã lưu (dạng lưới).<br>5. Độc giả bấm vào sách để xem chi tiết. |
| Luồng thay thế | [A1] Bỏ yêu thích: nhấn "Bỏ yêu thích" → DELETE /api/wishlist/{bookId}; sách biến mất khỏi danh sách. |
| Ngoại lệ | [E1] Danh sách trống: hiển thị "Chưa có sách yêu thích – Nhấn biểu tượng trái tim ở trang chi tiết để lưu sách".<br>[E2] Sách đã có trong Wishlist (thêm trùng): hệ thống bỏ qua, không tạo bản ghi thứ hai. |
| Hậu điều kiện | Liên kết (UserId, BookId) trong Wishlist được thêm hoặc xóa. |
| Business Rules | BR-40 |
| Yêu cầu liên quan | FR-WISH-01, FR-WISH-02 |
| Màn hình giao diện | SCR-06, SCR-09 |

### 5.4.9 UC-09: Viết đánh giá & Nhận xét

| Tên Use Case | UC-09 – Viết đánh giá & Nhận xét (Review & Rate Book) |
| --- | --- |
| Tác nhân chính | Reader |
| Tác nhân phụ | – |
| Mô tả | Độc giả chấm điểm 1–5 sao và viết nhận xét cho sách mà mình đã mượn và trả thành công. |
| Tiền điều kiện | Độc giả đã đăng nhập.<br>Độc giả đã từng mượn và trả thành công đầu sách này. |
| Luồng sự kiện chính | 1. Độc giả mở Chi tiết sách (hoặc bấm "Đánh giá" ở tab Lịch sử của "Sách của tôi").<br>2. Hệ thống hiển thị danh sách đánh giá hiện có (tên, số sao, nội dung, ngày).<br>3. Độc giả chọn số sao (1–5 ★), nhập nhận xét và nhấn "Gửi".<br>4. Server kiểm tra lịch sử mượn–trả của UserId với BookId (BR-10).<br>5. Server lưu Review và tính lại RatingAverage.<br>6. Hệ thống hiển thị đánh giá mới ở đầu danh sách và thông báo "Cảm ơn bạn, đánh giá đã được đăng". |
| Luồng thay thế | [A1] Người dùng không phải Reader: khu vực nhập đánh giá không hiển thị. |
| Ngoại lệ | [E1] Chưa mượn/trả sách này: "Chỉ độc giả đã mượn và trả sách thành công mới được đánh giá (BR-10)".<br>[E2] Nhận xét để trống: "Vui lòng nhập nhận xét". |
| Hậu điều kiện | Đánh giá mới được lưu và hiển thị; điểm trung bình của đầu sách được tính lại. |
| Business Rules | BR-10, BR-24 |
| Yêu cầu liên quan | FR-REV-01, FR-REV-02 |
| Màn hình giao diện | SCR-06, SCR-08 |

### 5.4.10 UC-10: Thực hiện mượn sách tại quầy

| Tên Use Case | UC-10 – Thực hiện mượn sách tại quầy (Counter Checkout) |
| --- | --- |
| Tác nhân chính | Librarian |
| Tác nhân phụ | Reader |
| Mô tả | Thủ thư lập phiếu mượn cho độc giả tại quầy: kiểm tra thẻ, quét mã vạch từng cuốn, xác nhận mượn và in phiếu. |
| Tiền điều kiện | Thủ thư đã đăng nhập.<br>Độc giả xuất trình thẻ / mã độc giả. |
| Luồng sự kiện chính | 1. Thủ thư chọn "Mượn / Trả" → tab "Mượn sách".<br>2. Thủ thư nhập Mã thẻ độc giả (ví dụ 22520001) và nhấn "Kiểm tra thẻ".<br>3. Server kiểm tra BR-07: tài khoản Active, hạn mức, không nợ phạt, không sách quá hạn. Hệ thống hiển thị thông tin độc giả: họ tên, mã, đối tượng, "Đang mượn x / 5", "Nợ phạt".<br>4. Thủ thư quét/nhập Barcode hoặc ISBN và nhấn "Thêm sách" (hoặc Enter).<br>5. Hệ thống kiểm tra tồn kho và hạn mức (BR-12), thêm sách vào bảng "Sách đã quét" (bìa, tên, ISBN, ký hiệu, tồn kho).<br>6. Lặp lại bước 4–5 cho từng cuốn; thủ thư có thể xóa từng cuốn hoặc "Xóa tất cả".<br>7. Panel "Xác nhận giao dịch" hiển thị Thời hạn mượn (14 ngày), Hạn trả, Số sách, Phạt cần thu. Thủ thư nhấn "Xác nhận mượn".<br>8. Server (transaction): tạo Loan cho từng bản sao, giảm AvailableCopies, cập nhật bản sao Borrowed, đóng đơn đặt giữ liên quan (nếu có – BR-13).<br>9. Hệ thống hiển thị "Mượn sách thành công, đang in phiếu mượn". |
| Luồng thay thế | [A1] Mượn từ đơn đặt giữ: thủ thư quét bản sao đang được giữ cho đúng độc giả; hệ thống cho phép mượn và đóng đơn (Completed).<br>[A2] Nhấn "Hủy" để xóa phiếu tạm và thẻ đã kiểm tra. |
| Ngoại lệ | [E1] Chưa kiểm tra thẻ mà quét sách: "Hãy kiểm tra thẻ độc giả trước khi quét sách".<br>[E2] Độc giả không đủ điều kiện: hiển thị lý do (ví dụ "Tài khoản nợ phạt 15.000 VNĐ", "Đã mượn tối đa 5/5 cuốn"); khóa nút xác nhận.<br>[E3] Sách hết hoặc đang được người khác giữ: "Sách đã hết hoặc đang được người khác đặt giữ".<br>[E4] Vượt hạn mức: "Độc giả đã mượn 2/5, chỉ được thêm tối đa 3 cuốn".<br>[E5] Phiếu trống khi xác nhận: "Chưa có cuốn sách nào trong phiếu mượn".<br>[E6] Lỗi giao dịch: rollback, không thay đổi dữ liệu. |
| Hậu điều kiện | Các bản ghi Loan (Borrowed) được tạo với DueDate = BorrowDate + 14 ngày; tồn khả dụng giảm tương ứng; phiếu mượn được in. |
| Business Rules | BR-01, BR-02, BR-05, BR-07, BR-09, BR-12, BR-13, BR-38 |
| Yêu cầu liên quan | FR-DESK-01..03 |
| Màn hình giao diện | SCR-12 |

```mermaid
%% file: d12_seq_checkout
sequenceDiagram
  autonumber
  actor L as Thủ thư
  participant C as WPF Client
  participant A as API - LoanService
  participant D as PostgreSQL
  L->>C: Nhập mã thẻ, nhấn Kiểm tra thẻ
  C->>A: GET /api/readers/{code}/eligibility
  A->>D: Đọc user, loans, fines
  A-->>C: Họ tên, đang mượn x/5, nợ phạt, hoặc 409 (BR-07, BR-12)
  loop Mỗi cuốn
    L->>C: Quét barcode
    C->>A: GET /api/books/lookup?barcode=...
    A->>D: Đọc bản sao, trạng thái, đơn giữ
    A-->>C: Thông tin bản sao, client thêm vào phiếu tạm nếu cho mượn được và còn hạn mức
  end
  L->>C: Xác nhận mượn
  C->>A: POST /api/loans {userCode, bookCopyIds}
  A->>D: BEGIN, khóa dòng độc giả, BookCopy theo id tăng dần, đơn giữ, Book
  A->>D: Kiểm tra lại hạn mức và tồn kho
  A->>D: INSERT Loan TX-xxxx, copy = Borrowed, available_copies - n
  A->>D: Reservation Completed nếu mượn từ đơn giữ (BR-13)
  A->>D: Ghi AuditLog, COMMIT
  A-->>C: 201 Created, danh sách phiếu mượn
  C-->>L: Hiện phiếu đã lập (in phiếu chưa hiện thực)
```

*Hình 10: Trình tự mượn sách tại quầy (UC-10)*

```mermaid
%% file: d20_act_checkout
flowchart TD
  A(["Bắt đầu"]) --> B["Nhập mã thẻ, Kiểm tra thẻ"]
  B --> C{"Tài khoản Active,<br/>không nợ phạt,<br/>không quá hạn?"}
  C -- "không" --> X["Hiển thị lý do, khóa nút xác nhận"]
  X --> Z(["Kết thúc"])
  C -- "có" --> D["Quét barcode hoặc ISBN"]
  D --> E{"Bản sao Available hoặc Reserved<br/>cho đúng độc giả,<br/>còn trong hạn mức?"}
  E -- "không" --> F["Báo lỗi 409, không thêm"]
  F --> G
  E -- "có" --> H["Thêm vào phiếu tạm"]
  H --> G{"Còn cuốn khác?"}
  G -- "có" --> D
  G -- "không" --> I["Xác nhận mượn"]
  I --> J["BEGIN, khóa BookCopy và Book, kiểm tra lại điều kiện"]
  J --> K{"Hợp lệ?"}
  K -- "không" --> R["ROLLBACK, 409"]
  R --> Z
  K -- "có" --> L["Tạo Loan, copy = Borrowed,<br/>available_copies - n,<br/>đóng đơn giữ nếu có"]
  L --> M["Ghi AuditLog, COMMIT, in phiếu"]
  M --> Z
```

*Hình 11: Hoạt động mượn sách tại quầy (UC-10)*

### 5.4.11 UC-11: Thực hiện trả sách & Thu phạt

| Tên Use Case | UC-11 – Thực hiện trả sách & Thu phạt (Counter Return & Collect Fine) |
| --- | --- |
| Tác nhân chính | Librarian |
| Tác nhân phụ | Reader |
| Mô tả | Thủ thư nhận sách trả, kiểm tra tình trạng, tự động tính phạt quá hạn/hỏng/mất và thu tiền mặt trực tiếp. |
| Tiền điều kiện | Thủ thư đã đăng nhập.<br>Sách trả có phiếu mượn đang ở trạng thái Borrowed hoặc Overdue. |
| Luồng sự kiện chính | 1. Thủ thư chọn tab "Trả sách", nhập/quét Barcode sách và nhấn "Quét".<br>2. Hệ thống hiển thị độc giả, mã phiếu (TX-xxxx), tên sách, hạn trả và số ngày trễ (nếu có).<br>3. Hệ thống tính "Phạt quá hạn (n ngày × 5.000 ₫)" và "Tổng thu" (BR-05).<br>4. Thủ thư kiểm tra tình trạng sách và chọn "Tốt (Good)".<br>5. Nếu có tiền phạt: thủ thư thu tiền mặt và tích "Đã thu tiền mặt".<br>6. Thủ thư nhấn "Xác nhận trả sách".<br>7. Server (transaction): cập nhật ReturnDate, đổi trạng thái Loan, tăng AvailableCopies, tạo/cập nhật Fine (Paid hoặc Unpaid), ghi Audit Log thu phạt.<br>8. Hệ thống hiển thị "Trả sách thành công, đã cập nhật tồn kho" và hỗ trợ in biên nhận. |
| Luồng thay thế | [A1] Sách hỏng/mất: thủ thư chọn "Hỏng (Damaged)" hoặc "Mất (Lost)"; hệ thống cộng "Đền bù = 100% giá sách + 20.000 ₫" vào tổng thu (BR-06); bản sao chuyển Withdrawn, không cộng tồn khả dụng (BR-18).<br>[A2] Trả đúng hạn, tình trạng tốt: tổng thu 0 ₫, thủ thư nhấn "Xác nhận trả sách" ngay. |
| Ngoại lệ | [E1] Barcode không tồn tại/không có phiếu mượn: 404 "Không tìm thấy phiếu mượn".<br>[E2] Chưa thu tiền: vẫn cho trả sách nhưng Fine giữ Unpaid; độc giả bị khóa mượn mới (BR-05, BR-16).<br>[E3] Nút "Xác nhận trả sách" bị vô hiệu hóa khi chưa quét sách.<br>[E4] Lỗi giao dịch: rollback. |
| Hậu điều kiện | Phiếu mượn chuyển Returned; ReturnDate được ghi; bản sao Available (nếu Good) hoặc Withdrawn (nếu Damaged/Lost); Fine được tạo và ghi nhận thanh toán nếu đã thu tiền. |
| Business Rules | BR-05, BR-06, BR-09, BR-16, BR-17, BR-18, BR-36, BR-38 |
| Yêu cầu liên quan | FR-DESK-04..07 |
| Màn hình giao diện | SCR-13 |

```mermaid
%% file: d13_seq_return
sequenceDiagram
  autonumber
  actor L as Thủ thư
  participant C as WPF Client
  participant A as API - LoanService
  participant D as PostgreSQL
  L->>C: Quét barcode sách trả
  C->>A: GET /api/loans/by-barcode/{barcode}
  A->>D: Tìm Loan Borrowed hoặc Overdue theo barcode
  A-->>C: Độc giả, hạn trả, số ngày trễ, phạt tạm tính và đền bù (BR-05, BR-06, BR-17)
  L->>C: Chọn tình trạng Tốt, Hỏng hoặc Mất
  C->>C: Tính tổng thu theo tình trạng đã chọn
  L->>C: Xác nhận trả sách, tích Đã thu tiền mặt nếu có thu
  C->>A: POST /api/loans/{id}/return {condition, cashCollected}
  A->>D: BEGIN, Loan = Returned, ghi ReturnDate
  alt Tình trạng Tốt
    A->>D: copy = Available, available_copies + 1
  else Hỏng hoặc Mất
    A->>D: copy = Withdrawn, không cộng tồn (BR-18)
  end
  opt Có phạt quá hạn hoặc đền bù
    A->>D: INSERT Fine mỗi loại (Overdue, Damaged, Lost): Paid nếu cashCollected, ngược lại Unpaid (BR-16)
  end
  A->>D: Ghi AuditLog, COMMIT
  A-->>C: 200 OK, phiếu đã trả và khoản phạt
  opt Chưa thu tại quầy, thu sau
    C->>A: PUT /api/fines/{id}/collect
    A->>D: Fine = Paid, PaidAt, CollectedBy (BR-16)
  end
```

*Hình 12: Trình tự trả sách và thu phạt (UC-11)*

```mermaid
%% file: d21_act_return
flowchart TD
  A(["Bắt đầu"]) --> B["Quét barcode sách trả"]
  B --> C{"Có Loan Borrowed<br/>hoặc Overdue?"}
  C -- "không" --> X["404 Không tìm thấy phiếu mượn"]
  C -- "có" --> D["Hiển thị độc giả, hạn trả, số ngày trễ<br/>Thủ thư chọn tình trạng"]
  D --> E{"Tình trạng?"}
  E -- "Tốt" --> G["Phạt = ngày trễ x FineRate"]
  E -- "Hỏng hoặc Mất" --> H["Phạt = ngày trễ x FineRate<br/>+ 100% giá + 20.000"]
  G --> I["BEGIN, Loan = Returned, ghi ReturnDate"]
  H --> I
  I --> K{"Tình trạng Tốt?"}
  K -- "có" --> L["copy = Available<br/>available_copies + 1"]
  K -- "không" --> M["copy = Withdrawn<br/>không cộng tồn"]
  L --> N{"Tổng thu lớn hơn 0?"}
  M --> N
  N -- "không" --> Q["COMMIT, in biên nhận"]
  N -- "có" --> O["Tạo Fine Unpaid"]
  O --> P{"Đã thu tiền mặt?"}
  P -- "có" --> S["Fine = Paid<br/>PaidAt, CollectedBy"]
  P -- "không" --> T["Fine giữ Unpaid<br/>độc giả bị khóa mượn mới"]
  S --> Q
  T --> Q
  X --> Z(["Kết thúc"])
  Q --> Z
```

*Hình 13: Hoạt động trả sách và thu phạt (UC-11)*

### 5.4.12 UC-12: Gia hạn mượn sách online

| Tên Use Case | UC-12 – Gia hạn mượn sách online (Renew Loan Online) |
| --- | --- |
| Tác nhân chính | Reader |
| Tác nhân phụ | – |
| Mô tả | Độc giả tự gia hạn thời gian mượn thêm 7 ngày ngay trên ứng dụng. |
| Tiền điều kiện | Độc giả đã đăng nhập và đang có sách ở trạng thái Borrowed. |
| Luồng sự kiện chính | 1. Độc giả chọn "Đang mượn & lịch sử" → tab "Đang mượn".<br>2. Hệ thống liệt kê: Sách, Ngày mượn, Hạn trả, Gia hạn (x / 1) và nút "Gia hạn".<br>3. Độc giả nhấn "Gia hạn" ở cuốn muốn gia hạn.<br>4. Client gửi POST /api/loans/{id}/renew.<br>5. Server kiểm tra BR-03: RenewCount < 1, chưa quá hạn, không nợ phạt, chưa có người đặt giữ.<br>6. Server cập nhật DueDate += 7 ngày, RenewCount = 1.<br>7. Hệ thống hiển thị "Gia hạn thành công · hạn mới dd/MM" và cập nhật dòng. |
| Luồng thay thế | [A1] Nút "Gia hạn" bị vô hiệu hóa sẵn khi lượt mượn đã quá hạn hoặc đã gia hạn. |
| Ngoại lệ | [E1] Đã quá hạn hoặc hết lượt: "Lượt mượn đã quá hạn hoặc đã dùng hết lượt gia hạn (tối đa 1 lần)".<br>[E2] Có người khác đặt giữ đầu sách: Server trả 409 và từ chối gia hạn.<br>[E3] Độc giả nợ phạt: Server trả 409. |
| Hậu điều kiện | DueDate tăng 7 ngày; RenewCount tăng 1. |
| Business Rules | BR-03, BR-05 |
| Yêu cầu liên quan | FR-REN-01 |
| Màn hình giao diện | SCR-08 |

```mermaid
%% file: d14_seq_renew
sequenceDiagram
  autonumber
  actor R as Độc giả
  participant C as WPF Client
  participant A as API - LoanService
  participant D as PostgreSQL
  R->>C: Nhấn Gia hạn ở lượt mượn
  C->>A: POST /loans/{id}/renew
  A->>D: Khóa dòng Loan, đọc RenewCount, DueDate, Fine, Reservation
  alt Đủ 4 điều kiện BR-03
    A->>D: DueDate + 7 ngày, RenewCount = 1
    A-->>C: 200 OK, hạn mới
  else Không đủ điều kiện
    A-->>C: 409 RENEWAL_LIMIT_REACHED / LOAN_OVERDUE / BOOK_RESERVED_BY_OTHERS, không đổi dữ liệu
  end
```

*Hình 14: Trình tự gia hạn (UC-12)*

### 5.4.13 UC-13: Quản lý danh mục sách & Kho

| Tên Use Case | UC-13 – Quản lý danh mục sách & Kho (Manage Book Catalog & Stock) |
| --- | --- |
| Tác nhân chính | Librarian |
| Tác nhân phụ | – |
| Mô tả | Thủ thư quản lý đầu sách, bản sao vật lý và tồn kho: thêm sách, sửa thông tin, nhập thêm bản sao, import/export Excel. |
| Tiền điều kiện | Thủ thư đã đăng nhập. |
| Luồng sự kiện chính | 1. Thủ thư chọn "Quản lý kho sách".<br>2. Hệ thống hiển thị thống kê (Tổng bản sao, Khả dụng, Đang mượn/giữ, Hỏng/Mất) và bảng sách (tên, ISBN, thể loại, tổng, khả dụng, trạng thái) với bộ lọc Tên/ISBN/Tác giả, Thể loại, Tồn kho.<br>3. Thủ thư nhấn "Thêm sách mới"; hệ thống mở biểu mẫu Thêm sách.<br>4. Thủ thư nhập hoặc quét ISBN và nhấn "Tra cứu". Nếu ISBN đã có, hệ thống tự điền thông tin thư mục (khóa chỉnh sửa) và chỉ cho nhập thông tin bản sao (BR-20).<br>5. Thủ thư nhập Tên sách *, Tác giả *, Thể loại *, Nhà xuất bản, Năm XB, Giá, Ký hiệu; tải ảnh bìa (≤ 5 MB).<br>6. Thủ thư nhập "Bản sao vật lý": Số bản nhập *, Tình trạng (Tốt/Hỏng nhẹ), Tầng, Kệ, Barcode bắt đầu; nhập Mô tả.<br>7. Thủ thư nhấn "Lưu dữ liệu".<br>8. Server lưu đầu sách, sinh các bản sao với mã vạch liên tiếp, tính lại TotalCopies, AvailableCopies và trạng thái; hiển thị "Đã thêm sách mới … với n bản sao". |
| Luồng thay thế | [A1] Sửa sách: nhấn "Sửa" trên dòng sách; biểu mẫu nạp sẵn dữ liệu; trường "Số bản nhập thêm" mặc định 0.<br>[A2] Thêm thể loại mới: chọn "＋ Thêm thể loại mới…" và nhập tên.<br>[A3] Import Excel: nhấn "Import Excel", chọn file .xlsx/.xls/.csv (≤ 10 MB); hệ thống hiển thị kết quả từng dòng (Hợp lệ/Thiếu ISBN…); nhấn "Nhập dữ liệu" để lưu các dòng hợp lệ; có nút "Tải file mẫu".<br>[A4] Export: nhấn "Export", chọn định dạng (Excel/CSV), phạm vi (theo bộ lọc/toàn bộ), cột dữ liệu và nhấn "Xuất file".<br>[A5] Thêm bản sao cho sách đã có: nhập ISBN đã tồn tại → "Đã thêm n bản sao cho …". |
| Ngoại lệ | [E1] Thiếu trường bắt buộc: lỗi tại ô nhập, thông báo "Thiếu thông tin – Vui lòng kiểm tra các trường bắt buộc".<br>[E2] ISBN trùng khi thêm mới: "ISBN đã tồn tại. Hãy dùng 'Tra cứu' để thêm bản sao".<br>[E3] ISBN không có trong CSDL khi tra cứu: "Không tìm thấy ISBN này trong CSDL. Hãy nhập đầy đủ thông tin thư mục".<br>[E4] Ảnh > 5 MB: "Ảnh vượt quá 5 MB".<br>[E5] Dòng import lỗi: bị bỏ qua và thông báo số dòng lỗi. |
| Hậu điều kiện | Dữ liệu đầu sách và bản sao được cập nhật; trạng thái sách được tính lại theo BR-08; thao tác ghi Audit Log. |
| Business Rules | BR-08, BR-09, BR-19, BR-20, BR-21, BR-22, BR-23, BR-36 |
| Yêu cầu liên quan | FR-BOOK-01..08 |
| Màn hình giao diện | SCR-15, SCR-16 |

```mermaid
%% file: d15_seq_import
sequenceDiagram
  autonumber
  actor L as Thủ thư
  participant C as WPF Client
  participant A as API - InventoryService
  participant D as PostgreSQL
  L->>C: Chọn file xlsx, xls hoặc csv
  C->>A: POST /api/books/import (mode=preview, chưa triển khai)
  A->>A: Kiểm tra dung lượng tối đa 10 MB, cột bắt buộc
  A->>D: Kiểm tra ISBN, thể loại, tác giả từng dòng
  A-->>C: Kết quả từng dòng, Hợp lệ hoặc lỗi (BR-23)
  L->>C: Nhấn Nhập dữ liệu
  C->>A: POST /api/books/import (mode=commit, chưa triển khai)
  A->>D: BEGIN, tạo hoặc cập nhật đầu sách, sinh bản sao và barcode
  A->>D: Tính lại total, available, ghi AuditLog INVENTORY_IMPORT, COMMIT
  A-->>C: Số dòng nhập thành công, số dòng bị bỏ qua
```

*Hình 15: Trình tự import Excel (UC-13)*

```mermaid
%% file: d23_act_inventory
flowchart TD
  A(["Thủ thư mở Quản lý kho sách"]) --> B{"Chọn thao tác"}
  B -- "Thêm sách" --> C["Nhập hoặc quét ISBN, Tra cứu"]
  C --> D{"ISBN đã tồn tại?"}
  D -- "có" --> E["Tự điền thông tin, chỉ nhập thêm bản sao"]
  D -- "không" --> F["Nhập thông tin thư mục, ảnh bìa"]
  E --> G["Nhập số bản, tình trạng, tầng, kệ, barcode bắt đầu"]
  F --> G
  G --> H{"Dải barcode trùng<br/>hoặc không hợp lệ?"}
  H -- "có" --> I["Báo lỗi, không tạo dữ liệu"]
  H -- "không" --> J["Lưu, sinh bản sao,<br/>tính lại total, available, trạng thái"]
  B -- "Import Excel" --> K["Chọn file tối đa 10 MB"]
  K --> L["Xem trước kết quả từng dòng"]
  L --> M["Nhập các dòng hợp lệ, bỏ dòng lỗi"]
  M --> J
  B -- "Xóa sách" --> N{"Đã có lịch sử mượn?"}
  N -- "có" --> O["Vô hiệu hóa is_active = false"]
  N -- "không" --> P["Xóa vật lý"]
  J --> Q["Ghi AuditLog"]
  O --> Q
  P --> Q
```

*Hình 16: Hoạt động quản lý kho và import (UC-13)*

### 5.4.14 UC-14: Báo cáo thống kê & Dashboard

| Tên Use Case | UC-14 – Báo cáo thống kê & Dashboard (View Analytics & Reports) |
| --- | --- |
| Tác nhân chính | Librarian, Admin |
| Tác nhân phụ | – |
| Mô tả | Hiển thị chỉ số KPI hoạt động của thư viện, biểu đồ và xuất báo cáo PDF/Excel. |
| Tiền điều kiện | Đăng nhập bằng tài khoản Librarian hoặc Admin. |
| Luồng sự kiện chính | 1. Người dùng chọn "Tổng quan" (dashboard) hoặc "Báo cáo" trên sidebar.<br>2. Dashboard thủ thư hiển thị: lượt mượn/trả hôm nay, đơn giữ chờ xác nhận, sách quá hạn, bảng đơn chờ, bảng sách sắp hết kho. Dashboard Admin hiển thị: số người dùng, tài khoản bị khóa, phạt thu tháng này, lượt mượn tháng này, biểu đồ lượt mượn theo tháng, hoạt động gần đây.<br>3. Tại "Báo cáo", người dùng chọn kỳ: 3 tháng gần nhất, 6 tháng gần nhất, Năm nay.<br>4. Client gọi GET /api/reports/summary?range=Last3Months\|Last6Months\|ThisYear (cùng nhóm /reports/loan-trend, /top-books, /overdue, /fine-revenue).<br>5. Hệ thống hiển thị: KPI (Lượt mượn tháng này, Sách quá hạn, Doanh thu phạt, kèm so sánh kỳ trước), biểu đồ "Xu hướng mượn trả", "Sách mượn nhiều nhất", bảng "Sách quá hạn", biểu đồ "Doanh thu phạt".<br>6. Người dùng nhấn "Xuất PDF" hoặc "Xuất Excel"; chọn Định dạng, Phạm vi, Nội dung (Biểu đồ, Sách quá hạn, Doanh thu phạt, Top sách) và nhấn "Xuất file".<br>7. Hệ thống tạo file và tải xuống. |
| Luồng thay thế | [A1] Nhấn vào thao tác nhanh (Mượn sách, Trả sách, Thêm sách mới, Xem báo cáo…) để điều hướng. |
| Ngoại lệ | [E1] Kỳ không có dữ liệu: biểu đồ rỗng, KPI = 0.<br>[E2] Lỗi tạo file: thông báo lỗi, cho phép thử lại. |
| Hậu điều kiện | Biểu đồ/báo cáo được hiển thị hoặc file báo cáo được tạo. |
| Business Rules | BR-05, BR-36 |
| Yêu cầu liên quan | FR-RPT-01..05 |
| Màn hình giao diện | SCR-11, SCR-17, SCR-18 |

### 5.4.15 UC-15: Cấu hình hệ thống & Audit Log

| Tên Use Case | UC-15 – Cấu hình hệ thống & Audit Log (System Config & Audit Log) |
| --- | --- |
| Tác nhân chính | Admin |
| Tác nhân phụ | SMTP Email Server |
| Mô tả | Admin điều chỉnh tham số nghiệp vụ, cấu hình SMTP và tra cứu nhật ký thao tác. |
| Tiền điều kiện | Đăng nhập bằng tài khoản Admin. |
| Luồng sự kiện chính | 1. Admin chọn "Cấu hình & Audit log".<br>2. Tab "Tham số nghiệp vụ": Số sách mượn tối đa (5), Số ngày mượn mặc định (14), Đơn giá phạt ₫/ngày (5000), Giờ giữ chỗ (72).<br>3. Admin chỉnh giá trị và nhấn "Cập nhật cấu hình"; hệ thống báo "Đã cập nhật cấu hình".<br>4. Tab "Email SMTP": SMTP Server (smtp.gmail.com), Port (587), Email gửi, App Password (ẩn).<br>5. Admin nhấn "Lưu" → "Đã lưu SMTP"; nhấn "Gửi email thử" → hệ thống gửi email thử qua cấu hình mới.<br>6. Tab "Audit log": bảng Thời gian, Người dùng, Hành động, Đối tượng.<br>7. Hệ thống ghi Audit Log cho mọi thay đổi cấu hình. |
| Luồng thay thế | [A1] Từ thông báo "Gửi email SMTP thất bại", Admin được điều hướng thẳng tới tab Email SMTP. |
| Ngoại lệ | [E1] Giá trị không hợp lệ (không phải số dương): từ chối và báo lỗi tại ô nhập.<br>[E2] Gửi email thử thất bại: hiển thị lỗi kết nối SMTP. |
| Hậu điều kiện | Cấu hình mới có hiệu lực cho giao dịch tiếp theo; Audit Log được truy xuất. |
| Business Rules | BR-11, BR-35, BR-36 |
| Yêu cầu liên quan | FR-CFG-01..03 |
| Màn hình giao diện | SCR-20 |

### 5.4.16 UC-16: Xác nhận / Từ chối đơn đặt giữ

| Tên Use Case | UC-16 – Xác nhận / Từ chối đơn đặt giữ (Review Reservation Requests) |
| --- | --- |
| Tác nhân chính | Librarian |
| Tác nhân phụ | Reader |
| Mô tả | Thủ thư xem các đơn đặt giữ do độc giả gửi lên và xác nhận giữ sách hoặc từ chối. |
| Tiền điều kiện | Thủ thư đã đăng nhập.<br>Có đơn đặt giữ ở trạng thái Pending. |
| Luồng sự kiện chính | 1. Thủ thư chọn "Mượn / Trả" → tab "Đơn đặt giữ" (hoặc bấm vào thông báo "6 đơn đặt giữ chờ xác nhận").<br>2. Hệ thống hiển thị bảng: Mã, Độc giả, Sách, Còn lại, Trạng thái (Chờ xác nhận/Đã xác nhận/Đã từ chối), Thao tác.<br>3. Thủ thư nhấn "Xác nhận" ở một đơn.<br>4. Server cập nhật Status = Confirmed, ghi ConfirmedBy, ConfirmedAt, tạo thông báo cho độc giả.<br>5. Hệ thống hiển thị "Đã xác nhận giữ sách cho <độc giả>". |
| Luồng thay thế | [A1] Từ chối: thủ thư nhấn "Từ chối"; Server đặt Status = Rejected, bản sao về Available, AvailableCopies tăng 1; hệ thống báo "Đã từ chối đơn RS-xxxx, sách trả về kho". |
| Ngoại lệ | [E1] Đơn đã bị hủy/hết hạn trước khi xử lý: Server trả 409, làm mới danh sách.<br>[E2] Không có đơn: "Không có đơn đặt giữ – Các đơn mới sẽ xuất hiện ở đây". |
| Hậu điều kiện | Đơn chuyển Confirmed hoặc Rejected; nếu Rejected, tồn kho được hoàn; độc giả nhận thông báo. |
| Business Rules | BR-04, BR-09, BR-14, BR-25 |
| Yêu cầu liên quan | FR-RES-05 |
| Màn hình giao diện | SCR-14, SCR-11 |

```mermaid
%% file: d22_act_reservation
flowchart TD
  A(["Độc giả đặt giữ"]) --> B{"Active, không nợ phạt,<br/>N lớn hơn hoặc bằng 1,<br/>chưa có đơn cho đầu sách này?"}
  B -- "không" --> X["409, từ chối"]
  B -- "có" --> C["Khóa bản sao, tạo Reservation Pending,<br/>copy = Reserved, available - 1,<br/>email tiếp nhận"]
  C --> D{"Xử lý trong ReserveHours"}
  D -- "Reader hủy" --> E["Cancelled, copy = Available, available + 1"]
  D -- "Thủ thư từ chối" --> F["Rejected, copy = Available, available + 1,<br/>thông báo độc giả"]
  D -- "Thủ thư xác nhận" --> G["Confirmed, thông báo độc giả"]
  D -- "Quá hạn" --> H["Expired bởi job, hoàn tồn, thông báo"]
  G --> I{"Trong ReserveHours?"}
  I -- "Độc giả đến nhận" --> J["Lập phiếu mượn, Completed,<br/>copy Reserved thành Borrowed"]
  I -- "Quá hạn" --> H
  G -- "Reader hủy" --> E
```

*Hình 17: Hoạt động vòng đời đơn đặt giữ (UC-06, UC-07, UC-16, UC-20)*

### 5.4.17 UC-17: Xem & Quản lý thông báo

| Tên Use Case | UC-17 – Xem & Quản lý thông báo (View & Manage Notifications) |
| --- | --- |
| Tác nhân chính | Reader, Librarian, Admin |
| Tác nhân phụ | – |
| Mô tả | Người dùng xem thông báo trong ứng dụng, đánh dấu đã đọc và điều hướng tới màn hình liên quan. |
| Tiền điều kiện | Người dùng đã đăng nhập. |
| Luồng sự kiện chính | 1. Người dùng nhấn biểu tượng chuông trên Topbar (kèm số chưa đọc).<br>2. Ngăn "Thông báo" trượt ra bên phải, hiển thị "n chưa đọc", tab "Tất cả (n)" và "Chưa đọc (n)".<br>3. Mỗi thông báo hiển thị biểu tượng theo mức, tiêu đề, nội dung, thời gian; thông báo lỗi có nhãn "Quan trọng".<br>4. Người dùng nhấn một thông báo.<br>5. Hệ thống đánh dấu đã đọc, đóng ngăn và điều hướng tới màn hình liên quan (ví dụ tab Tiền phạt, tab Đơn đặt giữ, cấu hình SMTP). |
| Luồng thay thế | [A1] Nhấn "Đọc tất cả" để đánh dấu toàn bộ đã đọc.<br>[A2] Chuyển tab "Chưa đọc" để chỉ xem thông báo chưa đọc.<br>[A3] Nhấn Esc hoặc nút Quay lại để đóng ngăn. |
| Ngoại lệ | [E1] Không có thông báo: "Không có thông báo – Bạn đã xem hết thông báo". |
| Hậu điều kiện | Thông báo được đánh dấu đã đọc; số chưa đọc trên chuông giảm tương ứng. |
| Business Rules | BR-25 |
| Yêu cầu liên quan | FR-NTF-01, FR-NTF-02 |
| Màn hình giao diện | SCR-21 |

### 5.4.18 UC-18: Quản lý hồ sơ cá nhân & Đổi mật khẩu

| Tên Use Case | UC-18 – Quản lý hồ sơ cá nhân & Đổi mật khẩu (Manage Profile & Password) |
| --- | --- |
| Tác nhân chính | Reader, Librarian, Admin |
| Tác nhân phụ | – |
| Mô tả | Người dùng xem, cập nhật hồ sơ cá nhân và đổi mật khẩu. |
| Tiền điều kiện | Người dùng đã đăng nhập. |
| Luồng sự kiện chính | 1. Reader chọn "Tài khoản" trên sidebar; Librarian/Admin chọn "Hồ sơ cá nhân" từ menu người dùng (mở hộp thoại).<br>2. Hệ thống hiển thị Họ tên, Email, SĐT, Thẻ SV/CCCD (Reader) hoặc Họ tên, Email, Mật khẩu mới (nhân viên).<br>3. Người dùng chỉnh thông tin và nhấn "Lưu thay đổi"; hệ thống báo "Đã lưu hồ sơ".<br>4. Đổi mật khẩu (Reader): nhập Mật khẩu hiện tại, Mật khẩu mới, Nhập lại và nhấn "Cập nhật"; hệ thống báo "Đã đổi mật khẩu". |
| Luồng thay thế | [A1] Nhấn "Hủy" ở hộp thoại hồ sơ để đóng mà không lưu. |
| Ngoại lệ | [E1] Mật khẩu hiện tại sai.<br>[E2] Mật khẩu mới < 8 ký tự hoặc nhập lại không khớp.<br>[E3] Email mới đã được dùng bởi tài khoản khác. |
| Hậu điều kiện | Hồ sơ hoặc mật khẩu được cập nhật. |
| Business Rules | BR-26, BR-27 |
| Yêu cầu liên quan | FR-ACC-01, FR-ACC-02 |
| Màn hình giao diện | SCR-10, SCR-22 |

### 5.4.19 UC-19: Theo dõi sách đang mượn, lịch sử & tiền phạt

| Tên Use Case | UC-19 – Theo dõi sách đang mượn, lịch sử & tiền phạt (Track Loans, History & Fines) |
| --- | --- |
| Tác nhân chính | Reader |
| Tác nhân phụ | – |
| Mô tả | Độc giả xem trang chủ cá nhân, sách đang mượn, lịch sử mượn trả và các khoản phạt. |
| Tiền điều kiện | Độc giả đã đăng nhập. |
| Luồng sự kiện chính | 1. Độc giả đăng nhập; Trang chủ hiển thị thống kê (Sách đang mượn x/5, Đơn đặt giữ còn hiệu lực, Nợ phạt), thao tác nhanh, bảng "Sắp đến hạn trả" và danh sách "Sách mới nhập".<br>2. Độc giả chọn "Đang mượn & lịch sử".<br>3. Tab "Đang mượn": Sách, Ngày mượn, Hạn trả (nhãn Quá hạn nếu có), Gia hạn x/1.<br>4. Tab "Lịch sử": Sách, Mượn, Trả, Phạt, Trạng thái (Đã trả/Quá hạn) và nút "Đánh giá".<br>5. Tab "Tiền phạt": Mã khoản phạt, Lý do, Số tiền, Trạng thái (Đã thanh toán/Chưa thu); ghi chú "Thanh toán tiền mặt tại quầy thủ thư". |
| Luồng thay thế | [A1] Nhấn tên sách để xem chi tiết; nhấn "Gia hạn" → UC-12; nhấn "Đánh giá" → UC-09. |
| Ngoại lệ | [E1] Không có dữ liệu: hiển thị trạng thái rỗng tương ứng. |
| Hậu điều kiện | Thông tin được hiển thị; không thay đổi dữ liệu. |
| Business Rules | BR-03, BR-05, BR-16, BR-17 |
| Yêu cầu liên quan | FR-LOAN-01..04 |
| Màn hình giao diện | SCR-04, SCR-08 |

### 5.4.20 UC-20: Xử lý tự động theo lịch

| Tên Use Case | UC-20 – Xử lý tự động theo lịch (Scheduled System Jobs) |
| --- | --- |
| Tác nhân chính | System (Scheduler) |
| Tác nhân phụ | SMTP Email Server |
| Mô tả | Các tác vụ nền định kỳ: hết hạn đặt giữ, đánh dấu quá hạn, gửi email/thông báo nhắc. |
| Tiền điều kiện | Scheduler (hosted service) đang chạy; SMTP đã được cấu hình. |
| Luồng sự kiện chính | 1. Job "Hết hạn đặt giữ" (mỗi 10 phút): tìm Reservation Pending/Confirmed có ExpirationDate < now, đặt Expired, bản sao về Available, tăng AvailableCopies, tạo thông báo cho độc giả.<br>2. Job "Nhắc đơn sắp hết hạn": đơn còn ≤ 12 giờ (job chạy mỗi giờ) → gửi email + thông báo "Đơn đặt giữ sắp hết hạn".<br>3. Job "Nhắc trả sách" (hằng ngày 08:00): phiếu còn ≤ 2 ngày đến hạn → gửi email + thông báo "Sắp đến hạn trả".<br>4. Job "Đánh dấu quá hạn" (hằng ngày 01:00): Loan DueDate < now chưa trả → Overdue; tính phạt tạm; gửi thông báo quá hạn/nợ phạt cho độc giả và tổng hợp cho thủ thư.<br>5. Job "Sao lưu" (02:00 hằng ngày): sao lưu CSDL và ghi thông báo "Sao lưu dữ liệu hoàn tất" cho Admin. |
| Luồng thay thế | – |
| Ngoại lệ | [E1] SMTP lỗi: ghi log, tạo thông báo "Gửi email SMTP thất bại" cho Admin, thử lại theo lịch.<br>[E2] Job thất bại giữa chừng: rollback transaction của bản ghi đang xử lý và tiếp tục bản ghi khác. |
| Hậu điều kiện | Dữ liệu và thông báo được cập nhật theo quy tắc nghiệp vụ. |
| Business Rules | BR-04, BR-09, BR-11, BR-17, BR-25 |
| Yêu cầu liên quan | FR-RES-06, FR-NTF-03, FR-JOB-01 |
| Màn hình giao diện | – |

```mermaid
%% file: d16_seq_jobs
sequenceDiagram
  autonumber
  participant T as Scheduler - Hosted Service
  participant S as Service Layer
  participant D as PostgreSQL
  participant M as SMTP Server
  loop Mỗi 10 phút - ExpireReservationsJob
    T->>S: Quét đơn Pending hoặc Confirmed quá hạn
    S->>D: Reservation = Expired, copy = Available, available_copies + 1
    S->>D: Tạo Notification cho độc giả
  end
  loop Hằng ngày 01:00 - MarkOverdueJob
    T->>S: Quét Loan Borrowed có DueDate nhỏ hơn hôm nay
    S->>D: Loan = Overdue, tính phạt tạm
    S->>D: Tạo Notification cho độc giả và thủ thư
  end
  loop Nhắc hạn - DueReminderJob 08:00, ReservationExpiryReminderJob mỗi giờ
    T->>S: Tìm phiếu còn 2 ngày hoặc đơn còn dưới 12 giờ
    S->>M: Gửi email nhắc
    alt SMTP lỗi
      S->>D: Ghi log, Notification cảnh báo cho Admin
    end
  end
```

*Hình 18: Trình tự các tác vụ nền (UC-20)*

## 5.5 Quan hệ giữa các Use Case

| Quan hệ | Loại | Giải thích |
| --- | --- | --- |
| UC-06 → UC-05 | «include» | Đặt giữ sách bắt đầu từ việc tra cứu và chọn sách trong danh mục. |
| UC-10 → Kiểm tra thẻ độc giả | «include» | Mọi phiếu mượn đều phải kiểm tra thẻ hợp lệ trước (BR-12). |
| UC-11 → UC-10 | «extend» | Trả sách kết thúc phiếu mượn do UC-10 tạo ra. |
| UC-16 → UC-06 | «extend» | Đơn đặt giữ phát sinh từ UC-06 được thủ thư xử lý ở UC-16. |
| UC-13 → Import/Export Excel | «extend» | Nhập/xuất dữ liệu kho là mở rộng tùy chọn của quản lý kho. |
| UC-14 → Xuất báo cáo | «extend» | Xuất PDF/Excel là mở rộng của xem báo cáo. |
| UC-09, UC-12 → UC-19 | «extend» | Đánh giá và gia hạn được khởi tạo từ màn hình theo dõi sách mượn. |

---
<sub>[← 4. Quy tắc nghiệp vụ](04-quy-tac-nghiep-vu.md) | [6. Yêu cầu chức năng →](06-yeu-cau-chuc-nang.md)</sub>
