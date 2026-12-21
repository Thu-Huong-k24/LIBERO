<sub>[← Phụ lục C. Đặc tả màn hình giao diện](phu-luc-c-dac-ta-man-hinh-giao-dien.md)</sub>

# Phụ lục D. Câu hỏi mở cần nhóm xác nhận

1. Kiosk (D-03): xác nhận KioskIdleMinutes mặc định 5 phút và việc Kiosk cho phép đăng ký tài khoản mới. **Còn mở; Kiosk chưa hiện thực.**
2. Phạt tạm tính (D-04): xác nhận Overdue chỉ hiển thị số tiền, không chặn thêm điều kiện nào ngoài BR-07. **Đã chốt theo hiện thực:** chỉ hiển thị, bản ghi Fine tạo khi trả sách (TC-LOAN-001…003).
3. Ngày lịch (D-05): xác nhận trả trong ngày DueDate là không phạt, kể cả khi trả sau giờ đóng cửa. **Đã chốt theo hiện thực:** tính theo ngày lịch giờ Việt Nam, trả 23:59 ngày DueDate không phạt (TC-DESK-001, 003).
4. Refresh token (D-12): xác nhận bảng refresh_tokens lưu băm và thu hồi khi đổi mật khẩu. **Đóng:** không dùng refresh token (D-20).
5. Đặt giữ trùng (D-06): xác nhận đơn Expired/Cancelled/Rejected không chặn đặt lại. **Đã chốt theo hiện thực** (TC-RES-001…004).
6. Hạn giữ: đơn Pending chưa được xác nhận vẫn hết hạn theo ReserveHours; xác nhận đây là mong muốn. **Đã chốt theo hiện thực:** job ExpireReservations hết hạn cả Pending và Confirmed.
7. Hình prototype GUI và sơ đồ gốc trong SDD chưa được nhúng; cần file nguồn nếu muốn dùng nguyên bản.

---
<sub>[← Phụ lục C. Đặc tả màn hình giao diện](phu-luc-c-dac-ta-man-hinh-giao-dien.md)</sub>
