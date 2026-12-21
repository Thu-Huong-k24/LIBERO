<sub>[← 3. Mô tả tổng quan](03-mo-ta-tong-quan.md) | [5. Đặc tả Use Case →](05-dac-ta-use-case.md)</sub>

# 4. Quy tắc nghiệp vụ

## 4.1 Tổng quan

Chương này định nghĩa 45 luật nghiệp vụ cốt lõi của LIBERO. Các luật là chuẩn thống nhất cho phân tích yêu cầu, thiết kế, phát triển, kiểm thử và nghiệm thu; đặc biệt phục vụ các kỹ thuật kiểm thử phân vùng tương đương, giá trị biên và bảng quyết định. Phạm vi gồm: mượn/trả/gia hạn, đặt giữ, tiền phạt, tồn kho và dữ liệu sách, đánh giá, thông báo, tài khoản – bảo mật – phân quyền, cấu hình – kiểm toán, toàn vẹn dữ liệu và phản hồi lỗi.

## 4.2 Thuật ngữ nghiệp vụ

| Thuật ngữ | Ý nghĩa |
| --- | --- |
| Reader (Độc giả) | Sinh viên/giảng viên sử dụng dịch vụ: tra cứu, đặt giữ, gia hạn, đánh giá. |
| Librarian (Thủ thư) | Nhân viên vận hành quầy: mượn/trả, thu phạt, quản lý kho, xử lý đơn đặt giữ. |
| Admin (Quản trị viên) | Quản lý tài khoản, cấu hình, Audit Log, báo cáo. |
| Book / Đầu sách | Thông tin thư mục của một ấn phẩm (ISBN, tên, tác giả…). |
| BookCopy / Bản sao | Cuốn sách vật lý có mã vạch (Barcode) riêng. |
| Reservation / Đặt giữ | Đơn giữ chỗ sách online, mã RS-xxxx. Trạng thái: Pending, Confirmed, Completed, Cancelled, Rejected, Expired. |
| Loan / Phiếu mượn | Bản ghi mượn một bản sao, mã TX-xxxx. Trạng thái: Borrowed, Returned, Overdue. |
| Fine / Khoản phạt | Tiền phạt quá hạn/hỏng/mất. Trạng thái: Unpaid, Paid (thu tiền mặt). |
| N | Số bản sao khả dụng (AvailableCopies) của một đầu sách. |
| Mức ưu tiên | Rất cao > Cao > Trung bình > Thấp. |

## 4.3 Danh sách luật nghiệp vụ

### 4.3.1 Nhóm luật Mượn, Trả và Gia hạn

| Mã luật | Tên luật | Nội dung nghiệp vụ | Ưu tiên |
| --- | --- | --- | --- |
| BR-01 | Hạn mức mượn sách | Mỗi độc giả được mượn tối đa 5 cuốn sách cùng một lúc (tham số MaxBooks). Sách đang mượn tính cả sách quá hạn chưa trả. | Rất cao |
| BR-02 | Thời hạn mượn sách | Thời gian mượn mặc định là 14 ngày kể từ ngày mượn (tham số LoanDays). DueDate = BorrowDate + 14 ngày. | Rất cao |
| BR-03 | Gia hạn sách | Độc giả được gia hạn 1 lần cho mỗi lượt mượn, thêm 7 ngày. Chỉ cho phép khi: (1) RenewCount < 1; (2) lượt mượn chưa quá hạn; (3) độc giả không nợ tiền phạt; (4) đầu sách chưa có người khác đặt giữ. Nếu không thỏa, nút "Gia hạn" bị vô hiệu hóa.<br>Các điều kiện gia hạn phải được kiểm tra tại cả giao diện và tầng nghiệp vụ phía server.<br>Việc vô hiệu hóa nút Gia hạn trên giao diện không thay thế cho kiểm tra điều kiện tại API. Nếu request không đáp ứng điều kiện BR-03, hệ thống phải từ chối yêu cầu và không thay đổi DueDate hoặc RenewCount. | Cao |
| BR-07 | Điều kiện mượn sách tại quầy | Giao dịch mượn chỉ được thực hiện thành công khi đồng thời thỏa mãn:<br>1. Bản sao có trạng thái Available hoặc Reserved hợp lệ cho chính độc giả đang thực hiện giao dịch theo BR-13.<br>2. Tài khoản độc giả có trạng thái Active.<br>3. Tổng số sách đang mượn và số sách trong phiếu mượn hiện tại không vượt MaxBooks theo BR-01.<br>4. Độc giả không có khoản phạt chưa thanh toán theo BR-05.<br>5. Độc giả không có lượt mượn ở trạng thái Overdue (quá hạn, chưa trả) theo BR-17. [HIỆU CHỈNH D-07] | Rất cao |
| BR-12 | Kiểm tra thẻ trước khi mượn | • Thủ thư phải nhập mã thẻ và thực hiện thao tác "Kiểm tra thẻ" thành công trước khi quét sách.<br>• Số sách tối đa được phép thêm vào phiếu tạm được tính theo công thức:<br>MaximumAdditionalBooks = MaxBooks − CurrentBorrowedBooks − CurrentCartBooks.<br>• Hệ thống không cho phép thêm sách vượt số lượng còn được phép.<br>• Trước khi xác nhận giao dịch mượn, hệ thống phải kiểm tra lại các điều kiện nghiệp vụ tại BR-07. | Cao |
| BR-13 | Mượn từ đơn đặt giữ | Khi độc giả đến nhận sách đã được giữ (đơn Confirmed), thủ thư lập phiếu mượn từ bản sao đã giữ; đơn đặt giữ chuyển Completed, bản sao chuyển Reserved → Borrowed.<br>Chỉ được thực hiện giao dịch mượn từ đơn đặt giữ khi:<br>• Đơn đặt giữ có trạng thái Confirmed.<br>• Đơn chưa hết hạn.<br>• Bản sao được gán cho đơn vẫn có trạng thái Reserved.<br>• Độc giả đáp ứng các điều kiện mượn theo BR-07.<br>Sau khi giao dịch mượn thành công, đơn chuyển Completed và bản sao chuyển Reserved → Borrowed. | Cao |

