# LIBERO - Giai đoạn 3: Màn xác thực và control biểu mẫu dùng chung

## Phạm vi và lưu ý về kế hoạch
Giai đoạn 3 theo **kế hoạch đã thống nhất** (bảng thứ tự triển khai): màn xác thực (Đăng nhập, Đăng ký, Quên mật khẩu 3 bước)
và các control nhỏ dùng chung (`FormField`, `PasswordField`, `UnderlineTabs`, `EmptyState`).
Yêu cầu Phase 3 gần đây có nhắc "Dashboard và màn hình Độc giả"; phần đó nằm ở **Giai đoạn 5-6** vì cần bộ control dữ liệu
của Giai đoạn 4 (BookCover, BookCard, StatCard, Pager...). Không làm trong giai đoạn này.

> Mã chưa được build hay chạy thử trên Windows. Nếu có lỗi, gửi lại nguyên văn thông báo lỗi.

## 1. Cách áp dụng
Gói chỉ có **file thay đổi và file mới** (đường dẫn tính từ thư mục gốc workspace). Giải nén đè lên workspace.
Không thêm package NuGet. Rebuild Solution, F5.

**6 file Phase 2 bị ghi đè** (sao lưu trước nếu bạn đã sửa; thay đổi nhỏ và nêu rõ để bạn áp dụng tay nếu cần):

| File | Thay đổi |
|---|---|
| `ViewModels/Shell/ShellViewModel.cs` | Thêm tham số `AuthViewModel auth`, thuộc tính `Auth`, `IsAuthenticated`; đăng ký `Auth.SignedIn`; `OnSignedIn` (vào khung với vai trò đã chọn); `LogoutAsync` giờ quay về màn đăng nhập |
| `MainWindow.xaml` | Khai báo `xmlns:auth`; khung chính ẩn khi `IsAuthenticated = false`; thêm `<auth:AuthView DataContext="{Binding Auth}" .../>` trước các lớp phủ |
| `App.xaml.cs` | Dựng `MockAuthService` + `AuthViewModel`, truyền vào `ShellViewModel` |
| `App.xaml` | Nạp thêm `Resources/Styles/FormControls.xaml` |
| `Resources/DataTemplates.xaml` | Thêm 3 DataTemplate cho biểu mẫu Login/Register/Forgot |
| `Views/Shell/NotificationDrawerView.xaml` | Khối "không có thông báo" dùng control `EmptyState` (hình giống trước) |

## 2. Những gì đã làm
- **Màn xác thực** (thẻ 900 x tối thiểu 600, bo 16): panel trái có logo, mascot trong khung vòm, khẩu hiệu, giờ mở/đóng cửa
  (07:30 - 20:00, Thứ 2 - Thứ 7) kèm trạng thái "Đang mở/đóng cửa" theo giờ máy, cập nhật mỗi phút; panel phải là biểu mẫu.
- **Tab gạch chân có thanh vàng trượt** (0,3 giây; tắt khi Windows bật giảm chuyển động). Chỉ dùng ở màn này, đúng yêu cầu trước đó.
- **Đăng nhập:** kiểm tra bắt buộc; ô "Vai trò (demo)" chỉ khi `IsDemoMode`; thành công thì vào khung ứng dụng, mở trang chủ với vai trò đã chọn.
  Điền sẵn giá trị mẫu ở bản demo như prototype. Khi `IsDemoMode = false`: đăng nhập báo "Dịch vụ xác thực chưa được kết nối" (chưa có backend).
- **Đăng ký:** họ tên, email, SĐT (tùy chọn), CCCD/mã thẻ SV, mật khẩu >= 8 ký tự, nhập lại khớp; email `anh.lm@student.uit.edu.vn` báo đã tồn tại (mock).
- **Quên mật khẩu 3 bước:** email -> OTP 6 số (mẫu `482916`) -> mật khẩu mới; nút quay lại lùi một bước (bước 1 thì về đăng nhập).
- **Nút mắt** ở mọi ô mật khẩu: mặc định ẩn (mắt gạch chéo), bấm thì hiện (mắt mở), không mất nội dung đang gõ.
- Nút gửi hiện "Đang ... " và bị khóa khi đang xử lý (mock có độ trễ ~0,45 giây).
- **Đăng xuất** (menu avatar / sidebar): hộp xác nhận rồi về màn đăng nhập; đăng nhập lại có thể chọn vai trò khác.
- Công tắc sáng/tối ở góc phải màn xác thực.

## 3. Danh sách kiểm tra
- [ ] App mở ở màn đăng nhập (chưa thấy sidebar). Trạng thái "Đang mở/đóng cửa" khớp giờ máy (Chủ nhật luôn "đóng").
- [ ] Bấm tab "Đăng ký": thanh vàng trượt sang phải, biểu mẫu đổi nội dung có hiệu ứng nhẹ.
- [ ] Bỏ trống ô rồi bấm Đăng nhập/Tạo tài khoản: thông báo lỗi đỏ dưới đúng ô, không đóng biểu mẫu.
- [ ] Nút mắt: bấm hiện/ẩn mật khẩu; rê chuột có nền vàng nhạt; Tab tới được nút mắt.
- [ ] Đăng nhập với "Thủ thư"/"Quản trị viên": menu và tên người dùng đổi theo vai trò; toast "Đăng nhập thành công".
- [ ] Quên mật khẩu: nhập email, OTP sai báo lỗi, OTP `482916` sang bước 3, lưu xong về đăng nhập kèm toast.
- [ ] Đăng xuất: về màn đăng nhập; công tắc sáng/tối vẫn hoạt động ở màn này.
- [ ] Ngăn thông báo khi hết thông báo vẫn hiện mascot (EmptyState).

## 4. Quyết định cần biết
- `MockAuthService` **không phải xác thực**: không kiểm tra mật khẩu, không lưu gì. `IAuthService` là chỗ sau này gắn API thật.
- "Ghi nhớ đăng nhập" mới là ô chọn (chưa lưu gì).
- Ô OTP không điền sẵn như prototype; thay bằng dòng gợi ý mã mẫu (chỉ bản demo).
- Khẩu hiệu `R E A D · L E A R N · G R O W` dùng khoảng cách ký tự thủ công vì TextBlock của WPF không có letter-spacing.

## 5. Chưa làm (có chủ đích)
Dashboard và các màn Độc giả (Giai đoạn 4-6), bộ control dữ liệu (Giai đoạn 4), màn Thủ thư/Admin (Giai đoạn 7-8).

## 6. Giai đoạn kế tiếp đề xuất
**Giai đoạn 4: bộ control dữ liệu** (BookCover 8 kiểu, BookCard, StatusBadge, StatCard, Pager, BlockTabs, mock data sách/mượn/người dùng).
Phụ thuộc: Giai đoạn 1-3 (đã có). Sau đó Giai đoạn 5 (Dashboard + Tra cứu + Chi tiết + Đặt giữ + Đang mượn của Độc giả) mới dựng được.
