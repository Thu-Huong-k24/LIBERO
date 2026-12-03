# Hướng dẫn dựng và kiểm tra

## Dự án WPF
Yêu cầu: Windows, .NET 8 SDK, Visual Studio 2022 hoặc `dotnet` CLI.
```
dotnet build LIBERO/LIBERO.csproj
dotnet run --project LIBERO/LIBERO.csproj
```
Không thêm gói NuGet nào so với Giai đoạn 6 (`MaterialDesignThemes 5.1.0`). `Assets\Images\**\*.png` đã được `LIBERO.csproj` nhúng, nên ảnh mascot mới không cần sửa csproj.

## Kiểm thử logic (không cần WPF)
```
dotnet run --project tests/LogicHarness
```
Kết quả mong đợi: `TỔNG: 340 đạt, 0 lỗi`.

## Kiểm tra tĩnh XAML
```
python3 tools/xaml_check.py LIBERO Views
```

## Đổi vai trò demo
Menu người dùng (góc trên phải) → chọn Độc giả / Thủ thư / Quản trị viên. Mỗi lần đổi, `DemoSessionContext` báo cho kho dữ liệu mẫu biết người thao tác để Audit Log ghi đúng.

## Lưu ý về dữ liệu mẫu
Dữ liệu nằm trong bộ nhớ và được dựng lại mỗi lần chạy. Mật khẩu mẫu mặc định là `12345678` (chỉ dùng cho màn Đổi mật khẩu).