### 4.3.2 Nhóm luật Đặt giữ sách

| Mã luật | Tên luật | Nội dung nghiệp vụ | Ưu tiên |
| --- | --- | --- | --- |
| BR-04 | Quy định đặt giữ sách | Độc giả đặt giữ sách online; sách được giữ tối đa 72 giờ tại quầy (tham số ReserveHours). Sau 72 giờ nếu chưa đến lấy, đơn tự động hủy (Expired) và bản sao được trả về kho cho người tiếp theo. Độc giả có quyền chủ động hủy bất cứ lúc nào trước khi hết hạn. | Cao |
| BR-14 | Xác nhận đơn đặt giữ | Đơn đặt giữ mới ở trạng thái Pending (chờ xác nhận). Thủ thư xác nhận (Confirmed) hoặc từ chối (Rejected). Khi từ chối, bản sao được trả về kho, tồn khả dụng tăng 1 và độc giả nhận thông báo. Thời hạn 72 giờ tính từ lúc đặt. | Cao |
| BR-15 | Điều kiện đặt giữ | Chỉ đặt giữ được khi: tài khoản Active; độc giả không nợ phạt (BR-05); đầu sách còn ít nhất 1 bản khả dụng (N ≥ 1); độc giả chưa có đơn ở trạng thái Pending hoặc Confirmed cho chính đầu sách đó (nếu vi phạm: 409 DUPLICATE_RESERVATION). [HIỆU CHỈNH D-06] Độc giả có quyền chủ động hủy đơn đặt giữ ở trạng thái được phép hủy trước thời điểm hết hạn. Khi hủy thành công, đơn chuyển sang Cancelled và bản sao đã được giữ (nếu có) được giải phóng về trạng thái phù hợp. | Cao |

### 4.3.3 Nhóm luật Tiền phạt

| Mã luật | Tên luật | Nội dung nghiệp vụ | Ưu tiên |
| --- | --- | --- | --- |
| BR-05 | Phạt trả quá hạn | • Mỗi ngày trả quá hạn bị phạt 5.000 VNĐ / cuốn / ngày (tham số FineRate). Độc giả có khoản phạt chưa thanh toán không được thực hiện giao dịch mượn mới hoặc đặt giữ sách.<br>• Việc hạn chế giao dịch đối với độc giả đang có sách quá hạn chưa trả được áp dụng theo điều kiện tại BR-07, kể cả trong trường hợp khoản phạt chưa được ghi nhận hoặc chưa được thanh toán.<br>• Số ngày quá hạn OverdueDays tính theo ngày lịch trong múi giờ Asia/Ho_Chi_Minh: OverdueDays = max(0, ngày trả − ngày DueDate). Trả sách trong chính ngày DueDate thì OverdueDays = 0. [HIỆU CHỈNH D-05]<br>• Tiền phạt được tính theo công thức:<br>FineAmount = OverdueDays × FineRate.<br>• Trả sách đúng hạn không phát sinh tiền phạt quá hạn.<br>• Việc xác định OverdueDays phải sử dụng cùng một quy tắc thời gian trong toàn bộ hệ thống. | Rất cao |
| BR-06 | Phạt mất / hỏng sách | Trường hợp làm mất hoặc làm hỏng sách, độc giả đền bù 100% giá trị cuốn sách + phí xử lý 20.000 VNĐ. Thu tiền mặt trực tiếp tại quầy thủ thư.<br>Giá trị BookPrice được lấy từ thông tin giá của đầu sách tại thời điểm áp dụng quy tắc đền bù theo chính sách nghiệp vụ đã thống nhất. | Rất cao |
| BR-16 | Thu phạt bằng tiền mặt | Hệ thống không tích hợp thanh toán trực tuyến. Thủ thư đánh dấu "Đã thu tiền mặt" để chuyển Fine sang Paid (ghi PaidAt, CollectedBy). Nếu chưa thu, Fine giữ trạng thái Unpaid và độc giả tiếp tục bị khóa theo BR-05. | Cao |
| BR-17 | Quá hạn và phạt tạm tính | Phiếu mượn quá DueDate mà chưa trả được chuyển sang trạng thái Overdue (bởi tác vụ nền hằng ngày hoặc khi truy vấn phát hiện).<br>Với phiếu Overdue, hệ thống hiển thị phạt tạm tính = OverdueDays × FineRate cho độc giả và thủ thư; đây chỉ là số hiển thị, chưa phải bản ghi Fine.<br>Bản ghi Fine (Unpaid) chỉ được tạo khi thủ thư xác nhận trả sách (UC-11); từ lúc đó áp dụng BR-16.<br>Độc giả có phiếu Overdue vẫn bị hạn chế mượn mới theo BR-07. [BỔ SUNG D-04: BR-17 được tham chiếu ở FR-DESK-04, FR-JOB-01, UC-11, UC-19 và bảng thống kê nhưng thiếu định nghĩa trong tài liệu gốc] | Cao |

