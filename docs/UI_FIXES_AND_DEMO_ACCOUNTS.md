# Đợt sửa giao diện và 3 tài khoản demo (2026-12-03)

Phạm vi: 5 yêu cầu cụ thể, không thiết kế lại ứng dụng. Giới hạn kiểm chứng: môi trường tạo gói không có Windows/WPF nên
**chưa build `src/LIBERO` và chưa chạy giao diện**; phần logic (xác thực, phiên, công thức nền động) đã chạy test thật.

## 1. Khoảng trống bên trái ô nhập (Đăng nhập / Đăng ký / Quên mật khẩu)
- **Nguyên nhân:** `AppTextBox` và `AppPasswordBox` (`Resources/Styles/Inputs.xaml`) gán `Margin="{TemplateBinding Padding}"` cho `PART_ContentHost`,
  trong khi WPF vốn đã tự áp `Padding` cho vùng nội dung ⇒ lề trái bị cộng hai lần (14 + 14 ≈ 29 DIP, khớp khoảng trống ở ảnh chụp). Placeholder dùng
  `Margin = Padding` nên chỉ lệch 14, tức chữ gõ và placeholder cũng không thẳng hàng.
- **Sửa:** bỏ `Margin` trên `PART_ContentHost` ở cả hai template. Giữ nguyên chiều cao, viền, bo góc, màu, Hover/Focus. Style dùng chung nên sửa một chỗ áp cho
  mọi ô nhập, gồm Đăng nhập, Đăng ký, Quên mật khẩu và `PasswordField` (nút mắt, padding phải 52 nay áp một lần).
- **Lưu ý ảnh hưởng:** các ô nhập khác trong ứng dụng dùng cùng style (tìm kiếm kho, hộp thoại...) cũng căn lề đúng 14 thay vì 28.

## 2. Thanh tìm kiếm ở Trang chủ Độc giả
- **Nút "Tìm sách" dạng viên thuốc:** style mới `HeroSearchButton` (`Resources/Styles/ReaderPages.xaml`), template sao chép `AppButtonTemplate` (Hover nâng+sáng,
  Pressed thu 0.98, Disabled mờ) với bo 22 (cao 44), nằm lọt trong khung tìm kiếm bo 28 cao 56 (viền cách 6) nên đồng tâm; căn giữa dọc; giữ màu Gold.
- **Mascot co giãn:** `Views/Reader/ReaderDashboardView.xaml` đặt tên khối hero (`HeroHost`); mascot chỉ hiện khi `ActualWidth` của hero ≥ 860
  (`Converters/MinWidthToVisibilityConverter.cs`, đăng ký `MinWidthToVis`). Dựa vào bề rộng thực tế của khối hero (đã trừ sidebar), không phải kích thước
  cửa sổ cố định; không dùng code-behind. Ẩn mascot không đổi bề rộng hero nên không dao động. Thanh tìm kiếm nay `Stretch` tới tối đa 760 (trước: cố định 640),
  nên khi mascot ẩn thì chiếm phần cột mascot.
- Ở cửa sổ tối thiểu 1100 với sidebar mở, hero rộng ≈ 792 ⇒ mascot ẩn; sidebar thu gọn hoặc cửa sổ rộng hơn thì hiện lại.

## 3. Xóa nút "Thử nghiệm control dữ liệu (demo)"
- Xóa nút khỏi `ReaderDashboardView.xaml` và thuộc tính `ShowDemoTools` (cùng `using LIBERO.Config`) khỏi `ReaderDashboardViewModel` vì chỉ nút đó dùng.
- Giữ nguyên: route/màn `ControlGallery`, `DataControlsGalleryViewModel`, `PlaceholderPageViewModel.ShowDemoTools` (nút ở màn Placeholder), cửa sổ `ThemeGalleryWindow`
  (công cụ kiểm thử nội bộ).

## 4. Nền động theo prototype
Prototype (`.dc`, `position:fixed`, `z-index:0`, không nhận chuột) gồm: vân giấy nâu (`.tx`, opacity .7); 32 họa tiết nổi `.di` (CSS `@keyframes fl`: dịch
`--dx,--dy` và xoay `--dr` ở nửa chu kỳ rồi về, `ease-in-out`, chu kỳ 9-18 s, delay âm); một kính lúp `.dm` bay chéo màn hình (`@keyframes mgv`, 56 s, tuyến tính,
90×95, opacity .3). Chế độ sáng chỉ hiện táo (18); chế độ tối chỉ hiện sách (7) và chồng sách (7) màu đảo (`invert(1) hue-rotate(180deg)`); kính lúp ở cả hai chế độ.
`prefers-reduced-motion`: bỏ animation, kính lúp đứng ở `translate(62vw,58vh) rotate(-12deg)`.
- `Helpers/DecorLayout.cs`: dữ liệu 32 họa tiết và công thức chuyển động (lấy nguyên số liệu từ prototype).
- `Controls/DecorBackground.cs`: một control vẽ bằng `OnRender`, đặt dưới cùng `MainWindow.xaml` (dưới cả khung ứng dụng lẫn màn đăng nhập).
  `IsHitTestVisible=False`. Chuyển động nổi dùng smoothstep thay cho cubic-bezier .42,0,.58,1. Bỏ `blur(.7px)` (khó nhận ra, tốn GPU).
- `Assets/Images/Decor/*-dark.png` (sách, chồng sách, kính lúp: tạo bằng đúng phép biến đổi của CSS) và `paper-noise.png` (vân giấy lát 160×160,
  brush `Brush.PaperNoise` trong `Resources/Images.xaml`).
