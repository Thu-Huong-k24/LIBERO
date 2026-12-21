<sub>[← 9. Thiết kế quy trình xử lý](09-thiet-ke-quy-trinh-xu-ly.md) | [11. Tiêu chí chấp nhận →](11-tieu-chi-chap-nhan.md)</sub>

# 10. Yêu cầu phi chức năng

## 10.1 Hiệu năng

| ID | Yêu cầu | Ưu tiên | Business Rule | Giải pháp thiết kế |
| --- | --- | --- | --- | --- |
| NFR-01 | Chuyển đổi màn hình ≤ 1 giây. | Medium | – | Điều hướng trong bộ nhớ, không reload shell; dữ liệu màn hình tải async + skeleton. |
| NFR-02 | Tìm kiếm sách và tra cứu lịch sử mượn trả phản hồi < 2 giây trong điều kiện mạng bình thường. | High | – | Index mục 6.7; cột search_text chuẩn hóa có GIN index; phân trang server; cache Redis cho báo cáo. |
| NFR-03 | Đáp ứng đồng thời 50–100 client truy vấn mà không treo server. | Medium | – | Kestrel + connection pool 100; transaction ngắn; không giữ lock qua round-trip UI. |
| NFR-04 | Hỗ trợ khoảng 500–700 tài khoản và danh mục sách mở rộng; danh sách lớn dùng phân trang phía server. | Medium | – | Phân trang server-side mọi danh sách; không load toàn bộ books. |

## 10.2 Bảo mật

| ID | Yêu cầu | Ưu tiên | Business Rule | Giải pháp thiết kế |
| --- | --- | --- | --- | --- |
| NFR-05 | Mật khẩu băm BCrypt; không lưu plain text; App Password SMTP được mã hóa khi lưu. | High | BR-27 | password_hash VARCHAR(255) work factor 12; App Password chỉ ghi. |
| NFR-06 | JWT Bearer bảo vệ mọi API; kiểm tra RBAC tại server cho từng request. | High | BR-32, BR-41, BR-42 | Middleware xác thực + policy phân quyền từng endpoint. |
| NFR-07 | Kết nối Client–Server qua HTTPS (TLS 1.2 trở lên); HTTP bị chuyển hướng 308 sang HTTPS. Áp dụng khi triển khai (reverse proxy TLS); môi trường dev chạy HTTP cục bộ. [HIỆU CHỈNH D-21] | High | – | Reverse proxy TLS; HTTP 308 redirect. |

## 10.3 Độ tin cậy và sẵn sàng

| ID | Yêu cầu | Ưu tiên | Business Rule | Giải pháp thiết kế |
| --- | --- | --- | --- | --- |
| NFR-08 | Mọi giao dịch mượn/trả/đặt giữ/thu phạt bọc trong Database Transaction; dùng Pessimistic Locking cho bản sao cuối. | High | BR-38, BR-39 | FOR UPDATE trên book_copies/books; rollback khi lỗi. |
| NFR-09 | Độ sẵn sàng ≥ 99% trong giờ làm việc của thư viện. | Medium | BR-37 | restart: always trên container; health check; mở cửa T2–T7 07:30–20:00. |
| NFR-10 | Sao lưu dữ liệu tự động hằng ngày lúc 02:00. | Medium | – | BackupJob pg_dump, giữ 7 bản. |

## 10.4 Khả dụng và tương thích

| ID | Yêu cầu | Ưu tiên | Business Rule | Giải pháp thiết kế |
| --- | --- | --- | --- | --- |
| NFR-11 | Giao diện tiếng Việt; thông báo lỗi rõ ràng; hỗ trợ truy cập (AutomationProperties.Name cho điều khiển biểu tượng, đóng hộp thoại bằng Esc, tôn trọng thiết lập giảm hiệu ứng của Windows). [HIỆU CHỈNH D-01] | Medium | BR-45 | Ngôn ngữ thông báo trong catalog lỗi 3.8; quy ước 5.1. |
| NFR-12 | Ứng dụng Desktop WPF chạy trên Windows 10/11 (.NET 8); bố cục co giãn theo kích thước cửa sổ, cửa sổ có chiều rộng tối thiểu 1100 px; sidebar thu gọn/mở rộng bằng nút trên thanh trên cùng (FR-UI-02). [HIỆU CHỈNH D-01, D-21] | Medium | – | Co giãn sidebar; lưới 4/8/24 cột. |

## 10.5 Chất lượng phần mềm

| ID | Yêu cầu | Ưu tiên | Business Rule | Giải pháp thiết kế |
| --- | --- | --- | --- | --- |
| NFR-13 | Kiến trúc 3-Tier Client–Server (WPF Client – ASP.NET Core Web API – PostgreSQL); Repository Pattern và Dependency Injection ở tầng Backend. | High | – | Layers và quyết định kiến trúc AD-01…AD-05. |
| NFR-14 | Tham số nghiệp vụ và SMTP cấu hình động trong CSDL, không cần triển khai lại. | Medium | BR-35 | Bảng system_configs khóa–giá trị, đọc mỗi giao dịch. |

## 10.6 Ràng buộc môi trường triển khai

- Backend và PostgreSQL chạy dạng container Docker (restart: always, health check); reverse proxy chịu trách nhiệm TLS.
- Máy quầy và máy Kiosk dùng cùng bản cài đặt WPF; chế độ Kiosk bật bằng tham số khởi động (FR-KIO-04).
- Máy chủ SMTP do Admin cấu hình; mất kết nối SMTP không làm hỏng giao dịch nghiệp vụ, email được ghi nhận lỗi và gửi lại ở lượt sau.

---
<sub>[← 9. Thiết kế quy trình xử lý](09-thiet-ke-quy-trinh-xu-ly.md) | [11. Tiêu chí chấp nhận →](11-tieu-chi-chap-nhan.md)</sub>
