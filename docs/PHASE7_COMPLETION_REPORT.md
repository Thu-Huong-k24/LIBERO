# Báo cáo hoàn thành Giai đoạn 7 - Giao diện Quản trị viên

## Màn hình

| Màn hình | File | Chức năng |
|---|---|---|
| Tổng quan | `Views/Admin/AdminDashboardView.xaml`, `AdminDashboardViewModel` | Hero không mascot; 4 thẻ: Tổng người dùng, Tài khoản khóa, Phạt thu tháng này, Lượt mượn tháng này; 4 thao tác nhanh (mở đúng màn/tab); biểu đồ 6 tháng; 5 hoạt động gần nhất. |
| Quản lý người dùng | `UserManagementView.xaml`, `UserManagementViewModel` | Tìm theo tên/email/mã, lọc vai trò và trạng thái, phân trang, **Thêm**, **Sửa** (gồm đổi vai trò), **Khóa** (hộp thoại bắt buộc lý do), **Mở khóa** (xác nhận). |
| Cấu hình & Audit log | `SystemConfigView.xaml`, `SystemConfigViewModel` | Tab 1: MaxBooks, LoanDays, FineRate, ReserveHours, giờ mở cửa; Lưu / Khôi phục mặc định. Tab 2: SMTP + Gửi email thử + Lưu. Tab 3: nhật ký chỉ đọc, tìm kiếm, lọc nhóm/kết quả, phân trang. |
| Báo cáo (dùng chung với Thủ thư) | `Views/Reports/ReportsView.xaml`, `ReportsViewModel` | Chọn kỳ; 3 KPI có xu hướng; biểu đồ mượn/trả; doanh thu phạt; top 5 sách; sách quá hạn; **Xuất CSV**. |
| Hộp thoại | `UserEditorDialogView`, `LockReasonDialogView` | Biểu mẫu có lỗi theo từng ô; khóa cần lý do. |

Mọi nút trên các màn này đều gắn lệnh thật; không có nút trang trí. Trạng thái đã có: đang tải, rỗng, lỗi + Thử lại, lỗi biểu mẫu, toast thành công, hộp thoại xác nhận.

## Số liệu được tính từ dữ liệu gốc

Tổng quan và Báo cáo do `MockReportService` tính từ `MockDataSeed.Loans/Users/AuditLog`, không có số cứng. Test cố tình kiểm chéo: KPI = đếm trực tiếp phiếu; cột tháng cuối = KPI; thu phạt tại quầy làm tăng "Phạt thu tháng này" đúng số tiền; trả sách quá hạn làm giảm "Quá hạn"; lập phiếu làm tăng "Lượt mượn".

## Luật nghiệp vụ áp dụng

BR-26 (email/mã duy nhất), BR-27 (mật khẩu ≥ 8), BR-29 (tài khoản khóa không mượn/đặt giữ), BR-30 (khóa cần lý do, không tự khóa), BR-32 (phân quyền), BR-33 (mã và tạo người dùng), BR-34 (đổi vai trò ghi nhật ký), BR-35 (tham số, không hồi tố), BR-36 (nhật ký chỉ đọc). Giả định loại B: xem D-12..D-23 trong `BUSINESS_DECISIONS.md`.

## Kiểm thử (đạt 169/169)

Quản lý người dùng 35, Cấu hình 30, Audit Log 12, Báo cáo/Tổng quan (dịch vụ) 26, phân quyền route 6, hộp thoại 9, ViewModel Người dùng 15, ViewModel Cấu hình & Audit 21, ViewModel Báo cáo & Tổng quan 15.

## Còn thiếu / hạn chế

- Xuất PDF/Excel chưa có (D-22). Gửi email thật, lưu bền nhật ký chờ backend.
- `TrendChart` là điều khiển vẽ tay mới; **chưa chạy thử trong WPF**, nên cần xem bằng mắt (độ rộng cột, nhãn trục, chế độ tối).
