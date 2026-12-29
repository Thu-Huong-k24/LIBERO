# Hướng dẫn sử dụng LIBERO

Tài liệu dành cho người dùng phần mềm quản lý thư viện LIBERO: **Độc giả**, **Thủ thư** và **Quản trị viên**. Việc cài đặt nằm ở [README](../README.md) và [RUN_GUIDE](RUN_GUIDE.md).

Ảnh minh họa chụp với dữ liệu demo, giao diện tối. Đổi sáng/tối bằng nút mặt trăng/mặt trời ở góc trên bên phải.

## 1. Bắt đầu

### 1.1. Đăng nhập

![Màn hình đăng nhập](user-guide/login.png)

1. Nhập **email hoặc tên đăng nhập** và **mật khẩu**.
2. Bấm **Đăng nhập**. Menu hiển thị theo vai trò của tài khoản.

*Ghi nhớ đăng nhập* chỉ lưu tên đăng nhập trên máy, không lưu mật khẩu. Đừng chọn ô này trên máy dùng chung.

**Nhập sai mật khẩu 5 lần liên tiếp thì tài khoản bị khóa.** Chỉ Quản trị viên mở khóa được.

Khung bên trái cho biết giờ mở cửa thư viện.

### 1.2. Đăng ký tài khoản độc giả

Chọn tab **Đăng ký** và điền:

| Ô | Quy định |
|---|---|
| Họ tên | Bắt buộc |
| Email | Bắt buộc, đúng định dạng, tối đa 100 ký tự, chưa ai dùng |
| Số điện thoại | Không bắt buộc; 9–15 chữ số, không có dấu `+` hay khoảng trắng |
| Số CCCD / Mã thẻ sinh viên | Bắt buộc, chỉ gồm chữ và số, chưa ai dùng |
| Mật khẩu | Tối thiểu 8 ký tự, nhập lại phải khớp |

Sau khi tạo, hệ thống cấp **mã người dùng**. Đây cũng là mã thẻ để mượn sách tại quầy.

### 1.3. Quên mật khẩu

1. Bấm **Quên mật khẩu?**, nhập email đã đăng ký, bấm **Gửi mã OTP**.
2. Nhập mã 6 chữ số nhận qua email, bấm **Xác thực**. Mã có hiệu lực 5 phút và chỉ dùng một lần.
3. Nhập mật khẩu mới hai lần, bấm **Lưu mật khẩu**.

Chức năng này cần thư viện đã cấu hình máy chủ email (mục 4.3).

### 1.4. Thông báo và đăng xuất

Biểu tượng chuông hiển thị số thông báo chưa đọc. Đăng xuất bằng nút **Đăng xuất** ở cuối menu.

## 2. Dành cho Độc giả

![Trang chủ độc giả](user-guide/reader-home.png)

Trang chủ cho biết số sách đang mượn, sách sắp đến hạn, sách quá hạn và đơn đặt giữ còn hiệu lực.

### 2.1. Tìm sách

![Tra cứu sách](user-guide/reader-browse.png)

1. Vào **Tra cứu sách**.
2. Gõ tên sách, tác giả, ISBN hoặc ký hiệu. Tiếng Việt không dấu vẫn tìm được.
3. Lọc thêm theo **Thể loại** hoặc **Tình trạng**; bấm **Xóa bộ lọc** để trở lại.

| Trạng thái | Ý nghĩa |
|---|---|
| Sẵn sàng | Còn hơn 3 bản |
| Còn ít | Còn 1–3 bản |
| Hết sách | Không còn bản nào |

### 2.2. Đặt giữ sách

![Chi tiết sách](user-guide/reader-detail.png)

1. Mở chi tiết cuốn sách.
2. Bấm **Đặt giữ sách (72 giờ)**, rồi bấm **Đặt giữ** để xác nhận.
3. Theo dõi đơn ở mục **Sách đã đặt giữ**.

![Sách đã đặt giữ](user-guide/reader-reservations.png)

