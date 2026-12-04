<sub>[← 1. Giới thiệu](01-gioi-thieu.md) | [3. Mô tả tổng quan →](03-mo-ta-tong-quan.md)</sub>

# 2. Yêu cầu kinh doanh

## 2.1 Bối cảnh

Trong bối cảnh chuyển đổi số, quản lý thư viện bằng phương pháp truyền thống bộc lộ nhiều rủi ro: thất thoát tài liệu, theo dõi hạn mượn/trả thiếu chính xác và tốn nhiều nhân lực vận hành. LIBERO cung cấp giải pháp quản trị tập trung, minh bạch và hiện đại. Nhờ ứng dụng desktop WPF trực quan kết hợp backend ASP.NET Core (.NET/C#), hệ thống tối ưu quản lý kho sách, thông tin độc giả và luồng mượn/trả, giúp thủ thư làm việc hiệu quả hơn và nâng cao trải nghiệm của độc giả.

## 2.2 Cơ hội kinh doanh

LIBERO hướng tới thư viện của trường đại học/cao đẳng quy mô vừa và nhỏ, chưa cần hệ thống thư viện tích hợp (ILS) phức tạp nhưng vẫn cần các nghiệp vụ cốt lõi:

- **Dễ dùng cho độc giả:** tra cứu đa tiêu chí, xem tồn kho theo thời gian thực, đặt giữ sách 72 giờ ngay trên ứng dụng.
- **Giảm tải cho thủ thư:** quét thẻ/mã vạch, tự kiểm tra điều kiện mượn, tự tính phạt, in phiếu.
- **Kiểm soát tồn kho chính xác** theo từng bản sao vật lý (mã vạch), chống tranh chấp khi nhiều độc giả cùng đặt bản cuối.
- **Minh bạch, truy vết được:** phân quyền theo vai trò, Audit Log cho thao tác nhạy cảm.
- **Nhắc nhở tự động** qua thông báo trong ứng dụng và email để giảm trả sách trễ.
- **Báo cáo trực quan** về lượt mượn, sách quá hạn, doanh thu phạt, sách mượn nhiều.

Phiên bản này không cạnh tranh với nền tảng thư viện quy mô lớn mà hướng tới sự đơn giản, dễ triển khai và đúng quy trình thực tế của thư viện nhỏ.

## 2.3 Mục tiêu kinh doanh

| Mã | Mục tiêu | Mô tả |
| --- | --- | --- |
| BO-01 | Số hóa mượn/trả tại quầy | Cho phép thủ thư lập phiếu mượn/trả nhanh chóng bằng mã thẻ độc giả và mã vạch sách. |
| BO-02 | Giảm sai sót tiền phạt | Tự động tính phạt quá hạn (5.000 ₫/cuốn/ngày) và đền bù hỏng/mất (100% giá + 20.000 ₫) thay cho tính tay. |
| BO-03 | Tra cứu và đặt giữ 24/7 | Độc giả tra cứu danh mục, xem tồn kho và đặt giữ sách online (giữ 72 giờ) mà không cần đến thư viện trước. |
| BO-04 | Quản lý kho chính xác | Theo dõi tồn kho tới từng bản sao (mã vạch); tự động cập nhật trạng thái Sẵn sàng/Còn ít/Hết sách; ngăn tranh chấp khi đặt bản cuối. |
| BO-05 | Phân quyền và bảo mật | Phân tách rõ ba vai trò (Reader, Librarian, Admin), xác thực JWT, khóa tài khoản khi đăng nhập sai nhiều lần, ghi Audit Log. |
| BO-06 | Hỗ trợ ra quyết định | Cung cấp dashboard và báo cáo: xu hướng mượn trả, sách mượn nhiều, sách quá hạn, doanh thu phạt; xuất PDF/Excel. |
| BO-07 | Giảm tình trạng quá hạn | Gửi thông báo trong ứng dụng và email nhắc trả sách, nhắc đơn đặt giữ sắp hết hạn, thông báo nợ phạt. |
| BO-08 | Chuẩn bị mở rộng | Kiến trúc cho phép mở rộng sau này sang ứng dụng di động, thanh toán trực tuyến, sách điện tử mà không phải thiết kế lại toàn bộ. |

## 2.4 Chỉ số thành công

Các chỉ số dưới đây là mục tiêu đo lường sau triển khai. Chỉ số kỹ thuật ràng buộc cụ thể nằm ở chương 10.

| Nhóm | Chỉ số | Mục tiêu | Liên quan |
| --- | --- | --- | --- |
| Hệ thống | Độ sẵn sàng | ≥ 99% trong giờ mở cửa (NFR-09); mục tiêu vận hành mở rộng 99,9% trên môi trường Docker | NFR-09 |
| Hệ thống | Thời gian phản hồi API (phía server) | Trung bình dưới 200 ms cho tra cứu, mượn/trả, đặt giữ; thời gian đầu-cuối của tra cứu dưới 2 giây (NFR-02) | NFR-02 |
| Hệ thống | Độ mới của dữ liệu tồn kho trên các client | Mọi client đọc cùng một CSDL qua API; thay đổi tồn kho hiển thị trong vòng 1 giây sau khi giao dịch commit và client làm mới | AD-04 |
| Hệ thống | Kiểm soát đồng thời | 0 lỗi tranh chấp (race condition) khi nhiều độc giả cùng đặt bản sao cuối | BR-39, AC-05 |
| Hệ thống | Độ ổn định ứng dụng WPF | 99,5% phiên không crash trên máy quầy thủ thư | – |
| Nghiệp vụ | Audit Trail | 100% thao tác nhạy cảm được ghi Audit Log | BR-36 |
| Nghiệp vụ | Tính toán | 100% chính xác khi tự tính phạt quá hạn, khóa/mở thẻ độc giả, quét mã vạch mượn/trả | BR-05, BR-06 |
| Nghiệp vụ | Đặt giữ tự động | 100% đơn đặt giữ khóa kho và tự hủy sau đúng hạn giữ (72 giờ mặc định) nếu không nhận | BR-04 |
| Vận hành | Thời gian phục vụ | Giảm 50–70% thời gian xử lý mượn/trả tại quầy so với thủ công/Excel | BO-01 |
| Vận hành | Tỷ lệ trả đúng hạn | Giảm tối thiểu 30% tỷ lệ quá hạn nhờ nhắc lịch; gửi thông báo thành công ≥ 98% | BO-07 |
| Vận hành | Báo cáo quản trị | 100% số liệu chính xác theo thời gian thực | BO-06 |
| Vận hành | Tốc độ triển khai | Đóng gói và đưa vào vận hành trong 3–5 ngày | – |

## 2.5 Tầm nhìn

LIBERO hướng tới trở thành nền tảng quản lý thư viện học thuật gọn nhẹ, thân thiện, giúp độc giả tìm và giữ được cuốn sách cần chỉ trong vài thao tác, đồng thời giúp thủ thư và quản trị viên vận hành thư viện chính xác, minh bạch.

Phiên bản đầu tiên tập trung vào chu trình cốt lõi Tra cứu → Đặt giữ → Mượn → Gia hạn → Trả → Thu phạt, cùng công cụ quản lý kho, người dùng, cấu hình và báo cáo. Lộ trình dài hạn: Desktop WPF (hiện tại) → Web/Ứng dụng di động → Thanh toán phạt trực tuyến → Gợi ý sách thông minh → Tích hợp tài liệu số/Ebook → Nhiều chi nhánh. Hệ thống định hướng software-first: máy quét mã vạch và máy in kết nối như thiết bị nhập liệu và in thông thường của hệ điều hành.

## 2.6 Phạm vi và giới hạn

### 2.6.1 Tính năng chính

| Nhóm | Nội dung | Chi tiết tại |
| --- | --- | --- |
| Authentication & Account | Đăng nhập, đăng ký độc giả, khôi phục mật khẩu qua OTP, hồ sơ cá nhân, khóa tài khoản khi đăng nhập sai | 6.1 |
| Catalog & Discovery | Tra cứu, lọc đa tiêu chí, chi tiết sách, trạng thái tồn kho tự động, yêu thích, đánh giá | 6.3, 6.5 |
| Reservation & Loan (Reader) | Đặt giữ online, hủy đặt giữ, theo dõi sách đang mượn, lịch sử, tiền phạt, gia hạn online | 6.4, 6.6 |
| Counter Operations (Librarian) | Xác nhận/từ chối đơn đặt giữ, mượn bằng thẻ + mã vạch, trả sách, tự tính và thu phạt tiền mặt | 6.4, 6.7 |
| Inventory Management (Librarian) | Quản lý đầu sách và bản sao vật lý, ảnh bìa, import/export Excel | 6.8 |
| Administration (Admin) | Quản lý người dùng và vai trò, khóa/mở khóa, cấu hình tham số và SMTP, Audit Log | 6.2, 6.10 |
| Dashboard & Report | Dashboard theo vai trò, báo cáo xu hướng, top sách, sách quá hạn, doanh thu phạt, xuất PDF/Excel | 6.9 |
| Notification | Thông báo trong ứng dụng (chuông), email tự động, tác vụ nền | 6.11 |
| Kiosk | Chế độ máy tra cứu công cộng cho độc giả | 6.13 |

### 2.6.2 Phạm vi bản phát hành đầu tiên

Hoàn thiện Core Backend API và ứng dụng Desktop WPF. Hỗ trợ nghiệp vụ cơ bản cho một thư viện đơn lẻ với ba vai trò Reader, Librarian, Admin; trọn vẹn quy trình mượn/trả/đặt giữ/phạt, quản lý kho và báo cáo cơ bản; giao diện tiếng Việt, chế độ sáng/tối, bố cục thu gọn khi cửa sổ hẹp.

### 2.6.3 Giới hạn và loại trừ

- Không có ứng dụng di động và không có phiên bản web; client duy nhất của bản 1.0 là ứng dụng Desktop WPF trên Windows. **[HIỆU CHỈNH D-01]**
- Không tích hợp cổng thanh toán trực tuyến; tiền phạt thu bằng tiền mặt tại quầy thủ thư.
- Không quản lý và cho đọc tài liệu số/Ebook; chỉ phục vụ sách vật lý.
- Chưa hỗ trợ chế độ offline; cần kết nối mạng tới máy chủ.
- Chưa hỗ trợ nhiều chi nhánh và liên thư viện.
- Không bao gồm phần cứng (máy quét mã vạch, máy in); thiết bị chỉ cần hoạt động như bàn phím và máy in chuẩn.
- Chưa có quy trình phê duyệt đổi vai trò nhiều cấp (Admin đổi trực tiếp).

## 2.7 Các bên liên quan

| Stakeholder | Giá trị chính | Thái độ / Kỳ vọng |
| --- | --- | --- |
| Độc giả (sinh viên, giảng viên) | Tìm sách nhanh, giữ sách trước, gia hạn và theo dõi nợ phạt từ xa. | Giao diện dễ dùng, thông tin tồn kho chính xác, nhắc hạn kịp thời. |
| Thủ thư | Giảm thao tác thủ công khi mượn/trả/thu phạt; quản lý kho thuận tiện. | Quét mã nhanh, hệ thống tự kiểm tra quy tắc, ít sai sót, có in phiếu. |
| Quản trị viên | Kiểm soát tài khoản, quy tắc, dữ liệu và theo dõi hoạt động. | Bảo mật, có Audit Log, cấu hình linh hoạt không cần can thiệp mã nguồn. |
| Ban quản lý thư viện / Nhà trường | Số liệu hoạt động để ra quyết định mua sắm, đánh giá hiệu quả. | Báo cáo chính xác, xuất được PDF/Excel. |
| Nhóm phát triển & kiểm thử | Tài liệu yêu cầu rõ ràng để thiết kế, lập trình, kiểm thử. | Yêu cầu có mã định danh, truy vết được tới use case và business rule. |

## 2.8 Ưu tiên dự án

| Khía cạnh | Ràng buộc | Mức độ linh hoạt |
| --- | --- | --- |
| Tiến độ | Hoàn thành theo kế hoạch học kỳ (tài liệu 11/2026, sau đó thiết kế kiểm thử và kiểm thử). | Thấp (cố định theo học kỳ). |
| Tính năng | Bắt buộc có chu trình đặt giữ – mượn – trả – phạt và phân quyền ba vai trò. | Báo cáo nâng cao, xuất file, import Excel có thể rút gọn. |
| Chất lượng | Toàn vẹn dữ liệu tồn kho, bảo mật phân quyền, tính phạt chính xác. | Linh hoạt ở hiệu ứng giao diện, chế độ tối. |
| Chi phí / Nguồn lực | Nhóm sinh viên, công nghệ mã nguồn mở. | Trung bình. |

---
<sub>[← 1. Giới thiệu](01-gioi-thieu.md) | [3. Mô tả tổng quan →](03-mo-ta-tong-quan.md)</sub>
