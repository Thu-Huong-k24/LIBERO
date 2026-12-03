# Audit giao diện LIBERO: đối chiếu HTML prototype và cửa sổ ứng dụng

Ngày: 2026-12-01. Nguồn đối chiếu: `LIBERO___Web_Prototype.html`. Phạm vi: toàn bộ màn hình của prototype.

## 0. Giới hạn của lần kiểm tra này (đọc trước)
- Môi trường tạo gói **không có Windows/WPF**: không build được `src/LIBERO`, không chạy được ứng dụng, không chụp được ảnh. Mọi mục "Cửa sổ" ở phần 3 mới được **hiện thực trong code và kiểm tra tĩnh**, chưa được thử thật.
- Đối chiếu là **tự động trên văn bản và số liệu**, không phải so sánh điểm ảnh: token màu, số đo bố cục, toàn bộ chuỗi hiển thị, danh sách màn hình/hộp thoại. Sai lệch thuần thị giác (khoảng cách, bóng đổ, hiệu ứng hover) cần bạn xem trên máy.

## 1. Kết quả đối chiếu tự động
| Hạng mục | Kết quả |
|---|---|
| Token màu (17 màu × 2 theme sáng/tối) | 34/34 khớp prototype |
| Số đo bố cục (sidebar 252/76, topbar 72, ô nhập 52, nút 40/32, bo góc 4/8/12/16, padding trang 28, thẻ 20, khoảng cách 16) | Khớp toàn bộ |
| Màn hình prototype có view tương ứng | 16/16 (13 màn theo route + 3 biểu mẫu xác thực); Dashboard có 3 biến thể theo vai trò |
| Hộp thoại/lớp phủ | Có: xác nhận, khóa tài khoản, thêm/sửa người dùng, bản sao sách, thông báo, ngăn thông báo, menu tài khoản, toast. **Mới:** Hồ sơ cá nhân (Thủ thư/Quản trị). Thiếu: Nhập Excel |
| Chuỗi hiển thị | 363 chuỗi văn bản thuần của prototype: 268 có trong WPF; 95 khác cách diễn đạt hoặc là tính năng chưa làm (xem phần 2) |