### 4.3.4 Nhóm luật Tồn kho và Dữ liệu sách

| Mã luật | Tên luật | Nội dung nghiệp vụ | Ưu tiên |
| --- | --- | --- | --- |
| BR-08 | Tự động cập nhật trạng thái sách | Trạng thái hiển thị của đầu sách dựa trên số bản khả dụng N: N > 3 → Available ("Sẵn sàng"); 1 ≤ N ≤ 3 → Limited ("Còn ít"); N = 0 → Unavailable ("Hết sách").<br>AvailableCopies là số bản sao có trạng thái Available và thực sự có thể được sử dụng cho giao dịch mượn hoặc đặt giữ tại thời điểm kiểm tra.<br>Bản sao ở trạng thái Reserved, Borrowed hoặc Withdrawn không được tính vào AvailableCopies. | Cao |
| BR-09 | Cập nhật tồn kho | • Khi một bản sao được đặt giữ thành công và chuyển sang Reserved, số bản khả dụng giảm 1.<br>• Khi bản sao Reserved được chuyển sang Borrowed để hoàn tất giao dịch mượn từ đơn đặt giữ, không giảm AvailableCopies thêm lần nữa.<br>• Khi trả sách trong tình trạng lưu hành bình thường, hủy đặt giữ, từ chối đặt giữ hoặc đơn đặt giữ hết hạn, số bản khả dụng được cập nhật tăng 1 nếu bản sao được giải phóng trở lại trạng thái Available.<br>• Đối với bản sao hỏng hoặc mất, áp dụng BR-18, không cộng lại vào tồn khả dụng.<br>• Mọi cập nhật phải bảo đảm:<br>0 ≤ AvailableCopies ≤ TotalCopies. | Rất cao |
| BR-18 | Bản sao hỏng/mất | • Khi thủ thư ghi nhận bản sao sách bị hỏng hoặc bị mất, hệ thống chuyển bản sao sang trạng thái Withdrawn (ngừng lưu hành), không cộng bản sao đó vào AvailableCopies.<br>• Hệ thống tạo khoản phạt đền bù tương ứng theo BR-06.<br>• Đối với sách hỏng hoặc mất, việc cập nhật trạng thái bản sao, phiếu mượn và khoản phạt phải được thực hiện nhất quán trong cùng một giao dịch nghiệp vụ. | Cao |
| BR-19 | Mã vạch duy nhất | Mỗi bản sao vật lý có một Barcode duy nhất (ví dụ LB-000123). Khi nhập n bản, hệ thống sinh n mã vạch liên tiếp từ mã bắt đầu do thủ thư cung cấp.<br>Trước khi tạo bản sao, hệ thống phải kiểm tra toàn bộ dải mã vạch dự kiến sinh ra để bảo đảm không trùng với mã vạch đã tồn tại.<br>Nếu có ít nhất một mã bị trùng hoặc không hợp lệ, hệ thống không được tạo dữ liệu bản sao không nhất quán. | Cao |
| BR-20 | ISBN duy nhất | • ISBN của đầu sách là duy nhất.<br>• Khi ISBN đã tồn tại, hệ thống không tạo đầu sách trùng mà cho phép thêm bản sao vào đầu sách hiện có.<br>• Khi ISBN chưa tồn tại, hệ thống có thể tra cứu thông tin thư mục từ nguồn dữ liệu được cấu hình. Trường hợp không tìm được thông tin hoặc nguồn tra cứu không khả dụng, hệ thống xử lý theo quy trình nhập dữ liệu thủ công được cho phép. | Cao |
| BR-21 | Không xóa cứng sách có lịch sử | Đầu sách đã có lịch sử mượn không bị xóa vật lý; chỉ vô hiệu hóa (IsActive = false) để bảo toàn dữ liệu lịch sử.<br>Đầu sách bị vô hiệu hóa không được xuất hiện trong kết quả tra cứu dành cho giao dịch mới hoặc được sử dụng để tạo giao dịch mượn/đặt giữ mới.<br>Dữ liệu lịch sử mượn, trả, đánh giá và các quan hệ liên quan phải được bảo toàn. | Trung bình |
| BR-22 | Ảnh bìa sách | Ảnh bìa định dạng JPG, PNG hoặc WEBP, dung lượng ≤ 5 MB. Vượt quá, hệ thống báo "Ảnh vượt quá 5 MB". Nếu không có ảnh, hệ thống hiển thị bìa mặc định. | Thấp |
| BR-23 | Import danh mục sách từ Excel | Chấp nhận .xlsx, .xls, .csv ≤ 10 MB; cột bắt buộc: ISBN, Tên sách, Tác giả, Thể loại, Số bản. Hệ thống kiểm tra từng dòng, nhập các dòng hợp lệ, bỏ qua dòng lỗi (ví dụ thiếu ISBN) và hiển thị kết quả từng dòng trước khi nhập. | Trung bình |

