<sub>[← 10. Yêu cầu phi chức năng](10-yeu-cau-phi-chuc-nang.md) | [12. Ma trận truy vết →](12-ma-tran-truy-vet.md)</sub>

# 11. Tiêu chí chấp nhận

| ID | Tiêu chí chấp nhận | Priority | Use Case |
| --- | --- | --- | --- |
| AC-01 | Người dùng đăng nhập thành công thấy đúng menu/dashboard theo vai trò và gọi API với JWT hợp lệ. | High | UC-01 |
| AC-02 | Không có token hoặc token hết hạn trả 401; có token hợp lệ nhưng ngoài quyền trả 403; tài khoản Locked trả 403 ACCOUNT_LOCKED. [HIỆU CHỈNH D-14] | High | – |
| AC-03 | Độc giả nợ phạt, có sách quá hạn, vượt hạn mức hoặc bị khóa không thể mượn/đặt giữ. | High | UC-06, UC-10 |
| AC-04 | Tồn kho nhất quán sau mượn, trả, đặt giữ, hủy, từ chối, hết hạn giữ. | High | UC-06, UC-07, UC-10, UC-11, UC-16 |
| AC-05 | Khi 2 độc giả cùng đặt bản sao cuối, chỉ 1 request thành công, request còn lại nhận 409. | High | UC-06 |
| AC-06 | Phạt quá hạn và đền bù hỏng/mất được tính đúng theo BR-05, BR-06. | High | UC-11 |
| AC-07 | Thay đổi cấu hình có hiệu lực ngay cho giao dịch tiếp theo. | Medium | UC-15 |
| AC-08 | Trả sách trong chính ngày DueDate không phát sinh phạt; trả sau 1 ngày lịch phát sinh đúng 1 × FineRate mỗi cuốn. [BỔ SUNG D-05] | High | UC-11 |
| AC-09 | Nhập sai OTP lần thứ 5 làm OTP vô hiệu; phải yêu cầu OTP mới. [BỔ SUNG D-09] | Medium | UC-03 |
| AC-10 | Độc giả đã có đơn Pending/Confirmed cho một đầu sách thì đặt giữ lại đầu sách đó nhận 409 DUPLICATE_RESERVATION. [BỔ SUNG D-06] | Medium | UC-06 |
| AC-11 | Ở chế độ Kiosk, sau KioskIdleMinutes không thao tác ứng dụng tự đăng xuất và xóa dữ liệu phiên. [BỔ SUNG D-03] | Medium | UC-01 |
| AC-12 | Phiếu Overdue hiển thị phạt tạm tính đúng OverdueDays × FineRate nhưng chưa tạo bản ghi Fine cho tới khi trả sách. [BỔ SUNG D-04] | Medium | UC-19, UC-11 |

---
<sub>[← 10. Yêu cầu phi chức năng](10-yeu-cau-phi-chuc-nang.md) | [12. Ma trận truy vết →](12-ma-tran-truy-vet.md)</sub>
