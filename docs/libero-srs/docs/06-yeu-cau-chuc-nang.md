<sub>[← 5. Đặc tả Use Case](05-dac-ta-use-case.md) | [7. Yêu cầu giao diện bên ngoài →](07-yeu-cau-giao-dien-ben-ngoai.md)</sub>

# 6. Yêu cầu chức năng

Các yêu cầu chức năng (FR) chia thành 13 nhóm. Mỗi FR liên kết tới use case (UC) và Business Rule (BR) tương ứng; ánh xạ sang màn hình, API và bảng dữ liệu ở chương 12. Danh sách phẳng ban đầu trong "List of requirements.xlsx" khớp với các bảng này (trừ các mục có nhãn [BỔ SUNG]).

## 6.1 Authentication & Account

**Mô tả và ưu tiên:** Quản lý đăng nhập, đăng ký, khôi phục mật khẩu, hồ sơ cá nhân và bảo vệ phiên làm việc theo vai trò. Ưu tiên nhóm: Cao.

**Chuỗi kích thích/phản hồi:** Người dùng nhập thông tin và nhấn "Đăng nhập/Tạo tài khoản/Gửi mã OTP" → hệ thống kiểm tra, trả kết quả, cấp JWT hoặc hiển thị lỗi cụ thể.

| ID | Functional Requirement | Priority | Use Case | Business Rule |
| --- | --- | --- | --- | --- |
| FR-AUTH-01 | Đăng nhập bằng Email hoặc Mã người dùng và mật khẩu; cấp JWT; điều hướng đến Trang chủ/Tổng quan theo vai trò. | High | UC-01 | BR-32 |
| FR-AUTH-02 | Hiển thị lỗi cụ thể khi sai thông tin đăng nhập (401 INVALID_CREDENTIALS) hoặc tài khoản bị khóa (403 ACCOUNT_LOCKED). | High | UC-01 | BR-29 |
| FR-AUTH-03 | Khóa tài khoản sau 5 lần đăng nhập sai liên tiếp và gửi thông báo cho Admin; chỉ Admin mới mở khóa được (BR-28). [HIỆU CHỈNH D-13: nâng ưu tiên từ Medium lên High] | High | UC-01 | BR-28 |
| FR-AUTH-04 | Tùy chọn "Ghi nhớ đăng nhập" và nút hiện/ẩn mật khẩu; "Ghi nhớ đăng nhập" chỉ ghi nhớ tên đăng nhập (mã người dùng hoặc email đã nhập) trên máy, không bao giờ ghi nhớ mật khẩu hay token. | Low | UC-01 | – |
| FR-AUTH-05 | Đăng xuất, hủy phiên; menu và chức năng hiển thị theo vai trò (RBAC). | High | UC-01 | BR-32 |
| FR-AUTH-06 | Đăng ký tài khoản độc giả (Họ tên, Email, SĐT, CCCD/Thẻ SV, Mật khẩu, Nhập lại); kiểm tra định dạng và trùng Email/CCCD. | High | UC-02 | BR-26, BR-27 |
| FR-AUTH-07 | Khôi phục mật khẩu 3 bước: Email → OTP 6 chữ số (hiệu lực 5 phút, dùng một lần, nhập sai từ lần thứ 5 thì OTP bị vô hiệu) → mật khẩu mới. | High | UC-03 | BR-31 |
| FR-AUTH-08 | Hiển thị giờ mở cửa và trạng thái Đang mở/Đang đóng cửa tại màn hình đăng nhập. | Low | UC-01 | BR-37 |
| FR-ACC-01 | Xem và cập nhật hồ sơ cá nhân (Họ tên, SĐT…). | Medium | UC-18 | BR-26 |
| FR-ACC-02 | Đổi mật khẩu (mật khẩu hiện tại, mới, nhập lại). | Medium | UC-18 | BR-27 |
| FR-AUTH-09 | ~~Quản lý phiên: access token (JWT) hiệu lực 15 phút, refresh token 7 ngày; đăng xuất thu hồi refresh token.~~ **Không áp dụng [HIỆU CHỈNH D-20]:** JWT hiệu lực 480 phút, không có refresh token (D-A3); client WPF giữ token trong bộ nhớ phiên, không ghi ra đĩa. [BỔ SUNG D-12] | High | UC-01 | BR-41 |

## 6.2 User Management

**Mô tả và ưu tiên:** Admin quản lý danh sách người dùng, tạo tài khoản, đổi vai trò, khóa/mở khóa. Ưu tiên nhóm: Cao.