### 4.3.5 Nhóm luật Đánh giá sách

| Mã luật | Tên luật | Nội dung nghiệp vụ | Ưu tiên |
| --- | --- | --- | --- |
| BR-10 | Điều kiện đánh giá | Chỉ độc giả đã từng mượn và trả thành công cuốn sách đó mới được viết Đánh giá/Bình luận (Review & Rating) cho đầu sách. | Trung bình |
| BR-24 | Nội dung đánh giá | Đánh giá gồm số sao từ 1 đến 5 và nhận xét bắt buộc (tối đa 1.000 ký tự). Sau khi lưu, điểm trung bình của đầu sách được tính lại. | Thấp |

### 4.3.6 Nhóm luật Thông báo

| Mã luật | Tên luật | Nội dung nghiệp vụ | Ưu tiên |
| --- | --- | --- | --- |
| BR-11 | Thông báo email tự động | Hệ thống tự gửi email cho độc giả khi: đặt giữ thành công; đơn đặt giữ sắp hết hạn (trước 12 giờ); nhắc lịch trả sách (trước 2 ngày); thông báo nợ phạt/quá hạn. Người dùng yêu cầu khôi phục mật khẩu và cần nhận OTP theo BR-31. Thông số SMTP (Server, Port, Email gửi, App Password, SSL/TLS) do Admin cấu hình động. | Cao |
| BR-25 | Thông báo trong ứng dụng | Mỗi người dùng có chuông thông báo hiển thị số lượng chưa đọc. Thông báo có 4 mức: Lỗi/Quan trọng, Cảnh báo, Thành công, Thông tin. Khi mở một thông báo, hệ thống đánh dấu đã đọc và điều hướng tới màn hình liên quan; có chức năng "Đọc tất cả" và lọc Tất cả/Chưa đọc. | Trung bình |

### 4.3.7 Nhóm luật Tài khoản, Bảo mật và Phân quyền

| Mã luật | Tên luật | Nội dung nghiệp vụ | Ưu tiên |
| --- | --- | --- | --- |
| BR-26 | Định danh duy nhất | Email và Số CCCD/Thẻ sinh viên (IdentityNumber) của mỗi tài khoản là duy nhất; mã người dùng (UserCode, đồng thời là mã thẻ độc giả) là duy nhất. | Cao |
| BR-27 | Chính sách mật khẩu | Mật khẩu tối thiểu 8 ký tự, lưu dưới dạng băm BCrypt, không lưu plain text. Trường "Nhập lại mật khẩu" phải trùng khớp. | Cao |
| BR-28 | Khóa tài khoản do đăng nhập sai | Tài khoản bị khóa (Locked) sau 5 lần đăng nhập sai liên tiếp; hệ thống gửi thông báo cho Admin. Chỉ Admin mới mở khóa được. Đăng nhập thành công reset bộ đếm. | Cao |
| BR-29 | Tài khoản bị khóa | Tài khoản Locked không thể đăng nhập, không thể mượn hoặc đặt giữ sách. Thông báo: "Tài khoản của bạn đã bị khóa. Vui lòng liên hệ Admin". | Cao |
| BR-30 | Giới hạn thao tác khóa tài khoản | Khi khóa tài khoản, Admin phải nhập lý do khóa. Admin không được tự khóa tài khoản đang đăng nhập: "Không thể tự khóa tài khoản Admin đang đăng nhập". | Cao |
| BR-31 | Khôi phục mật khẩu bằng OTP | Quy trình phải đi đúng trình tự: nhập email tồn tại → gửi OTP 6 chữ số (hiệu lực 5 phút, dùng một lần) → xác thực OTP → đặt mật khẩu mới. OTP sai hoặc hết hạn không được dùng tiếp.<br>Mỗi OTP chỉ được xác thực thành công một lần. Khi phát hành OTP mới cho cùng một yêu cầu khôi phục mật khẩu, OTP cũ phải được xử lý theo chính sách OTP hiện hành và không được sử dụng trái với trạng thái hiệu lực của yêu cầu.<br>Mỗi OTP cho phép nhập sai tối đa 4 lần; từ lần nhập sai thứ 5, OTP bị vô hiệu và người dùng phải yêu cầu OTP mới (ràng buộc attempt_count < 5 ở bảng PASSWORD_RESET_OTPS). [BỔ SUNG D-09] | Cao |
| BR-32 | Phân quyền theo vai trò (RBAC) | Quyền thao tác và menu hiển thị được xác định bởi vai trò (Reader, Librarian, Admin) theo ma trận phân quyền ở mục 5. Quyền được kiểm tra tại server cho mọi API, không chỉ ẩn trên giao diện. | Rất cao |
| BR-33 | Admin tạo tài khoản người dùng | Admin tạo tài khoản với Họ tên, Email (duy nhất, đúng định dạng), Vai trò, Mật khẩu tạm thời (≥ 8 ký tự) và tùy chọn gửi email kích hoạt. Mã người dùng được tự sinh theo tiền tố: Reader "22", Librarian "NV", Admin "AD". | Trung bình |
| BR-34 | Đổi vai trò người dùng | Chỉ Admin được đổi vai trò. Vai trò mới có hiệu lực từ lần xác thực tiếp theo và được ghi vào Audit Log. | Trung bình |

