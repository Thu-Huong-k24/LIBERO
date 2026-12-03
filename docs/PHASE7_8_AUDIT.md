# Kiểm toán trước Giai đoạn 7-8

Đối chiếu bản Giai đoạn 6 (chủ dự án chốt) với yêu cầu Giai đoạn 7 và 8. Nguồn: bản mã Phase 6, SRS/BR, tài liệu cập nhật.

## 1. Trạng thái màn hình trước khi làm

| Vai trò | Route | Trước | Sau |
|---|---|---|---|
| Độc giả | Tổng quan, Tra cứu, Chi tiết sách, Đặt giữ, Mượn/Lịch sử | Màn thật | Giữ nguyên (Tổng quan thêm mascot khung tròn) |
| Độc giả | Yêu thích | Placeholder | **Màn thật** (`WishlistView`) |
| Độc giả | Tài khoản | Placeholder | **Màn thật** (`AccountView`) |
| Thủ thư | Tổng quan, Mượn/Trả, Quản lý kho, Thêm/Sửa sách | Màn thật | Giữ, sửa theo bản sao + mã vạch |
| Thủ thư | Báo cáo | Placeholder | **Màn thật** dùng chung (`ReportsView`) |
| Admin | Tổng quan, Người dùng, Báo cáo, Cấu hình & Audit | Placeholder | **Màn thật** (4 màn) |

Sau Giai đoạn 8, không còn mục menu nào của ba vai trò trỏ tới trang placeholder. (`ControlGallery` là màn thử nghiệm giao diện cho nhà phát triển.)

## 2. Khoảng trống đã tìm thấy và cách xử lý

| # | Phát hiện | Xử lý |
|---|---|---|
| 1 | Mascot của Độc giả không nằm trong khung tròn như prototype; Thủ thư chưa có mascot #4. | Style `MascotCircle`/`MascotCircleImage`; ảnh `mascot-librarian.png` (tách nền). |
| 2 | `BookCopy` chưa có trong mô hình mock; tồn kho chỉ là số đếm. | Thêm `BookCopy`, `CopyStatus`, `CopyCondition`; số lượng của `Book` tính từ danh sách bản sao. |
| 3 | Mượn/trả chưa theo mã vạch từng bản; hỏng/mất không rõ ràng. | Quét mã vạch `LB-xxxxxx`; hỏng/mất → `Unavailable` (quyết định D-01). |
| 4 | Dữ liệu mẫu ít, báo cáo không có xu hướng. | Sinh 260 phiếu lịch sử xác định (LCG) từ 01/2026. |
| 5 | Luật BR-26..BR-36 (người dùng, cấu hình, audit) chưa có dịch vụ. | Thêm `IUserService` mở rộng, `ISystemSettingsService`, `IAuditLogService`, `IReportService`. |
| 6 | Tham số nghiệp vụ là hằng số. | `LoanPolicy` đọc từ `SystemSettings`; phiếu chụp lại mức phạt (không hồi tố). |
| 7 | Không có lớp phân quyền route. | `RouteCatalog.IsRouteAllowed` + kiểm tra trong `PageFactory`. |
| 8 | Nợ phạt chỉ chặn, không có chỗ thu. | Nút "Thu tiền mặt" ở Quầy mượn (D-26). |
| 9 | Nhật ký không ghi người thực hiện đúng khi đổi vai trò demo. | `DemoSessionContext` đồng bộ `MockDataSeed.CurrentUserId/Name`. |

## 3. Việc không làm (có chủ đích)

- Đánh giá/xếp hạng sách (D-08).
- Xuất PDF/Excel, Import Excel (cần thư viện, D-22).
- Gửi email thật, xác thực thật, lưu bền Audit Log (chờ backend).
- Màn "Chi tiết sách" của Thủ thư (D-31).