**Chuỗi kích thích/phản hồi:** Admin lọc/tìm, chỉnh vai trò hoặc gạt công tắc khóa → hệ thống lưu, ghi Audit Log và báo kết quả.

| ID | Functional Requirement | Priority | Use Case | Business Rule |
| --- | --- | --- | --- | --- |
| FR-USER-01 | Danh sách người dùng: tìm theo mã/tên/email, lọc theo vai trò và trạng thái, phân trang phía server. | High | UC-04 | – |
| FR-USER-02 | Tạo tài khoản (Họ tên, Email, Vai trò, Mật khẩu tạm ≥ 8 ký tự, tùy chọn gửi email kích hoạt); tự sinh mã người dùng. | Medium | UC-04 | BR-26, BR-27, BR-33 |
| FR-USER-03 | Chỉnh sửa thông tin người dùng và đổi vai trò. | Medium | UC-04 | BR-34 |
| FR-USER-04 | Khóa/mở khóa tài khoản kèm lý do; không cho Admin tự khóa chính mình. | High | UC-04 | BR-29, BR-30 |

## 6.3 Catalog & Discovery

**Mô tả và ưu tiên:** Tra cứu, lọc, xem chi tiết sách; trạng thái tồn kho tự tính. Ưu tiên nhóm: Cao.

**Chuỗi kích thích/phản hồi:** Người dùng nhập từ khóa/chọn bộ lọc → hệ thống lọc tức thời, hiển thị lưới/bảng có phân trang.

| ID | Functional Requirement | Priority | Use Case | Business Rule |
| --- | --- | --- | --- | --- |
| FR-CAT-01 | Tìm kiếm theo từ khóa (tên sách, tác giả, ISBN có/không dấu gạch, ký hiệu), không phân biệt hoa/thường và dấu tiếng Việt. | High | UC-05 | – |
| FR-CAT-02 | Lọc theo Thể loại và Trạng thái (Sẵn sàng/Còn ít/Hết sách); nút "Xóa bộ lọc". | High | UC-05 | BR-08 |
| FR-CAT-03 | Hiển thị dạng lưới hoặc bảng; chọn số dòng/trang (4, 8, 24); hiển thị tổng số kết quả và phân trang. | Medium | UC-05 | – |
| FR-CAT-04 | Chi tiết sách: bìa, tác giả, ISBN, thể loại, năm XB, ký hiệu, vị trí kệ, tổng bản sao, tồn khả dụng, điểm đánh giá, tóm tắt và danh sách đánh giá. | High | UC-06 | BR-08 |
| FR-CAT-05 | Tự động tính trạng thái đầu sách theo số bản khả dụng N (N > 3, 1–3, 0). | High | UC-05, UC-13 | BR-08 |
| FR-CAT-06 | Ô lọc nhanh trên Topbar áp dụng cho nội dung của màn hình đang mở (Esc để xóa). | Low | UC-05 | – |

## 6.4 Reservation

**Mô tả và ưu tiên:** Đặt giữ, hủy đặt giữ, xác nhận/từ chối, hết hạn tự động. Ưu tiên nhóm: Cao.

**Chuỗi kích thích/phản hồi:** Độc giả đặt giữ → đơn Pending → thủ thư Confirmed/Rejected → độc giả hủy hoặc đến nhận; quá hạn giữ → Expired.

| ID | Functional Requirement | Priority | Use Case | Business Rule |
| --- | --- | --- | --- | --- |
| FR-RES-01 | Đặt giữ sách 72 giờ có hộp thoại xác nhận; sinh mã RS-xxxx; gửi email xác nhận. | High | UC-06 | BR-04, BR-11, BR-15 |
| FR-RES-02 | Kiểm soát đồng thời khi đặt giữ bản sao cuối cùng (khóa bi quan, trả 409 cho request đến sau). | High | UC-06 | BR-39 |
| FR-RES-03 | Xem danh sách đơn đặt giữ của tôi (mã, sách, thời gian còn lại, trạng thái). | High | UC-07 | BR-04 |
| FR-RES-04 | Hủy đặt giữ có hộp thoại xác nhận; hoàn tồn kho. | High | UC-07 | BR-04, BR-09 |
| FR-RES-05 | Thủ thư xem danh sách đơn đặt giữ; xác nhận hoặc từ chối (từ chối hoàn tồn kho). | High | UC-16 | BR-14 |
| FR-RES-06 | Tự động hủy đơn quá 72 giờ, hoàn tồn kho và thông báo cho độc giả. | High | UC-20 | BR-04, BR-09 |

## 6.5 Wishlist & Review

**Mô tả và ưu tiên:** Danh sách yêu thích và đánh giá sách sau khi đã mượn–trả. Ưu tiên nhóm: Trung bình.