### 4.3.8 Nhóm luật Cấu hình và Kiểm toán

| Mã luật | Tên luật | Nội dung nghiệp vụ | Ưu tiên |
| --- | --- | --- | --- |
| BR-35 | Tham số cấu hình nghiệp vụ | Admin cấu hình MaxBooks, LoanDays, FineRate, ReserveHours. Giá trị mới có hiệu lực ngay cho các giao dịch tiếp theo, không áp dụng hồi tố cho phiếu mượn/đơn đặt giữ đã tạo. | Cao |
| BR-36 | Audit Log | Hệ thống ghi nhật ký các thao tác nhạy cảm: khóa/mở khóa tài khoản, đổi vai trò, đổi cấu hình, thu phạt, nhập kho, import/export. Mỗi dòng gồm thời gian, người dùng, hành động, đối tượng. Chỉ Admin xem; không được sửa/xóa. | Cao |
| BR-37 | Giờ mở cửa thư viện | Thư viện mở cửa 07:30–20:00 từ Thứ 2 đến Thứ 7, nghỉ Chủ nhật. Màn hình đăng nhập hiển thị trạng thái "Đang mở cửa/Đang đóng cửa". Thông tin chỉ mang tính hiển thị, không chặn các thao tác online. | Thấp |

### 4.3.9 Nhóm luật Toàn vẹn dữ liệu và Giao dịch

| Mã luật | Tên luật | Nội dung nghiệp vụ | Ưu tiên |
| --- | --- | --- | --- |
| BR-38 | Giao dịch nguyên tử | Mọi giao dịch Mượn, Trả, Đặt giữ, Hủy/Từ chối đặt giữ, Thu phạt phải nằm trong một Database Transaction; lỗi giữa chừng phải rollback, không cho phép cập nhật nửa chừng. | Rất cao |
| BR-39 | Kiểm soát truy cập đồng thời | Khi nhiều người cùng đặt giữ/mượn bản sao cuối cùng, hệ thống dùng khóa bi quan (SELECT ... FOR UPDATE). Request đến sau nhận lỗi 409 Conflict: "Rất tiếc, cuốn sách này vừa được người khác đặt giữ trước bạn ít giây. Vui lòng chọn sách khác". | Rất cao |
| BR-40 | Ràng buộc dữ liệu | 0 ≤ AvailableCopies ≤ TotalCopies; RenewCount ≤ 1; 1 ≤ Rating ≤ 5; Fine.Amount > 0; cặp (UserId, BookId) trong Wishlist là duy nhất; trạng thái chỉ thuộc tập giá trị hợp lệ của từng thực thể. | Cao |

### 4.3.10 Nhóm luật Lỗi và Phản hồi hệ thống

| Mã luật | Tên luật | Nội dung nghiệp vụ | Ưu tiên |
| --- | --- | --- | --- |
| BR-41 | Chưa xác thực | Request không có JWT hợp lệ hoặc token hết hạn phải trả về 401 Unauthorized; giao diện đưa người dùng về màn hình đăng nhập. | Cao |
| BR-42 | Không đủ quyền | Request có JWT hợp lệ nhưng vai trò không đủ quyền phải trả về 403 Forbidden. | Rất cao |
| BR-43 | Tài nguyên không tồn tại | Truy cập đối tượng không tồn tại (sách, đơn đặt giữ, phiếu mượn, người dùng) trả về 404 Not Found kèm thông báo tiếng Việt dễ hiểu. | Trung bình |
| BR-44 | Xung đột nghiệp vụ | Các request có dữ liệu đầu vào hợp lệ về định dạng nhưng không thể thực hiện do trạng thái hiện tại của dữ liệu hoặc điều kiện nghiệp vụ phải trả về 409 Conflict theo đặc tả API.<br>Ví dụ:<br>- Độc giả vượt hạn mức mượn.<br>- Độc giả có khoản phạt chưa thanh toán.<br>- Bản sao sách không còn khả dụng.<br>- Đơn đặt giữ đã hết hạn hoặc không còn trạng thái phù hợp để xử lý.<br>- Giao dịch bị xung đột do nhiều request đồng thời. | Cao |
| BR-45 | Lỗi nhập liệu | Các request thiếu trường bắt buộc, sai định dạng hoặc vi phạm điều kiện hợp lệ của dữ liệu đầu vào phải trả về 400 Bad Request theo đặc tả API.<br>Giao diện hiển thị lỗi tương ứng tại trường nhập liệu hoặc khu vực thông báo phù hợp. | Cao |

## 4.4 Công thức nghiệp vụ

Mọi giá trị trong bảng đọc từ SystemConfigs tại thời điểm giao dịch (BR-35). Quy tắc "ngày" thống nhất: ngày lịch theo múi giờ Asia/Ho_Chi_Minh; thời điểm lưu dưới dạng UTC.