Đơn mới ở trạng thái **Chờ xác nhận**. Đến quầy nhận sách trong **72 giờ**, quá hạn đơn tự hủy. Muốn bỏ đơn thì bấm **Hủy đặt**.

Không đặt giữ được khi: sách đã hết, bạn còn nợ phạt, tài khoản bị khóa, hoặc bạn đã có đơn đang mở cho chính cuốn đó.

### 2.3. Mượn, gia hạn và tiền phạt

Mượn sách được thực hiện **tại quầy**: đưa mã thẻ cho thủ thư. Mặc định được mượn tối đa **5 cuốn**, thời hạn **14 ngày**.

Vào **Đang mượn & lịch sử** để xem sách đang mượn, lịch sử và tiền phạt.

**Gia hạn:** bấm **Gia hạn** để thêm 7 ngày. Mỗi lượt mượn chỉ gia hạn một lần, và chỉ khi sách chưa quá hạn, bạn không nợ phạt, chưa có người khác đặt giữ cuốn đó.

**Tiền phạt** (mức mặc định, thư viện có thể thay đổi):

| Trường hợp | Số tiền |
|---|---|
| Trả trễ | 5.000 ₫ / cuốn / ngày lịch |
| Làm mất hoặc hỏng sách | 100% giá sách + 20.000 ₫ phí xử lý |

Tiền phạt nộp **bằng tiền mặt tại quầy**. Còn nợ phạt thì không mượn mới và không đặt giữ được.

### 2.4. Yêu thích và đánh giá

- Bấm **Thêm yêu thích** ở trang chi tiết; xem lại ở mục **Yêu thích**.
- Chỉ viết được đánh giá (1–5 sao, nhận xét tối đa 1.000 ký tự) cho cuốn sách bạn **đã mượn và trả**.

### 2.5. Hồ sơ và mật khẩu

![Tài khoản](user-guide/reader-account.png)

Vào **Tài khoản**. Sửa họ tên, số điện thoại rồi bấm **Lưu hồ sơ**. Email không đổi được. Đổi mật khẩu ở khung bên dưới (cần mật khẩu hiện tại).

## 3. Dành cho Thủ thư

![Tổng quan thủ thư](user-guide/lib-home.png)

Màn **Tổng quan** hiển thị lượt mượn, lượt trả trong ngày, đơn chờ xác nhận, sách quá hạn và sách sắp hết kho.

### 3.1. Xác nhận đơn đặt giữ

![Đơn đặt giữ](user-guide/lib-queue.png)

Vào **Mượn / Trả → Đơn đặt giữ**. Bấm **Xác nhận** để giữ sách cho độc giả, hoặc **Từ chối** để trả bản sao về kho.

### 3.2. Cho mượn sách

![Mượn sách](user-guide/lib-borrow.png)

1. Vào **Mượn / Trả → Mượn sách**.
2. Nhập mã thẻ độc giả, bấm **Kiểm tra thẻ**. Xem số sách đang mượn và nợ phạt.
3. Quét (hoặc nhập) mã vạch từng bản sao, bấm **Thêm bản sao**.
4. Bấm **Xác nhận mượn**.

Độc giả đến nhận sách đã đặt giữ: quét đúng bản sao đã giữ, đơn tự chuyển sang hoàn tất.

### 3.3. Nhận trả sách

1. Vào **Mượn / Trả → Trả sách**.
2. Quét mã vạch bản sao, bấm **Quét**.
3. Chọn tình trạng sách: tốt, hỏng hoặc mất.
4. Nếu có tiền phạt: thu tiền rồi đánh dấu **Đã thu tiền mặt**. Nếu chưa thu, khoản phạt ghi thành nợ.
5. Bấm **Xác nhận trả sách**.

Bản sao ghi nhận hỏng hoặc mất sẽ ngừng lưu hành.

### 3.4. Quản lý kho sách

![Kho sách](user-guide/lib-books.png)