**Chuỗi kích thích/phản hồi:** Độc giả nhấn tim hoặc gửi đánh giá → hệ thống kiểm tra BR-10 và cập nhật.

| ID | Functional Requirement | Priority | Use Case | Business Rule |
| --- | --- | --- | --- | --- |
| FR-WISH-01 | Thêm/bỏ yêu thích từ màn hình Chi tiết sách. | Medium | UC-08 | BR-40 |
| FR-WISH-02 | Xem danh sách yêu thích dạng lưới; trạng thái rỗng khi chưa có sách. | Medium | UC-08 | – |
| FR-REV-01 | Hiển thị đánh giá và điểm trung bình của đầu sách. | Medium | UC-09 | BR-24 |
| FR-REV-02 | Gửi đánh giá 1–5 sao kèm nhận xét bắt buộc, chỉ khi đã mượn và trả thành công; cập nhật điểm trung bình. | Medium | UC-09 | BR-10, BR-24 |

## 6.6 Reader Loan Tracking & Renewal

**Mô tả và ưu tiên:** Trang chủ độc giả, sách đang mượn, lịch sử, tiền phạt, gia hạn online. Ưu tiên nhóm: Cao.

**Chuỗi kích thích/phản hồi:** Độc giả mở "Đang mượn & lịch sử" và nhấn "Gia hạn" → hệ thống kiểm tra BR-03 và cập nhật hạn trả.

| ID | Functional Requirement | Priority | Use Case | Business Rule |
| --- | --- | --- | --- | --- |
| FR-LOAN-01 | Xem sách đang mượn: ngày mượn, hạn trả, số lần gia hạn, cảnh báo quá hạn. | High | UC-19 | BR-03 |
| FR-LOAN-02 | Xem lịch sử mượn trả (ngày mượn/trả, phạt, trạng thái) và đi tới đánh giá sách. | Medium | UC-19 | BR-10 |
| FR-LOAN-03 | Xem danh sách khoản phạt (lý do, số tiền, trạng thái Đã thanh toán/Chưa thu). | Medium | UC-19 | BR-16 |
| FR-LOAN-04 | Trang chủ độc giả: thống kê (đang mượn x/5, đơn giữ, nợ phạt), thao tác nhanh, sắp đến hạn trả, sách mới nhập. | Medium | UC-19 | BR-01 |
| FR-REN-01 | Gia hạn online thêm 7 ngày (1 lần/lượt mượn) theo điều kiện BR-03; hiển thị hạn mới. | High | UC-12 | BR-03 |
| FR-LOAN-05 | Hiển thị phạt tạm tính cho lượt mượn quá hạn chưa trả (OverdueDays × FineRate) trong tab "Đang mượn"; đây chưa phải khoản phạt chính thức. [BỔ SUNG D-04] | Medium | UC-19 | BR-17 |

## 6.7 Counter Operations

**Mô tả và ưu tiên:** Mượn, trả sách tại quầy và thu phạt tiền mặt. Ưu tiên nhóm: Rất cao.

**Chuỗi kích thích/phản hồi:** Thủ thư kiểm tra thẻ, quét mã vạch, xác nhận → hệ thống kiểm tra điều kiện, cập nhật tồn kho trong một transaction.

| ID | Functional Requirement | Priority | Use Case | Business Rule |
| --- | --- | --- | --- | --- |
| FR-DESK-01 | Kiểm tra thẻ độc giả bằng mã: trạng thái, số sách đang mượn, nợ phạt, sách đang quá hạn. | High | UC-10 | BR-07, BR-12 |
| FR-DESK-02 | Quét Barcode/ISBN để thêm sách vào phiếu mượn tạm; kiểm tra tồn kho, giữ chỗ, hạn mức; xóa từng sách hoặc xóa tất cả. | High | UC-10 | BR-07, BR-12 |
| FR-DESK-03 | Xác nhận mượn: tạo phiếu, hạn trả +14 ngày, trừ tồn kho trong một transaction; in phiếu mượn. | High | UC-10 | BR-02, BR-09, BR-38 |
| FR-DESK-04 | Quét Barcode sách trả: hiển thị phiếu mượn, độc giả, hạn trả và số ngày trễ. | High | UC-11 | BR-17 |
| FR-DESK-05 | Tự động tính phạt quá hạn = số ngày trễ (tính theo ngày lịch, BR-05) × 5.000 ₫ mỗi cuốn. | High | UC-11 | BR-05 |
| FR-DESK-06 | Chọn tình trạng sách Tốt/Hỏng/Mất; tự tính đền bù (100% giá + 20.000 ₫) và tổng thu. | High | UC-11 | BR-06, BR-18 |
| FR-DESK-07 | Ghi nhận "Đã thu tiền mặt"; xác nhận trả trong một transaction; in biên nhận. | High | UC-11 | BR-16, BR-38 |