- `Views/Auth/AuthView.xaml`: nền gốc đổi sang `Transparent` để nền động hiện sau thẻ đăng nhập (như prototype).
- **Vòng đời và hiệu năng:** một instance duy nhất; chỉ đăng ký `CompositionTarget.Rendering` khi đang hiển thị, cửa sổ không thu nhỏ và Windows bật hiệu ứng
  (`SystemParameters.ClientAreaAnimation`, theo dõi thay đổi); giới hạn ~30 khung/giây; `Unloaded` gỡ mọi đăng ký; đổi theme chỉ đổi `IsDark` rồi vẽ lại, không tạo
  animation mới. Tắt hiệu ứng thì vẽ trạng thái tĩnh.
- **Chưa kiểm chứng bằng mắt/đo:** mức CPU/GPU thực tế và độ mượt khi resize cần đo trên Windows.

## 5. Ba tài khoản demo, bỏ chọn vai trò
| Vai trò | Tên đăng nhập | Mật khẩu |
|---|---|---|
| Độc giả | user@gmail.com | 12345678 |
| Thủ thư | libarian@gmail.com (đúng chuỗi được yêu cầu) | 12345678 |
| Quản trị viên | admin@gmail.com | 12345678 |
- `Data/Mock/DemoAccounts.cs` (mới): tên đăng nhập → người dùng trong dữ liệu mẫu (Lê Minh Anh / Nguyễn Thị Lan / Trần Văn Kiên); không đổi email trong hồ sơ mẫu để không phá test cũ.
- `Services/Auth`: `IAuthService.SignInAsync(userName, password)` (bỏ tham số vai trò) trả `AuthenticatedUser` (mã, tên, email, **vai trò từ tài khoản**).
  `MockAuthService` tra tài khoản, kiểm tra mật khẩu (kể cả mật khẩu đã đổi ở Hồ sơ) và trạng thái khóa; sai mật khẩu và tài khoản lạ cùng một thông báo. Các người dùng mẫu khác
  cũng đăng nhập được bằng email hoặc mã với mật khẩu của họ.
- `Services/Session`: `ISessionContext` bỏ `SwitchRole`, thêm `IsSignedIn`, `SignIn(user)`, `SignOut()`. Khởi đầu và sau đăng xuất không có người dùng (không giữ mã, tên, vai trò cũ;
  kho dữ liệu mẫu cũng quên người thao tác).
- `ViewModels/Auth`: `LoginFormViewModel` bỏ `Roles/SelectedRole` (xóa `RoleChoice.cs`); không điền sẵn tài khoản; `Reset()` (khi đăng xuất) xóa cả tên đăng nhập và mật khẩu.
- `ViewModels/Shell/ShellViewModel.cs`: đăng nhập ⇒ `_session.SignIn(user)` ⇒ dựng lại menu và vào trang chủ theo vai trò; không tạo trang nào trước khi đăng nhập; đăng xuất ⇒ `SignOut()`.
  Bỏ `SwitchRoleCommand`, `DemoRoles`, `IsDemoMode` và file `RoleOptionViewModel.cs`.
- **Quyết định cần bạn biết:** tôi cũng bỏ khối "Xem với vai trò (demo)" trong **menu tài khoản** (`Views/Shell/UserMenuView.xaml`), vì đó là cùng cơ chế tự chọn vai trò và cho phép Độc giả tự thành Quản trị
  sau khi đăng nhập. Nếu bạn muốn giữ nó để trình diễn nhanh, báo lại để khôi phục.
- Kiểm tra quyền vẫn ở tầng điều hướng (`PageFactory` + `RouteCatalog.IsRouteAllowed`, BR-32) và các dịch vụ; không dựa vào việc ẩn nút.
- `Views/Auth/LoginFormView.xaml`: bỏ ô "Vai trò (demo)"; dòng ghi chú liệt kê 3 tài khoản mẫu (chỉ hiện khi `IsDemoMode`).
- Các tài liệu giai đoạn cũ (`docs/PHASE2_BUILD_GUIDE.md`, `docs/PHASE3_BUILD_GUIDE.md`) vẫn nhắc ô chọn vai trò: đó là lịch sử, không còn đúng.

## Kiểm thử
- `tests/LogicHarness`: **441 đạt, 0 lỗi** (363 cũ + 78 mới: 3 tài khoản và đăng nhập, phiên đăng nhập/đăng xuất, biểu mẫu đăng nhập, quyền theo route, dữ liệu và công thức nền động).
  Hai stub `ISessionContext` trong test cũ chỉ đổi `SwitchRole` thành các thành viên mới của interface; không xóa hay làm yếu test nào.
- `tools/xaml_check.py src/LIBERO`: 0 lỗi (đã sửa checker để bỏ qua Binding có `ElementName`/`RelativeSource`, đúng như chú thích gốc của nó).
- Biên dịch thử ngoài WPF (project tạm) cho `ShellViewModel`, `AuthViewModel`, `LoginFormViewModel`, `DecorLayout`: phát hiện và sửa một lỗi thật (thiếu tiền tố `DecorKind.`);
  còn lại chỉ có lỗi do kiểu WPF không có (`MotionHelper`).
- **Chưa làm được:** build `src/LIBERO` (không có workload WindowsDesktop và NuGet bị chặn), chạy giao diện, chụp ảnh. Danh sách cần xem bằng mắt ở `README.md` mục 7.