| Đại lượng | Công thức | Nguồn tham số | Luật |
| --- | --- | --- | --- |
| Hạn trả | DueDate = BorrowDate + LoanDays (mặc định 14) | SystemConfigs.LoanDays | BR-02 |
| Hạn giữ | ExpirationDate = ReservedAt + ReserveHours (mặc định 72) | SystemConfigs.ReserveHours | BR-04, DR-07 |
| Số ngày quá hạn | OverdueDays = max(0, ngày(ReturnDate) − ngày(DueDate)), theo ngày lịch Asia/Ho_Chi_Minh. [HIỆU CHỈNH D-05] | – | BR-05 |
| Phạt quá hạn | FineLate = OverdueDays × FineRate (mặc định 5.000 ₫/cuốn/ngày) | SystemConfigs.FineRate | BR-05 |
| Phạt tạm tính (chưa là Fine) | OverdueDays tính tới hôm nay × FineRate, hiển thị cho phiếu Overdue | SystemConfigs.FineRate | BR-17 |
| Đền bù hỏng/mất | FineDamage = 100% × Books.price + 20.000 ₫ phí xử lý | Books.price; phí xử lý 20.000 | BR-06 |
| Tổng thu khi trả | Tổng thu = FineLate + FineDamage (nhánh nào không phát sinh thì bằng 0); chỉ tạo Fine khi tổng > 0 | – | BR-05, BR-06, BR-40 |
| Còn được mượn | MaximumAdditionalBooks = MaxBooks − đang mượn − phiếu tạm (mặc định MaxBooks = 5) | SystemConfigs.MaxBooks | BR-01, BR-12 |
| Trạng thái đầu sách | N > 3 → Sẵn sàng; 1 ≤ N ≤ 3 → Còn ít; N = 0 → Hết sách | Books.available_copies | BR-08 |
| Điểm trung bình | AVG(reviews.rating) làm tròn 2 chữ số, cập nhật sau mỗi đánh giá | – | BR-24 |
| Gia hạn | DueDate mới = DueDate cũ + 7 ngày; chỉ khi RenewCount < 1 và đủ 4 điều kiện BR-03 | Hằng số nghiệp vụ | BR-03 |

## 4.5 Vòng đời trạng thái

Tập trạng thái hợp lệ của mỗi thực thể được ép bằng ràng buộc CHECK ở CSDL (DR-08, BR-40). Ba sơ đồ dưới mô tả các chuyển trạng thái cho phép của Reservation, Loan và BookCopy.

```mermaid
%% file: d06_state_reservation
stateDiagram-v2
  [*] --> Pending : Reader đặt giữ thành công (BR-15)
  Pending --> Confirmed : Thủ thư xác nhận (BR-14)
  Pending --> Rejected : Thủ thư từ chối, hoàn tồn +1
  Pending --> Cancelled : Reader hủy trước hạn
  Confirmed --> Cancelled : Reader hủy trước hạn
  Pending --> Expired : quá ReserveHours (job)
  Confirmed --> Expired : quá ReserveHours (job)
  Confirmed --> Completed : lập phiếu mượn từ bản đã giữ (BR-13)
  Rejected --> [*]
  Cancelled --> [*]
  Expired --> [*]
  Completed --> [*]
```

*Hình 4: Vòng đời Reservation*

```mermaid
%% file: d07_state_loan
stateDiagram-v2
  [*] --> Borrowed : Xác nhận mượn tại quầy, DueDate = BorrowDate + LoanDays
  Borrowed --> Borrowed : Gia hạn +7 ngày, RenewCount = 1 (BR-03)
  Borrowed --> Overdue : quá DueDate chưa trả (BR-17)
  Borrowed --> Returned : Thủ thư xác nhận trả
  Overdue --> Returned : Thủ thư xác nhận trả, tính phạt (BR-05)
  Returned --> [*]
```

*Hình 5: Vòng đời Loan*

```mermaid
%% file: d08_state_copy
stateDiagram-v2
  [*] --> Available : Nhập kho bản sao (BR-19)
  Available --> Reserved : đặt giữ thành công
  Reserved --> Available : hủy / từ chối / hết hạn giữ (BR-09)
  Reserved --> Borrowed : mượn từ đơn giữ (BR-13)
  Available --> Borrowed : mượn tại quầy
  Borrowed --> Available : trả, tình trạng Tốt (BR-09)
  Borrowed --> Withdrawn : trả, tình trạng Hỏng hoặc Mất (BR-18)
  Withdrawn --> [*]
```

*Hình 6: Vòng đời BookCopy*