## 6.8 Book & Inventory Management

**Mô tả và ưu tiên:** Quản lý đầu sách, bản sao, ảnh bìa, import/export. Ưu tiên nhóm: Cao.

**Chuỗi kích thích/phản hồi:** Thủ thư thêm/sửa sách hoặc import file → hệ thống validate, sinh bản sao, tính lại tồn kho.

| ID | Functional Requirement | Priority | Use Case | Business Rule |
| --- | --- | --- | --- | --- |
| FR-BOOK-01 | Danh sách kho sách kèm thống kê (tổng bản sao, khả dụng, đang mượn/giữ, hỏng/mất); tìm kiếm, lọc theo thể loại/tồn kho. | High | UC-13 | BR-08 |
| FR-BOOK-02 | Thêm sách mới (Tên, ISBN, Tác giả, Thể loại bắt buộc); tra cứu ISBN tự điền thông tin; chặn ISBN trùng. | High | UC-13 | BR-20 |
| FR-BOOK-03 | Sửa thông tin sách; nhập thêm bản sao (số lượng, tình trạng, tầng, kệ, barcode bắt đầu). | High | UC-13 | BR-19 |
| FR-BOOK-04 | Tải ảnh bìa (JPG/PNG/WEBP ≤ 5 MB), đổi ảnh hoặc xóa ảnh mới chọn. | Medium | UC-13 | BR-22 |
| FR-BOOK-05 | Thêm thể loại mới ngay trong biểu mẫu sách. | Low | UC-13 | – |
| FR-BOOK-06 | Import Excel/CSV (≤ 10 MB) có xem trước kết quả từng dòng; tải file mẫu. | Medium | UC-13 | BR-23 |
| FR-BOOK-07 | Export kho sách (Excel/CSV), theo bộ lọc hoặc toàn bộ, chọn cột dữ liệu. | Low | UC-13 | – |
| FR-BOOK-08 | Không xóa cứng đầu sách đã có lịch sử mượn (chỉ vô hiệu hóa). | Medium | UC-13 | BR-21 |

## 6.9 Dashboard & Reports

**Mô tả và ưu tiên:** Dashboard theo vai trò và báo cáo thống kê. Ưu tiên nhóm: Trung bình.

**Chuỗi kích thích/phản hồi:** Người dùng chọn kỳ báo cáo → hệ thống trả KPI, biểu đồ, bảng; xuất file khi được yêu cầu.

| ID | Functional Requirement | Priority | Use Case | Business Rule |
| --- | --- | --- | --- | --- |
| FR-RPT-01 | Dashboard thủ thư: lượt mượn/trả hôm nay, đơn giữ chờ xác nhận, sách quá hạn, sách sắp hết kho. | Medium | UC-14 | – |
| FR-RPT-02 | Dashboard Admin: số người dùng, tài khoản khóa, phạt thu tháng, lượt mượn tháng, biểu đồ theo tháng, hoạt động gần đây. | Medium | UC-14 | – |
| FR-RPT-03 | Báo cáo theo kỳ (3 tháng/6 tháng/năm nay) với KPI: lượt mượn, sách quá hạn, doanh thu phạt kèm so sánh kỳ trước. | High | UC-14 | – |
| FR-RPT-04 | Biểu đồ xu hướng mượn/trả; top sách mượn nhiều; danh sách sách quá hạn; biểu đồ doanh thu phạt. | High | UC-14 | – |
| FR-RPT-05 | Xuất báo cáo PDF/Excel với lựa chọn nội dung và phạm vi. | Medium | UC-14 | – |

## 6.10 System Configuration & Audit

**Mô tả và ưu tiên:** Tham số nghiệp vụ, SMTP, Audit Log. Ưu tiên nhóm: Cao.

**Chuỗi kích thích/phản hồi:** Admin sửa tham số → hệ thống lưu và áp dụng cho giao dịch tiếp theo, ghi Audit Log.

| ID | Functional Requirement | Priority | Use Case | Business Rule |
| --- | --- | --- | --- | --- |
| FR-CFG-01 | Cấu hình tham số: MaxBooks, LoanDays, FineRate, ReserveHours; áp dụng cho giao dịch tiếp theo. | High | UC-15 | BR-35 |
| FR-CFG-02 | Cấu hình SMTP (Server, Port, Email gửi, App Password) và gửi email thử. | High | UC-15 | BR-11 |
| FR-CFG-03 | Tra cứu Audit Log (thời gian, người dùng, hành động, đối tượng). | Medium | UC-15 | BR-36 |

