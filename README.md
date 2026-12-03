# LIBERO — Hệ thống quản lý thư viện (WPF, .NET 8)

Ứng dụng desktop WPF theo mô hình MVVM, giao diện Espresso theo HTML prototype. Phiên bản này chạy bằng **dịch vụ mock
(dữ liệu mẫu trong bộ nhớ)**, chưa kết nối API hay cơ sở dữ liệu. Backend ASP.NET Core + PostgreSQL nằm ở nhánh `API`
của kho git (xem mục 5).

## 1. Yêu cầu môi trường
- Windows 10 (1809+) hoặc Windows 11. WPF **không** chạy trên Linux/macOS.
- **.NET SDK 8.0.x** (project nhắm `net8.0-windows`).
- Visual Studio 2022 17.8 trở lên, workload **".NET desktop development"** (hoặc dùng `dotnet` CLI).
- Internet ở lần restore đầu để tải gói NuGet `MaterialDesignThemes 5.1.0`.

## 2. Mở, restore và build
**Visual Studio:** mở `LIBERO.sln` → chọn startup project **LIBERO** → Build ▸ Rebuild Solution.

**Dòng lệnh:**
```powershell
dotnet restore LIBERO.sln
dotnet build  LIBERO.sln -c Release
```
Nếu trước đó từng chạy bản cũ: đóng LIBERO, xóa thư mục `bin` và `obj` của `src/LIBERO`, rồi Rebuild.

## 3. Chạy ứng dụng
```powershell
dotnet run --project src/LIBERO -c Release
```
hoặc nhấn F5 trong Visual Studio. Cửa sổ mở ở giữa màn hình, 1366 × 820 (đã gồm thanh tiêu đề), tối thiểu 1100 × 700.

**Đăng nhập demo** (`IsDemoMode = true` trong `src/LIBERO/Config/AppConfig.cs`): không còn ô chọn vai trò. Vai trò do
**tài khoản đăng nhập** quyết định; dịch vụ xác thực mock (`MockAuthService`) tra tài khoản trong dữ liệu mẫu và kiểm tra
mật khẩu. Ba tài khoản demo (định nghĩa ở `src/LIBERO/Data/Mock/DemoAccounts.cs`):

| Vai trò | Tên đăng nhập | Mật khẩu | Hồ sơ |
|---|---|---|---|
| Độc giả | `user@gmail.com` | `12345678` | Lê Minh Anh (22520001) |
| Thủ thư | `libarian@gmail.com` (viết đúng như yêu cầu) | `12345678` | Nguyễn Thị Lan (NV0007) |
| Quản trị viên | `admin@gmail.com` | `12345678` | Trần Văn Kiên (AD0001) |

Đây chỉ là tài khoản mẫu để trình diễn, không phải tài khoản thật; không dùng mật khẩu này ở nơi khác. Mật khẩu đổi ở màn
Hồ sơ có hiệu lực cho lần đăng nhập sau trong cùng lần chạy. Đăng xuất xóa phiên (mã, tên, vai trò) và cả ô tên đăng nhập/mật khẩu.
Mã OTP của luồng quên mật khẩu: `482916`.

## 4. Kiểm thử
Bộ kiểm thử logic không cần WPF (chạy được cả trên Linux/macOS):
```powershell
cd tests/LogicHarness
dotnet run
```
Kết quả mong đợi: `TỔNG: 441 đạt, 0 lỗi`. Kiểm tra XAML tĩnh (cần Python 3):
```powershell
python tools/xaml_check.py src/LIBERO
```
Giao diện (cửa sổ, nút điều khiển, bố cục) **không có test tự động**; cần kiểm tra thủ công theo `docs/WINDOW_AND_PROTOTYPE_AUDIT.md`.

## 5. Cấu hình database / API
- **Bản WPF này không dùng database.** Tất cả dịch vụ là `Mock*Service` trong `src/LIBERO/Services` và dữ liệu mẫu ở `src/LIBERO/Data/Mock`. Thay thế bằng dịch vụ API ở `App.xaml.cs` (composition root) khi backend sẵn sàng.
- Thư mục `database/` (mới thêm, lấy nguyên từ nhánh `API`) chứa script PostgreSQL tham chiếu: `scripts/0001_init_schema.sql`, `seed/`, `tests/`, `erd/`. WPF không đọc các file này.
- Mã nguồn API (`src/LIBERO.Api`) **không nằm trong thư mục làm việc này**; nó ở nhánh `API` trong `.git`. Để xem mà không ảnh hưởng thay đổi hiện tại:
  `git worktree add ../LIBERO_API API`. Hướng dẫn chạy API: `docs/API_DESIGN_AND_RUN_GUIDE.md` trên nhánh đó.
- Project `LIBERO.Contracts` (DTO dùng chung) có trong solution và build bình thường.

## 6. Cấu trúc
```
src/LIBERO            Ứng dụng WPF (Views, ViewModels, Services, Data/Mock, Resources, Controls, Helpers)
src/LIBERO.Contracts  DTO/hợp đồng dùng chung cho API và client
tests/LogicHarness    Dự án chạy bộ kiểm thử logic (nạp tests/LIBERO.LogicTests/*.cs)
tools/                xaml_check.py, extract_prototype_assets.py
docs/                 Báo cáo các giai đoạn, quyết định nghiệp vụ, audit giao diện
database/             Script PostgreSQL tham chiếu (từ nhánh API)
```
Cửa sổ chính dùng thanh tiêu đề tự vẽ (`Views/Shell/TitleBarView.xaml`) trên nền `WindowChrome`; việc kéo, đổi cỡ và
snap do Windows xử lý, giới hạn phóng to theo vùng làm việc nằm ở `Helpers/MaximizedWindowBounds.cs`.

## 7. Chưa hoàn thiện / cần kiểm tra thủ công
- Chưa build và chạy WPF trong môi trường tạo gói này (không có Windows). **Cần build và chạy thử trên Windows.**
- Cần xác nhận bằng mắt (đợt sửa giao diện mới): (1) ô Email/Mật khẩu ở Đăng nhập, Đăng ký, Quên mật khẩu không còn khoảng trống bên trái, chữ và placeholder thẳng hàng; (2) nút "Tìm sách" hình viên thuốc, thử Hover/Nhấn/Vô hiệu; (3) kéo hẹp cửa sổ tới 1100 px (sidebar mở): mascot tự ẩn và thanh tìm kiếm mở rộng, mở rộng lại thì mascot hiện; (4) nền động ở cả Sáng và Tối, đổi theme khi đang chạy, và khi tắt hiệu ứng trong Windows (Settings > Accessibility > Visual effects > Animation effects) nền đứng yên; (5) đăng nhập lần lượt 3 tài khoản, đăng xuất, đăng nhập tài khoản khác.
- Cần xác nhận bằng mắt (đợt trước): thanh tiêu đề, nút Thu nhỏ/Phóng to/Khôi phục/Đóng, kéo cửa sổ, nhấp đúp để phóng to, đổi cỡ 4 cạnh/4 góc, phóng to không che Taskbar (thử thêm DPI 125%/150% và Taskbar ở các cạnh).
- Chưa có: Import Excel cho kho sách, đánh giá/nhận xét sách, lọc ô trên cùng ở Dashboard/Báo cáo/tab Quầy (xem bảng trong audit).
- Dữ liệu và xác thực hiện là giả lập (mock), mất khi đóng ứng dụng.
