<sub>[← Phụ lục A. Bảng thuật ngữ](phu-luc-a-bang-thuat-ngu.md) | [Phụ lục C. Đặc tả màn hình giao diện →](phu-luc-c-dac-ta-man-hinh-giao-dien.md)</sub>

# Phụ lục B. Nhật ký quyết định hiệu chỉnh

Bảng liệt kê các điểm mâu thuẫn hoặc thiếu sót trong tài liệu gốc và cách bản SRS này xử lý. Nhóm cần xác nhận trước khi chốt (xem Phụ lục D).

| Mã | Vấn đề trong tài liệu gốc | Cách xử lý trong SRS này | Vị trí |
| --- | --- | --- | --- |
| D-01 | SRS/SDD ghi ứng dụng web (Chrome/Edge/Firefox, HttpOnly cookie, aria-label) trong khi mã nguồn và SDD là Desktop WPF. | Thống nhất client duy nhất là WPF .NET 8; sửa NFR-11/12/13 và quy ước giao diện. | 1.x, 7.1, 10 |
| D-02 | Vision and Scope ghi SQL Server, mã nguồn dùng PostgreSQL 16. | Dùng PostgreSQL 16; cú pháp khóa theo PostgreSQL. | 2.x, 8 |
| D-03 | Mục tiêu có đặt giữ trên máy công cộng nhưng không có FR nào. | Thêm nhóm FR-KIO-01…04, tham số KioskIdleMinutes, AC-11, UC-01 [A4]. | 6.13, 4.6 |
| D-04 | BR-17 được tham chiếu ở nhiều nơi nhưng không có định nghĩa; phạt tạm tính không có FR. | Thêm BR-17, FR-LOAN-05, AC-12. | 4.3.3, 6.6 |
| D-05 | Số ngày trễ: SDD 3.3 dùng floor, 3.5 dùng ceil, BR-05 không nêu rõ. | Quy tắc ngày lịch Asia/Ho_Chi_Minh: max(0, ngày trả − ngày hạn). | 4.4, 9.3, AC-08 |
| D-06 | BR-15 không nói gì về đặt giữ trùng cùng đầu sách. | Thêm điều kiện chưa có đơn Pending/Confirmed cùng đầu sách; lỗi 409 DUPLICATE_RESERVATION. | 4.3.2, AC-10 |
| D-07 | BR-07 viết mơ hồ "điều kiện nghiệp vụ đã xác định". | Nêu rõ: không có phiếu Overdue (BR-17). | 4.3.1 |
| D-08 | UC dùng đường dẫn /api/..., SDD dùng /api/v1/... và khác tên tham số. | Thống nhất theo hợp đồng ở 7.4 (tiền tố /api/v1). Thay bằng D-20. | 5.4, 7.4 |
| D-09 | BR-31 không giới hạn số lần nhập sai OTP dù bảng có attempt_count < 5. | Bổ sung giới hạn 4 lần sai, lần thứ 5 vô hiệu OTP. | 4.3.7, AC-09 |
| D-10 | Mã AD-03 trong SDD là phần sót từ tài liệu mẫu khác. | Bỏ AD-03, giữ nguyên các mã còn lại. | 2.x |
| D-11 | Ma trận SDD tham chiếu endpoint wishlist/review nhưng danh mục endpoint không có. | Bổ sung 5 endpoint ở 7.4.2.9. | 7.4 |
| D-12 | Refresh token ở HttpOnly cookie, không phù hợp client WPF. | Trả trong body, client giữ trong bộ nhớ phiên; thêm FR-AUTH-09 và bảng refresh_tokens. Thay bằng D-20 (không dùng refresh token). | 6.1, 7.4.1, 12.1 |
| D-13 | FR-AUTH-03 (khóa tài khoản) ưu tiên Medium trong khi BR-28 mức Cao. | Nâng lên High. | 6.1 |
| D-14 | Mã 401 và 403 bị dùng lẫn (khóa tài khoản, thiếu quyền). | 401: thiếu/hết hạn token hoặc sai thông tin đăng nhập; 403: tài khoản khóa hoặc ngoài quyền. | 5.4, 6.1, 11 |
| D-15 | Lịch tác vụ nền khác nhau giữa UC-20 và SDD. | Dùng một lịch duy nhất ở 9.6. | 5.4, 9.6 |
| D-16 | Một số NFR có từ ngữ không đo được hoặc theo web. | Viết lại cho khớp WPF và có giải pháp thiết kế. | 10 |
| D-17 | Thiếu DR cho Notifications.Level, SystemConfigs, Reviews; một số bảng từ điển dữ liệu lệch cột. | Thêm DR-09, DR-10, DR-11; căn lại cột. | 8.3, 8.5 |
| D-18 | SQL mẫu đặt giữ trong SDD không chạy được (IF ngoài PL/pgSQL, nối chuỗi interval). | Viết lại SQL hợp lệ; phần điều kiện chuyển lên Service. | 9.4 |
| D-19 | DR-10 cho FineRate ≥ 0 trong khi Contracts, API và CHECK của DB yêu cầu > 0 (UC-15 [E1]: giá trị phải là số dương); DR-09 và mục 8.3.12 mô tả cột value_type nhưng schema lưu config_value dạng JSONB và ép kiểu bằng CHECK theo từng khóa. | FineRate > 0 (FineRate = 0 làm BR-05 mất tác dụng); bỏ cột value_type, mô tả kiểu theo schema thực tế. Ngoại lệ E-01, E-02 trong Test Report. | 4.6, 8.3.12, 8.5, 8.6 |
| D-20 | Mục 7.4, 7.5 và các UC mô tả API theo SDD (tiền tố /api/v1, envelope data/error, Idempotency-Key, mã lỗi ERR_*, access token 15 phút + refresh token 7 ngày), khác hợp đồng thực tế `LIBERO.Contracts` v2.2.0. | Hợp đồng chính thức là `LIBERO.Contracts` (route /api/…, trả thẳng DTO, `ApiError` với `ApiErrorCodes`, JWT 480 phút, không refresh token theo D-A3). Viết lại 7.4, 7.5, cột API của ma trận 12.1; FR-AUTH-09, DR-12, bảng refresh_tokens không áp dụng. | 5, 6.1, 7.4, 7.5, 8.3.15, 8.5, 8.8, 11, 12.1 |
| D-21 | Mô tả hạ tầng và dữ liệu theo thiết kế cũ: EF Core 8/ASP.NET Core 8, 15 bảng, LiveCharts, sidebar tự thu gọn dưới 821 px, bảng việc G-01…G-11 theo schema 11 bảng. | Cập nhật theo repo: API .NET 10 + EF Core 10, WPF .NET 8; schema 16 bảng (thêm email_outbox, book_authors); cửa sổ tối thiểu 1100 px, sidebar thu gọn bằng nút; NFR-07 áp dụng khi triển khai; viết lại 8.9; chương 9 cập nhật thứ tự khóa, SQL đặt giữ (có book_copy_id), luồng thu phạt theo `CashCollected`, sơ đồ lớp miền theo schema. | 3.1.1, 8, 8.9, 9, 10 |
| D-22 | Phụ lục C mô tả một số phần tử khác giao diện hiện hành (nút gửi lại OTP, chip lọc, ô sắp xếp, import, export Excel/PDF, in phiếu/biên nhận) và bảng C.7 theo cấu trúc thư mục cũ. | Ghi theo giao diện thực tế: phần đã có ghi đúng hành vi (xuất CSV ở client cho kho sách và báo cáo, tab thay cho chip, sắp xếp cố định); phần chưa có ghi "Chưa hiện thực"; viết lại C.7. | Phụ lục C |

---
<sub>[← Phụ lục A. Bảng thuật ngữ](phu-luc-a-bang-thuat-ngu.md) | [Phụ lục C. Đặc tả màn hình giao diện →](phu-luc-c-dac-ta-man-hinh-giao-dien.md)</sub>