| Thực thể | Trạng thái | Điều kiện vào trạng thái | Luật |
| --- | --- | --- | --- |
| Reservation | Pending | Reader đặt giữ thành công, còn bản khả dụng. | BR-04, BR-15 |
| Reservation | Confirmed | Thủ thư xác nhận đơn. | BR-14 |
| Reservation | Completed | Độc giả nhận sách, lập phiếu mượn từ bản đã giữ (chỉ từ Confirmed). | BR-13 |
| Reservation | Cancelled | Reader chủ động hủy trước hạn. | BR-04, BR-09 |
| Reservation | Rejected | Thủ thư từ chối; hoàn tồn +1. | BR-14 |
| Reservation | Expired | Quá hạn giữ; job tự hủy, hoàn tồn. | BR-04, FR-RES-06 |
| Loan | Borrowed | Xác nhận mượn tại quầy, DueDate = BorrowDate + LoanDays. | BR-02 |
| Loan | Overdue | Quá DueDate mà chưa trả (job hằng ngày hoặc truy vấn phát hiện). | BR-05, BR-17, FR-JOB-01 |
| Loan | Returned | Thủ thư xác nhận trả; ghi ReturnDate. | BR-16 |
| BookCopy | Available | Đang trên kệ, chưa mượn, chưa giữ. | BR-09 |
| BookCopy | Reserved | Gắn với Reservation Pending/Confirmed. | BR-04 |
| BookCopy | Borrowed | Gắn với Loan Borrowed/Overdue. | BR-07 |
| BookCopy | Withdrawn | Hỏng/mất khi trả; ngừng lưu hành, không cộng tồn. | BR-18 |
| Fine | Unpaid / Paid | Unpaid khi tạo; Paid khi thủ thư ghi "Đã thu tiền mặt" (PaidAt, CollectedBy). | BR-16 |
| User | Active / Locked | Locked khi sai mật khẩu 5 lần liên tiếp hoặc Admin khóa kèm lý do; chỉ Admin mở khóa. | BR-28, BR-29, BR-30 |

Lưu ý: đơn Pending phải được thủ thư xác nhận (Confirmed) trước khi mượn từ đơn; hạn giữ vẫn tính từ lúc đặt, nên đơn không được xử lý trong hạn sẽ chuyển Expired.

## 4.6 Tham số cấu hình và hằng số mặc định

| Tham số | Mặc định | Khoảng hợp lệ | Cấu hình bởi | Luật |
| --- | --- | --- | --- | --- |
| MaxBooks | 5 cuốn | 1–50 | Admin (SCR-20) | BR-01, BR-35 |
| LoanDays | 14 ngày | 1–90 | Admin | BR-02, BR-35 |
| FineRate | 5.000 ₫/cuốn/ngày | > 0 | Admin | BR-05, BR-35 |
| ReserveHours | 72 giờ | 1–168 | Admin | BR-04, BR-35 |
| Phí xử lý đền bù hỏng/mất | 20.000 ₫ | – | Hằng số (lưu SystemConfigs) | BR-06 |
| Gia hạn | +7 ngày, tối đa 1 lần/lượt mượn | – | Hằng số nghiệp vụ | BR-03 |
| Khóa tài khoản | 5 lần sai liên tiếp | – | Hằng số | BR-28 |
| OTP | 6 chữ số, hiệu lực 5 phút, dùng 1 lần | – | Hằng số | BR-31 |
| Ảnh bìa | JPG/PNG/WEBP ≤ 5 MB | – | Hằng số | BR-22 |
| File import | .xlsx/.xls/.csv ≤ 10 MB | – | Hằng số | BR-23 |
| Giờ mở cửa | 07:30–20:00, Thứ 2–Thứ 7 (OpenFrom, OpenTo) | – | Admin | BR-37 |
| Hết hạn phiên Kiosk | 5 phút không thao tác (KioskIdleMinutes) [BỔ SUNG D-03] | 1–30 | Admin | FR-KIO-01 |

## 4.7 Sự kiện ghi Audit Log

Chỉ Admin xem Audit Log; không có chức năng sửa/xóa (BR-36). Mỗi dòng gồm thời gian, người dùng, hành động, đối tượng, giá trị trước/sau dạng JSON.

| Hành động | Đối tượng | Ghi khi | FR |
| :-: | :-: | :-: | :-: |
| USER_LOCK / USER_UNLOCK | User | Admin khóa/mở khóa kèm lý do. | FR-USER-04 |
| ROLE_CHANGE | User | Admin đổi vai trò. | FR-USER-03, BR-34 |
| USER_CREATE | User | Admin tạo tài khoản. | FR-USER-02 |
| CONFIG_CHANGE | SystemConfig | Đổi MaxBooks/LoanDays/FineRate/ReserveHours/SMTP. | FR-CFG-01, 02 |
| FINE_COLLECT | Fine | Thu tiền mặt. | FR-DESK-07 |
| INVENTORY_IMPORT / INVENTORY_EXPORT | Book | Import Excel / export kho. | FR-BOOK-06, 07 |
| BOOK_CREATE / BOOK_UPDATE / BOOK_DEACTIVATE | Book | Thêm/sửa/xóa mềm đầu sách. | FR-BOOK-02, 03, 08 |
| PASSWORD_RESET | User | Hoàn tất khôi phục mật khẩu bằng OTP. | FR-AUTH-07 |

## 4.8 Ma trận phân quyền theo vai trò (BR-32)