## 2. Bảng chênh lệch và hướng xử lý
| # | Mức | Màn hình | Thành phần | HTML prototype | WPF trước khi sửa | Hướng xử lý | Trạng thái |
|---|---|---|---|---|---|---|---|
| 1 | Critical | Cửa sổ | Thanh tiêu đề + nút điều khiển | (Prototype chạy trong trình duyệt, không có) Yêu cầu của dự án: logo, tên, tên màn hình, Thu nhỏ/Phóng to/Đóng | Không có thanh tiêu đề, không có nút | `TitleBarView` ở cấp `MainWindow` + `WindowChrome` | **Đã sửa** (chưa chạy thử) |
| 2 | Major | Cửa sổ | Màu thanh tiêu đề | (yêu cầu) sáng hơn nền Espresso | — | Thêm `TitleBarBrush` (sáng #654734; tối #3B2A20) | **Đã sửa** |
| 3 | Major | Cửa sổ | Logo / icon ứng dụng | Logo = mascot "focus" trong ô kem `#FFF5E6`, chữ LIBERO | Ban đầu dùng ảnh chồng sách (sai nhận diện) | Dùng đúng logo của Sidebar; tạo lại `libero.ico` từ mascot | **Đã sửa** |
| 4 | Major | Menu tài khoản | Hồ sơ cá nhân (Thủ thư/Quản trị) | Hộp thoại: avatar, họ tên, email, mật khẩu, Hủy/Lưu | Chỉ thông báo "sẽ thêm ở Giai đoạn 8" | `StaffProfileDialog` qua `IUserService`; đổi mật khẩu theo BR-27 | **Đã sửa** + 10 test |
| 5 | Major | Yêu thích | Ô lọc trên thanh trên cùng | "Lọc sách yêu thích…" | Ô lọc bị tắt | `WishlistViewModel` lọc theo tên/tác giả/ISBN/ký hiệu, có trạng thái "Không có sách phù hợp" | **Đã sửa** + 4 test |
| 6 | Major | Quản lý kho sách | Nhập sách từ Excel | Hộp thoại chọn file, xem trước dòng hợp lệ/lỗi | Không có | Cần thư viện đọc Excel và lưu bản sao thật; prototype tự mô phỏng "đọc 3 dòng" | **Chưa làm** (có chủ đích) |
| 7 | Major | Chi tiết sách, Sách của tôi | Đánh giá & nhận xét | Form sao + nhận xét, chỉ khi đã mượn và trả (BR-10) | Chưa mô hình hóa | `LIBERO.Contracts/Reviews` đã có DTO; cần Model/Service mới | **Chưa làm** (đã ghi ở `BUSINESS_DECISIONS.md`) |
| 8 | Minor | Dashboard (3 vai trò), Báo cáo, tab Quầy | Ô lọc ở thanh trên | Lọc nội dung hiển thị / quét mã bằng Enter | Ô lọc tắt | Cần cơ chế lọc theo từng bảng/thẻ | **Chưa làm** |
| 9 | Minor | Menu tài khoản | Đăng xuất | Đăng xuất ngay | Có hộp thoại xác nhận trước khi đăng xuất | Giữ (an toàn hơn), ghi nhận là khác biệt có chủ đích | Giữ nguyên |
| 10 | Minor | Nhiều màn | Câu chữ phụ đề, placeholder, toast | Có tham chiếu BR-xx, dấu "…" | Bỏ BR-xx, dùng "..." và diễn đạt riêng | Chỉ khác cách diễn đạt, nội dung tương đương | Giữ nguyên |

Các thành phần còn khác prototype: dòng 6, 7, 8 (và dòng 9 có chủ đích).

## 3. Báo cáo cửa sổ (trạng thái hiện thực; chưa thử trên Windows)
| Hạng mục | Cách hiện thực | Đã kiểm tra thực tế? |
|---|---|---|
| Logo và tên LIBERO | `TitleBarView`: mascot trong ô kem + chữ LIBERO (font tiêu đề, đậm) | Chưa |
| Tên màn hình ở giữa | `ShellViewModel.WindowTitle` → `RouteCatalog.GetWindowTitle` (Đăng nhập/Đăng ký/Quên mật khẩu hoặc tên route theo vai trò) | Logic: có (test); hiển thị: chưa |
| Thu nhỏ / Phóng to / Khôi phục / Đóng | `SystemCommands` + `CommandBinding` ở `MainWindow`; icon và lệnh nút giữa đổi theo `WindowState` | Chưa |
| Kéo cửa sổ, nhấp đúp để phóng to/khôi phục | `WindowChrome.CaptionHeight=40`; các nút đặt `IsHitTestVisibleInChrome=True` | Chưa |
| Đổi cỡ 4 cạnh, 4 góc | `ResizeBorderThickness=6` (về 0 khi đang phóng to) | Chưa |
| Kích thước | 1366×820 (gồm thanh tiêu đề), tối thiểu 1100×700, `SizeToContent=Manual`, `Normal`, `CenterScreen` | Đọc code: có; chạy: chưa |
| Phóng to trong vùng làm việc, không che Taskbar | `MaximizedWindowBounds` (WM_GETMINMAXINFO, không ghi đè MinTrackSize) | Tính toán struct: có; chạy: chưa |
| Thanh tiêu đề không mất khi đổi màn hình/đăng nhập/đăng xuất | Nằm ngoài vùng nội dung và ngoài phần ẩn/hiện Auth–Shell | Chưa |
| Đăng xuất ≠ Đóng | Đăng xuất: menu tài khoản → `LogoutCommand` (xác nhận, `IsAuthenticated=false`, `Auth.Reset`, đóng ngăn thông báo). Đóng: nút ✕ → thoát ứng dụng | Logic đọc code; chưa chạy |

## 4. Kiểm thử
- `tests/LogicHarness`: **363 đạt, 0 lỗi** (23 test mới: 9 tên màn hình, 10 Hồ sơ cá nhân, 4 lọc Yêu thích; cộng 340 test cũ).
- `tools/xaml_check.py src/LIBERO`: 0 lỗi, 9 chú ý (thông tin, không phải lỗi).
- `LIBERO.Contracts` build Release: 0 lỗi, 0 cảnh báo.
- `src/LIBERO` (WPF): **chưa build** (không có workload WindowsDesktop và không tải được NuGet trong môi trường tạo gói).
- `tests/LIBERO.UnitTests`, `tests/LIBERO.ApiTests`: bản workspace nhận được chỉ có thư mục `bin/obj`, không có mã nguồn test nên không chạy được (đã bỏ khỏi gói). Mã test API nằm ở nhánh `API`.
