# Hướng dẫn dựng và kiểm tra

> Hướng dẫn đầy đủ chạy WPF kèm API thật + PostgreSQL xem tại `docs/RUN_GUIDE.md` và `README.md`.

## Dự án WPF
Yêu cầu: Windows, .NET 8 SDK, Visual Studio 2022/2026 hoặc `dotnet` CLI.
```powershell
dotnet build src/LIBERO/LIBERO.csproj
dotnet run --project src/LIBERO/LIBERO.csproj
```
Gói NuGet chính: `MaterialDesignThemes 5.1.0`. `Assets\Images\**\*.png` đã được `src/LIBERO/LIBERO.csproj` nhúng.

## Backend API
Yêu cầu: .NET 10 SDK và Docker Desktop (PostgreSQL cổng `5433`).
```powershell
dotnet build src/LIBERO.Api/LIBERO.Api.csproj
dotnet test tests/LIBERO.Api.Tests
```

## Kiểm thử logic (không cần WPF)
```powershell
dotnet run --project tests/LogicHarness
```

## Kiểm tra tĩnh XAML
```powershell
python tools/xaml_check.py src/LIBERO
```

## Tài khoản đăng nhập demo
Mật khẩu chung: `12345678` (`user@gmail.com` / `22520001`, `libarian@gmail.com` / `NV0007`, `admin@gmail.com` / `AD0001`). Chi tiết chế độ Mock và chế độ API thật xem `docs/RUN_GUIDE.md`.
