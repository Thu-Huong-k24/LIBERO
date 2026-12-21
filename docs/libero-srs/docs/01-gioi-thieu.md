<sub>[← README](../README.md) | [2. Yêu cầu kinh doanh →](02-yeu-cau-kinh-doanh.md)</sub>

# 1. Giới thiệu

## 1.1 Mục đích

Tài liệu này là **Đặc tả yêu cầu phần mềm tổng hợp (Consolidated SRS)** của hệ thống quản lý thư viện trực tuyến **LIBERO – Online Library Management System (LMS)**, phiên bản 1.0. Tài liệu hợp nhất sáu tài liệu độc lập của dự án (Vision and Scope, SRS, Business Rule, Use Case Specification, List of requirements, SDD) thành một nguồn duy nhất, có đánh mã và truy vết được từ mục tiêu kinh doanh đến yêu cầu, quy tắc nghiệp vụ, use case, màn hình, API và bảng dữ liệu.

Tài liệu mô tả đầy đủ tính năng, giao diện và ràng buộc kỹ thuật cho Backend (ASP.NET Core Web API trên .NET 10) và Frontend Desktop (WPF .NET 8). Phiên bản 1.0 phục vụ vận hành tại quầy cho Thủ thư và Admin, đồng thời hỗ trợ Độc giả tra cứu, đặt giữ sách trực tiếp trên máy công cộng (Kiosk) và trên máy cá nhân có cài ứng dụng.

## 1.2 Quy ước tài liệu

- **Ngôn ngữ:** tiếng Việt; thuật ngữ kỹ thuật giữ nguyên tiếng Anh để chính xác trong lập trình.
- **Từ khóa yêu cầu:** "phải" là bắt buộc; "không được" là cấm; "nên" là khuyến nghị; "có thể" là tùy chọn.
- **Thang ưu tiên:** Rất cao (Critical) > Cao (High) > Trung bình (Medium) > Thấp (Low). Bảng FR, DR, NFR, AC dùng High/Medium/Low tương ứng Cao/Trung bình/Thấp; mức "Rất cao" chỉ dùng cho nhóm tính năng và Business Rule.
- **Ký hiệu "–"** trong một cột nghĩa là không áp dụng.
- **Dấu hiệu nguồn gốc:** mục có nhãn **[BỔ SUNG]** là nội dung mới thêm khi hợp nhất, cần nhóm xác nhận; nhãn **[HIỆU CHỈNH]** là nội dung đã sửa so với tài liệu gốc. Toàn bộ danh sách nằm ở Phụ lục D.

Bảng dưới liệt kê các loại mã định danh. Chương 12 là ma trận truy vết đầy đủ.

| Tiền tố | Ý nghĩa | Ví dụ | Định nghĩa tại |
| --- | --- | --- | --- |
| BO-xx | Mục tiêu kinh doanh | BO-02 | Chương 2 |
| BR-xx | Quy tắc nghiệp vụ (Business Rule) | BR-39 | Chương 4 |
| UC-xx | Use case | UC-10 | Chương 5 |
| FR-<nhóm>-xx | Yêu cầu chức năng | FR-DESK-03 | Chương 6 |
| SCR-xx | Màn hình giao diện | SCR-12 | Chương 7, Phụ lục C |
| DR-xx | Yêu cầu dữ liệu | DR-04 | Chương 8 |
| NFR-xx | Yêu cầu phi chức năng | NFR-08 | Chương 10 |
| AC-xx | Tiêu chí chấp nhận | AC-05 | Chương 11 |
| AD-xx | Quyết định kiến trúc | AD-02 | Chương 3 |
| `ApiErrorCodes` | Mã lỗi ứng dụng (`ApiError.Code`) trả về trong response lỗi | CONCURRENCY_CONFLICT | Mục 7.5 |
| RS-xxxx | Mã đơn đặt giữ (Reservation) | RS-0042 | Chương 4, 8 |
| TX-xxxx | Mã phiếu mượn (Loan) | TX-0731 | Chương 4, 8 |

## 1.3 Đối tượng đọc và gợi ý đọc

| Người đọc | Nên đọc | Lý do |
| --- | --- | --- |
| Lập trình viên Backend | Chương 3, 4, 7, 8, 9 | Kiến trúc, quy tắc nghiệp vụ, hợp đồng API, lược đồ CSDL, transaction và khóa. |
| Lập trình viên Frontend (WPF) | Chương 5, 6, 7, Phụ lục C | Use case, yêu cầu theo màn hình, hợp đồng API, thông báo lỗi. |
| Nhóm kiểm thử (QA) | Chương 4, 5, 9, 11, 12 | Quy tắc, luồng, điều kiện biên, tiêu chí chấp nhận, truy vết FR ↔ UC ↔ BR. |
| Quản lý dự án | Chương 1, 2, 3, 6 | Mục tiêu, phạm vi, tiến độ, danh sách tính năng. |
| Giảng viên / hội đồng | Chương 1, 2, 12, Phụ lục D | Phạm vi, tính đầy đủ, truy vết và các hiệu chỉnh khi hợp nhất. |
| Agent / công cụ tự động | Chương 12 trước, rồi theo mã | Bắt đầu từ ma trận truy vết, đi theo mã FR, BR, UC, SCR để lấy đúng đoạn cần. |

## 1.4 Phạm vi dự án

Hệ thống hỗ trợ quản lý thư viện tập trung, phân quyền ba vai trò (Reader, Librarian, Admin). Trọng tâm là tra cứu tồn kho theo thời gian thực, tự động hóa mượn/trả bằng mã vạch, xử lý đơn đặt giữ 72 giờ và tự tính phạt quá hạn để cập nhật trạng thái kho và thẻ độc giả. Chu trình cốt lõi: **Tra cứu → Đặt giữ → Mượn → Gia hạn → Trả → Thu phạt**. Phạm vi chi tiết và phần ngoài phạm vi nằm ở mục 2.6.

## 1.5 Tài liệu nguồn

| Tài liệu gốc | Nội dung | Được hợp nhất vào |
| --- | --- | --- |
| vision_and_scope.docx | Yêu cầu kinh doanh, tầm nhìn, phạm vi | Chương 2, mục 3.4 |
| SRS.docx | Tính năng hệ thống, giao diện, dữ liệu, phi chức năng, chấp nhận | Chương 3, 6, 7, 8, 10, 11 |
| Business-rule.docx | 45 luật nghiệp vụ, ma trận phân quyền | Chương 4 |
| Usecase_specification.docx | 20 use case chi tiết, sơ đồ use case | Chương 5 |
| List of requirements.xlsx | Danh sách phẳng FR, DR, NFR, AC | Đối chiếu với chương 6, 8, 10, 11 (khớp 100%) |
| SDD.docx | Kiến trúc, mô hình, xử lý, API, GUI, CSDL, truy vết | Chương 3, 7, 8, 9, 12, Phụ lục B, C |

---
<sub>[← README](../README.md) | [2. Yêu cầu kinh doanh →](02-yeu-cau-kinh-doanh.md)</sub>