| Chức năng | Reader | Librarian | Admin |
| --- | --- | --- | --- |
| Đăng nhập, đăng xuất, quên mật khẩu | ✓ | ✓ | ✓ |
| Đăng ký tài khoản (chưa có tài khoản) | ✓ | – | – |
| Xem/sửa hồ sơ cá nhân, đổi mật khẩu | ✓ | ✓ | ✓ |
| Xem và quản lý thông báo | ✓ | ✓ | ✓ |
| Tra cứu, lọc, xem chi tiết sách | ✓ | ✓ | – |
| Đặt giữ / hủy đặt giữ sách | ✓ | – | – |
| Danh sách yêu thích | ✓ | – | – |
| Viết đánh giá sách | ✓ | – | – |
| Xem sách đang mượn, lịch sử, tiền phạt cá nhân; gia hạn online | ✓ | – | – |
| Xác nhận / từ chối đơn đặt giữ | – | ✓ | – |
| Mượn sách, trả sách, thu phạt tại quầy | – | ✓ | – |
| Quản lý kho sách (thêm, sửa, nhập bản sao, import/export) | – | ✓ | – |
| Xem dashboard, báo cáo, xuất báo cáo | – | ✓ | ✓ |
| Quản lý người dùng (tạo, sửa, đổi vai trò, khóa/mở khóa) | – | – | ✓ |
| Cấu hình nghiệp vụ, SMTP, xem Audit Log | – | – | ✓ |

## 4.9 Luật ưu tiên khi có xung đột

1. Quy tắc bảo toàn dữ liệu và giao dịch (BR-38, BR-39, BR-40) có ưu tiên cao nhất: nếu vi phạm, thao tác bị từ chối và rollback.
2. Quy tắc phân quyền (BR-32) ưu tiên hơn tiện ích giao diện: dù nút bị ẩn hay hiện, server vẫn kiểm tra quyền.
3. Quy tắc khóa mượn/đặt giữ do nợ phạt (BR-05) áp dụng trước các điều kiện mượn khác (BR-07, BR-15).
4. Quy tắc cụ thể hơn thắng quy tắc chung: ví dụ BR-03 (gia hạn) giới hạn hơn BR-02 (thời hạn mượn mặc định).
5. Khi tham số cấu hình (BR-35) thay đổi, giá trị mới chỉ áp dụng cho giao dịch tạo sau thời điểm thay đổi.
6. Bản sao hỏng/mất (BR-18) không được cộng lại tồn khả dụng, dù BR-09 quy định trả sách tăng tồn.

## 4.10 Tiêu chí nghiệm thu Business Rules

Một luật đạt nghiệm thu khi:

- Được triển khai đúng ở cả giao diện và tầng nghiệp vụ (server).
- Có test case tương ứng hoặc được bao phủ trong test scenario (biên, ngoại lệ).
- Không xung đột với phân quyền, quy trình đặt giữ – mượn – trả và cập nhật tồn kho.
- Thông báo lỗi do luật sinh ra nhất quán với nhóm luật lỗi (BR-41 → BR-45) và đúng nội dung quy định.

## 4.11 Thống kê Business Rules

| Nhóm luật | Phạm vi kiểm soát | Số lượng rule |
| --- | --- | --- |
| Mượn, Trả và Gia hạn | Hạn mức mượn, thời hạn mượn, quy tắc gia hạn, điều kiện mượn tại quầy, kiểm tra thẻ và mượn từ đơn đặt giữ | 6 |
| Đặt giữ sách | Quy định giữ sách 72h, xác nhận/từ chối đơn đặt giữ, điều kiện đặt giữ trực tuyến | 3 |
| Tiền phạt | Phạt quá hạn, phạt mất/hỏng sách, quy trình thu phạt tiền mặt và phạt tạm tính | 4 |
| Tồn kho và Dữ liệu sách | Trạng thái hiển thị (N), cập nhật tồn kho (AvailableCopies), xử lý bản sao hỏng/mất, mã vạch (Barcode), ISBN duy nhất, xóa mềm, ảnh bìa và import Excel | 8 |
| Đánh giá sách | Điều kiện được đánh giá (đã trả sách) và quy tắc nội dung/thang điểm rating | 2 |
| Thông báo | Email tự động qua SMTP (OTP, nhắc lịch, phạt) và hệ thống thông báo In-app (chuông) | 2 |
| Tài khoản, Bảo mật & Phân quyền | Định danh duy nhất, băm mật khẩu BCrypt, khóa tài khoản (5 lần sai/Admin khóa), OTP khôi phục, ma trận RBAC, tạo tài khoản và đổi vai trò | 9 |
| Cấu hình và Kiểm toán | Tham số hệ thống (MaxBooks, LoanDays, FineRate, ReserveHours), Audit Log chống sửa/xóa và giờ mở cửa | 3 |
| Toàn vẹn dữ liệu & Giao dịch | Database Transaction (rollback), kiểm soát truy cập đồng thời (SELECT FOR UPDATE) và ràng buộc toàn vẹn | 3 |
| Lỗi và Phản hồi hệ thống | Mã lỗi HTTP chuẩn (401, 403, 404, 409, 400) và thông báo lỗi nghiệp vụ tiếng Việt | 5 |
| Tổng cộng | Toàn bộ 10 nhóm luật nghiệp vụ cốt lõi của hệ thống LIBERO | 45 |

---
<sub>[← 3. Mô tả tổng quan](03-mo-ta-tong-quan.md) | [5. Đặc tả Use Case →](05-dac-ta-use-case.md)</sub>