## 6.11 Notifications & Scheduled Jobs

**Mô tả và ưu tiên:** Thông báo trong ứng dụng, email tự động và tác vụ nền. Ưu tiên nhóm: Trung bình.

**Chuỗi kích thích/phản hồi:** Sự kiện nghiệp vụ hoặc lịch → hệ thống tạo thông báo/email; người dùng xem ở chuông thông báo.

| ID | Functional Requirement | Priority | Use Case | Business Rule |
| --- | --- | --- | --- | --- |
| FR-NTF-01 | Chuông thông báo có số chưa đọc; ngăn thông báo trượt bên phải; thông báo lỗi gắn nhãn "Quan trọng". | Medium | UC-17 | BR-25 |
| FR-NTF-02 | Lọc Tất cả/Chưa đọc; đánh dấu đã đọc; "Đọc tất cả"; mở thông báo điều hướng tới màn hình liên quan. | Medium | UC-17 | BR-25 |
| FR-NTF-03 | Gửi email tự động: đặt giữ thành công, đơn sắp hết hạn (12 giờ), nhắc trả (2 ngày), nợ phạt/quá hạn. | High | UC-20 | BR-11 |
| FR-JOB-01 | Tác vụ nền đánh dấu phiếu mượn quá hạn, tính phạt tạm và tạo thông báo cho độc giả/thủ thư. | Medium | UC-20 | BR-17, BR-25 |

## 6.12 General User Interface

**Mô tả và ưu tiên:** Dark mode, sidebar, toast, empty state. Ưu tiên nhóm: Thấp.

**Chuỗi kích thích/phản hồi:** Người dùng thao tác trên giao diện → hệ thống phản hồi trực quan nhất quán.

| ID | Functional Requirement | Priority | Use Case | Business Rule |
| --- | --- | --- | --- | --- |
| FR-UI-01 | Chế độ giao diện sáng/tối (Dark mode) có công tắc. | Low | – | – |
| FR-UI-02 | Thu gọn/mở rộng sidebar; menu theo vai trò; nút Quay lại trong luồng xem chi tiết/chỉnh sửa. | Low | UC-01 | BR-32 |
| FR-UI-03 | Thông báo nhanh (toast) 4 loại: Thành công, Lỗi, Cảnh báo, Thông tin; tự ẩn và có nút đóng. | Medium | – | BR-45 |
| FR-UI-04 | Trạng thái rỗng (empty state) có minh họa khi không có dữ liệu hoặc kết quả lọc. | Low | – | – |

## 6.13 Kiosk (máy tra cứu công cộng)

**Mô tả và ưu tiên:** Mục 1.1 và phạm vi dự án yêu cầu độc giả tra cứu, đặt giữ sách trên máy công cộng, nhưng tài liệu gốc không có yêu cầu riêng cho chế độ này. Nhóm dưới đây bổ sung các yêu cầu tối thiểu về quyền riêng tư và an toàn phiên. Ưu tiên nhóm: Trung bình. **[BỔ SUNG D-03]**

| ID | Functional Requirement | Priority | Use Case | Business Rule |
| --- | --- | --- | --- | --- |
| FR-KIO-01 | Ở chế độ Kiosk, ứng dụng tự đăng xuất và về màn hình đăng nhập sau KioskIdleMinutes (mặc định 5 phút) không thao tác; hiển thị cảnh báo đếm ngược trước khi đăng xuất. | Medium | UC-01 | BR-35 |
| FR-KIO-02 | Kiosk chỉ cho phép đăng nhập vai trò Reader; không hiển thị menu quầy/quản trị; không bật "Ghi nhớ đăng nhập"; vẫn cho đăng ký tài khoản độc giả. | Medium | UC-01, UC-02 | BR-32 |
| FR-KIO-03 | Khi đăng xuất (thủ công hoặc tự động), xóa token, dữ liệu biểu mẫu đã nhập và bộ nhớ đệm màn hình của phiên. | Medium | UC-01 | BR-32 |
| FR-KIO-04 | Chế độ Kiosk được bật bằng tham số cấu hình khởi động của ứng dụng WPF trên máy công cộng; cùng một bản cài đặt dùng cho Kiosk và máy quầy. | Low | – | – |

---
<sub>[← 5. Đặc tả Use Case](05-dac-ta-use-case.md) | [7. Yêu cầu giao diện bên ngoài →](07-yeu-cau-giao-dien-ben-ngoai.md)</sub>