- Lọc theo tên, ISBN, tác giả, thể loại, tình trạng tồn kho.
- **Xuất CSV** để lấy danh sách sách.
- Hai nút ở cột *Thao tác*: xem bản sao và sửa sách.

**Thêm sách mới:**

![Thêm sách](user-guide/lib-add-book.png)

1. Bấm **Thêm sách mới**.
2. Nhập ISBN và bấm **Tra cứu** trước, để tránh tạo trùng. Nếu sách đã có thì nhập thêm bản sao.
3. Điền các ô có dấu `*`, số bản nhập và mã vạch bắt đầu (các mã sau tăng liên tiếp).
4. Bấm **Lưu sách**.

| Ô | Quy định |
|---|---|
| ISBN | 10 hoặc 13 ký tự số (ISBN-10 có thể kết thúc bằng `X`), dấu gạch không tính |
| Năm xuất bản | Từ 1000 đến năm sau |
| Giá sách | Số tiền VNĐ, không nhập số lẻ kiểu `12.50` |
| Ảnh bìa | JPG, PNG hoặc WEBP, tối đa 5 MB |

### 3.5. Báo cáo

Mục **Báo cáo** có xu hướng mượn/trả, tiền phạt đã thu, sách mượn nhiều và sách quá hạn. Bấm **Xuất CSV** để tải về.

## 4. Dành cho Quản trị viên

![Tổng quan quản trị](user-guide/admin-home.png)

### 4.1. Quản lý người dùng

![Người dùng](user-guide/admin-users.png)

- **Thêm người dùng:** nhập họ tên, email, vai trò và mật khẩu tạm (từ 8 ký tự).
- **Sửa / đổi vai trò:** nút bút chì. Không đổi được vai trò của độc giả còn phiếu mượn hoặc nợ. Vai trò mới có hiệu lực ở lần đăng nhập sau.
- **Khóa / mở khóa:** nút ổ khóa. Khóa phải nhập lý do. Không tự khóa được chính mình.

### 4.2. Tham số nghiệp vụ

![Cấu hình](user-guide/admin-config.png)

Vào **Cấu hình & Audit log → Tham số nghiệp vụ**, sửa số sách mượn tối đa, số ngày mượn, mức phạt, giờ giữ sách, rồi bấm **Lưu cấu hình**. Khoảng giá trị hợp lệ ghi ngay dưới các ô. Giá trị mới chỉ áp dụng cho giao dịch tạo sau khi lưu.

### 4.3. Email SMTP

Tab **Email SMTP**: nhập máy chủ, cổng, địa chỉ gửi, mật khẩu ứng dụng; bật gửi email. Bấm **Lưu cấu hình** rồi mới bấm **Gửi email thử**.

### 4.4. Audit log

Tab **Audit log** ghi các thao tác nhạy cảm (tạo, khóa tài khoản, đổi vai trò, đổi cấu hình, thu phạt, nhập kho). Lọc theo người thực hiện, hành động hoặc đối tượng. Không sửa hay xóa được.

## 5. Chức năng chưa hỗ trợ

- Sửa tình trạng hoặc vị trí của **từng bản sao lẻ** khi phần mềm chạy với máy chủ thật.
- **Nhập/xuất danh mục sách bằng Excel** (`.xlsx`, `.xls`). Hiện chỉ xuất được CSV.

## 6. Sự cố thường gặp

| Hiện tượng | Cách xử lý |
|---|---|
| Không đăng nhập được, báo tài khoản bị khóa | Liên hệ Quản trị viên |
| Phiên đăng nhập hết hạn, ứng dụng quay về màn đăng nhập | Đăng nhập lại |
| Báo không kết nối được máy chủ | Kiểm tra mạng; người quản trị kiểm tra API đã chạy |
| Không nhận được email OTP | Kiểm tra hộp thư rác; người quản trị kiểm tra cấu hình SMTP |
| Báo sách vừa được người khác đặt giữ | Người khác đã lấy bản cuối cùng; chọn sách khác hoặc thử lại sau |
