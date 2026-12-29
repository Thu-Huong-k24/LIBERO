# Hướng dẫn chạy các loại test của LIBERO

Chạy mọi lệnh ở **thư mục gốc repo** (`C:\Users\admin\source\repos\LIBERO`), bằng PowerShell.

## 1. Bảng tổng hợp

| # | Loại test | Công cụ | Vị trí | Cần Docker | Thời gian | Ứng với |
|---|---|---|---|---|---|---|
| 1 | Domain / unit | xUnit | `tests/LIBERO.Api.Tests/Domain` | Không | vài giây | Lab 2 |
| 2 | API tích hợp (PostgreSQL thật) | xUnit + Testcontainers | `tests/LIBERO.Api.Tests` (toàn bộ) | **Có** | ~8 phút | Test Plan tầng API |
| 3 | Test tranh chấp (đồng thời) | xUnit + Testcontainers | `tests/LIBERO.Api.Tests/Concurrency` | **Có** | vài phút | BR-38, BR-39 |
| 4 | Logic client / adapter | LogicHarness (tự viết) | `tests/LIBERO.LogicTests` | Không | ~1 phút | ViewModel, `ApiXxxService` |
| 5 | Validation phía client | NUnit | `labs/Lab3_Lab4/Lab3_Automation_Test/LIBERO.NUnitTests` | Không | vài giây | Lab 3 |
| 6 | Thủ công trên WPF | Chạy tay | `docs/MANUAL_TEST_M1_M5.md` | Có (API thật) | tùy case | Lab 4 System Test, 80 case |

## 2. Lệnh chạy

### 2.1. Domain (Lab 2)

```powershell
dotnet test tests/LIBERO.Api.Tests --filter "FullyQualifiedName~LIBERO.Api.Tests.Domain"
# Một lớp: đổi thành FineRulesTests, LoanRulesTests, RenewalRulesTests, BorrowEligibilityTests, StateMachineTests, VietnamCalendarTests...
dotnet test tests/LIBERO.Api.Tests --filter "FullyQualifiedName~FineRulesTests"
```

### 2.2. API tích hợp và tranh chấp (cần Docker Desktop đang chạy)

```powershell
dotnet test tests/LIBERO.Api.Tests                                              # toàn bộ, ~8 phút
dotnet test tests/LIBERO.Api.Tests --filter "FullyQualifiedName~Concurrency"    # chỉ tranh chấp
dotnet test tests/LIBERO.Api.Tests --filter "FullyQualifiedName~LoginEndpointTests"   # một lớp
```

Test tự tạo PostgreSQL riêng trong container, không đụng DB dev (container `libero-postgres`).

### 2.3. Logic client (LogicHarness)

```powershell
dotnet run --project tests/LogicHarness
```

Cuối log phải có dòng `TỔNG: N đạt, 0 lỗi`. Thoát mã 1 nếu có kiểm tra fail. Bộ này không kiểm XAML, bố cục hay màu sắc.

### 2.4. NUnit (Lab 3)

```powershell
dotnet test labs/Lab3_Lab4/Lab3_Automation_Test/LIBERO.NUnitTests/LIBERO.NUnitTests.csproj
# Chỉ validation email / điện thoại (nơi có lỗi DFID001..004)
dotnet test labs/Lab3_Lab4/Lab3_Automation_Test/LIBERO.NUnitTests/LIBERO.NUnitTests.csproj --filter "FullyQualifiedName~FormValidation"
```

Chỉ chạy được trên Windows (project tham chiếu WPF, `net10.0-windows`).

### 2.5. Thủ công trên WPF (Lab 4 System Test)

1. `docker compose up -d` và đợi `libero-postgres` ở trạng thái `healthy`.
2. Visual Studio: mở `LIBERO.sln`, bấm **Ctrl+F5** (multiple startup: `LIBERO.Api` + `LIBERO`).
3. Chờ API báo `Now listening on: http://localhost:5080`, rồi đăng nhập (mật khẩu chung `12345678`).
4. Làm theo từng case trong `docs/MANUAL_TEST_M1_M5.md`.

Tài khoản demo: `admin@gmail.com`, `libarian@gmail.com`, `user@gmail.com`, `reader2@gmail.com`, `locked@gmail.com`.

## 3. Mẹo khi demo cho giảng viên

- Luôn dùng `--filter` với đúng tên lớp hoặc test được hỏi, đừng chạy toàn bộ khi demo.
- Tìm test theo tên: `dotnet test tests/LIBERO.Api.Tests --list-tests | Select-String "Tên"`.
- Chạy thử trước buổi vấn đáp một lần, vì lần đầu phải restore và build.
- Xem chi tiết từng test đạt/fail: thêm `--logger "console;verbosity=detailed"`.
- Test fail không đồng nghĩa lỗi: bốn case `FormValidation` ở Lab 3 là defect đã ghi trong `Unit Test Defect Log.xls` (DFID001..004).

## 4. Khi gặp lỗi

| Hiện tượng | Nguyên nhân thường gặp | Cách xử lý |
|---|---|---|
| Đăng nhập báo 500 "Hệ thống gặp sự cố" | `libero-postgres` chưa chạy | `docker compose up -d` |
| `dotnet test` API báo không tạo được container | Docker Desktop chưa mở | Mở Docker Desktop, đợi sẵn sàng |
| API không khởi động | Thiếu `Jwt:Key` | Xem `docs/RUN_GUIDE.md` §2.3 |
| WPF hiện dữ liệu mock | Thiếu `src/LIBERO/libero.settings.json` | Xem `docs/RUN_GUIDE.md` §2.4 |
| Trùng cổng 1025/8025 khi bật Mailpit | Đã có Mailpit của project khác | Bỏ qua, dùng cái đang chạy |

## Đo độ phủ mã và đo tải

```bash
bash tools/coverage/run-coverage.sh    # cần Docker; báo cáo HTML ở TestResults/coverage/report
bash tools/loadtest/run-loadtest.sh   # cần Docker và k6; xem docs/PERFORMANCE_REPORT.md
```
