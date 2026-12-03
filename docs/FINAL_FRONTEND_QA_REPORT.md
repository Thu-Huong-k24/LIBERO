# Báo cáo QA giao diện cuối (Giai đoạn 6-8)

## Đã chạy thật

| Kiểm tra | Cách chạy | Kết quả |
|---|---|---|
| Logic nghiệp vụ + ViewModel | `dotnet run --project tests/LogicHarness` | **340 / 340 đạt** (Giai đoạn 6: 117, Giai đoạn 7: 169, Giai đoạn 8: 54); chạy lặp lại 2 lần không chập chờn. |
| Biên dịch Models, Data, Services/Data, ViewModels | Cùng harness (.NET 8, không WPF) | Không lỗi. |
| Kiểm tra tĩnh XAML | `python3 tools/xaml_check.py LIBERO Views` | XML hợp lệ; `x:Class` khớp code-behind và namespace; mọi `StaticResource`/`DynamicResource`, icon và `clr-namespace` đều tồn tại; đường dẫn `{Binding}` mức trang khớp thuộc tính của ViewModel. Checker bỏ qua hai mẫu không xác định được khi chưa chạy: icon gán động (`Kind="{Binding ...}"` ở thanh bên và cửa sổ thử giao diện) và binding `DataContext.X` trong mẫu hàng. Kết quả: **0 lỗi** (8 cảnh báo là các view con không có ViewModel đăng ký trong DataTemplates nên không kiểm tra binding). Checker không thay thế việc biên dịch XAML thật. |
| Giữ nguyên file không liên quan | So byte với bản Giai đoạn 6 | 68 file gốc dùng LF giữ nguyên byte; file tôi tạo/sửa dùng CRLF theo quy ước dự án. |

## KHÔNG chạy được (nói rõ để tránh hiểu nhầm)

- **Không biên dịch dự án WPF**: môi trường chặn NuGet (NU1301/403), nên không khôi phục được `MaterialDesignThemes` và targeting pack WPF. Lỗi biên dịch nằm trong phần chỉ WPF mới thấy (ví dụ `TrendChart.cs`, code-behind, XAML) vẫn có thể còn.
- **Không chạy ứng dụng, không chụp màn hình**: chưa xác minh bố cục, màu, khung tròn mascot, biểu đồ, chế độ tối, hoạt ảnh, cuộn, tương phản.
- **Không kiểm thử tự động bằng UI** (UI Automation) và không kiểm thử hiệu năng với 10-20 nghìn bản ghi (dữ liệu mẫu chỉ có 18 sách).

## Việc người nhận nên làm đầu tiên

1. `dotnet build LIBERO/LIBERO.csproj` trên Windows và gửi lại toàn bộ lỗi nếu có.
2. Chạy lần lượt ba vai trò (menu vai trò demo) và đi qua danh sách dưới đây.
3. Xem bằng mắt: khung tròn mascot (Độc giả/Thủ thư), `TrendChart` (sáng/tối), hộp thoại Bản sao (rộng 860 px), bảng Audit log (7 cột).

## Danh sách thử tay (smoke test)

**Độc giả**: Tổng quan → Tra cứu → mở sách → đặt giữ/hủy → Yêu thích (bỏ một sách) → Tài khoản (sửa hồ sơ; đổi mật khẩu với mật khẩu hiện tại `12345678`).
**Thủ thư**: Quầy mượn (quét `LB-000001`...; thu nợ độc giả 22520205) → Trả sách (Tốt/Hỏng/Mất) → Quản lý kho (hộp thoại Bản sao) → Báo cáo → Xuất CSV.
**Admin**: Tổng quan → Người dùng (thêm, sửa, đổi vai trò, khóa có lý do, mở khóa) → Cấu hình (đổi MaxBooks rồi mượn thử bằng tài khoản Thủ thư) → Audit log (xem dòng vừa tạo) → Báo cáo.

## Giới hạn đã biết

Xem D-08, D-22, D-26, D-30, D-31 trong `BUSINESS_DECISIONS.md` và câu hỏi C-1.
