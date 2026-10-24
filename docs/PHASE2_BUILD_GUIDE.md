# LIBERO - Giai đoạn 2: Khung ứng dụng và điều hướng (build trên Windows)

Phạm vi: MainWindow + shell, sidebar thu gọn/mở rộng, thanh trên, điều hướng MVVM (có nút quay lại),
menu theo vai trò, đổi sáng/tối, dialog + toast dùng chung, trang placeholder, đổi vai trò demo (`IsDemoMode`).
**Chưa có:** màn hình nghiệp vụ, xác thực, backend, lớp nền trang trí, màn đăng nhập (Giai đoạn 3).

> Mã chưa được build hay chạy thử trên Windows. Nếu có lỗi, gửi lại nguyên văn thông báo lỗi.

## 1. Cách đưa file vào workspace
Gói chỉ chứa **file thay đổi và file mới** (đường dẫn tính từ thư mục gốc `LIBERO_Workspace`).
Giải nén đè lên workspace, giữ nguyên cấu trúc.

**7 file có sẵn trong workspace bị ghi đè** (6 file Phase 1 + `MainWindow` mặc định; sao lưu trước nếu bạn đã sửa):

| File | Thay đổi |
|---|---|
| `src/LIBERO/Services/Theming/ThemeService.cs` | Sửa lỗi API: dùng `SetBaseTheme(BaseTheme.Dark/Light)` (Phase 1 gọi `Theme.Dark/Light`, không tồn tại trong MaterialDesignThemes 5.1.0) |
| `src/LIBERO/Resources/Themes/Colors.Light.xaml` | Thêm 4 brush: `ToggleTrackBrush`, `ToggleBorderBrush`, `ToggleKnobBrush`, `ToggleIconOnKnobBrush` |
| `src/LIBERO/Resources/Themes/Colors.Dark.xaml` | Thêm 4 brush như trên |
| `src/LIBERO/Controls/Icon.cs` | Thêm hàm khởi tạo static đặt `DefaultStyleKey` (không đổi hành vi) |
| `src/LIBERO/App.xaml` | Bỏ `StartupUri`; nạp thêm Converters, Tabs, ThemeToggle, Navigation, DataTemplates |
| `src/LIBERO/App.xaml.cs` | Dựng dịch vụ (composition root) và mở `MainWindow` |
| `src/LIBERO/MainWindow.xaml(.cs)` | Trở thành khung ứng dụng |

Nếu bạn đã tự sửa `ThemeService.cs` hoặc `Colors.*.xaml`: chỉ cần giữ bản của bạn, thêm 4 brush `Toggle*` vào hai file màu
(và đảm bảo dòng `SetBaseTheme` dùng `BaseTheme`).

## 2. Build và chạy
Không thêm package mới (vẫn chỉ `MaterialDesignThemes 5.1.0`). Rebuild Solution, F5.
App mở với vai trò Độc giả, theo chế độ sáng/tối của Windows.

## 3. Danh sách kiểm tra
- [ ] Nút menu (☰) thu gọn sidebar 252 -> 76 px và mở lại; chữ menu ẩn khi thu gọn, rê chuột hiện tên.
- [ ] Menu theo vai trò: Độc giả 6 mục (nhóm "Cá nhân"), Thủ thư 4 mục, Admin 4 mục. Đổi vai trò: avatar > "Xem với vai trò (demo)".
- [ ] Bấm mục sidebar đổi nội dung trang; mục đang chọn tô màu caramel; rê chuột tô xanh olive.
- [ ] Trang placeholder > "Đi tới màn hình khác": xuất hiện nút quay lại góc trên trái; bấm quay lại về đúng trang và vị trí cuộn.
- [ ] Công tắc sáng/tối: núm trượt 0,3 giây; icon đang chọn đổi màu. Windows bật "giảm chuyển động" thì đổi chỗ ngay.
- [ ] Chuông: ngăn thông báo trượt từ phải, thông báo nghiêm trọng nền đỏ + icon cảnh báo + nhãn "Quan trọng"; bấm thông báo thì mở trang liên quan.
- [ ] Toast (4 nút trên placeholder) tự ẩn sau ~3,6 giây; hộp thoại đóng bằng Hủy, nút quay lại, Esc hoặc nhấn ra ngoài.
- [ ] Ô tìm kiếm trên thanh trên bị khóa (placeholder chưa có danh sách để lọc), đúng quy tắc prototype.
- [ ] Đặt `AppConfig.IsDemoMode = false` thì mất menu đổi vai trò và khối kiểm tra trên placeholder.

## 4. Quyết định thiết kế cần biết
- Dialog/toast tự dựng thay vì `DialogHost` của MD để khớp prototype (nền mờ, thẻ 440px, nút quay lại góc trái).
- Chưa có màn đăng nhập (Giai đoạn 3): "Đăng xuất" chỉ hiện hộp xác nhận rồi đặt lại vai trò Độc giả (demo). Không có xác thực thật.
- `ThemeGalleryWindow` (Phase 1) vẫn còn trong project nhưng không còn là cửa sổ khởi động. Muốn xem lại: tạm thời đặt
  `StartupUri="Views/Testing/ThemeGalleryWindow.xaml"` vào App.xaml và bỏ phần tạo MainWindow trong `App.xaml.cs`.
- Khôi phục vị trí cuộn khi quay lại hoạt động với cuộn của khung (ScrollViewer ngoài).
