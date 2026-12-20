# Hướng dẫn chạy LIBERO (WPF + API + PostgreSQL)

Hướng dẫn chạy ứng dụng trên máy phát triển Windows. Có hai chế độ:

| Chế độ | Khi nào dùng | Cần gì |
|---|---|---|
| **A. WPF với API thật** | Test, demo, nghiệm thu (mặc định nên dùng) | Docker Desktop, .NET 8 + .NET 10 SDK |
| **B. Chỉ WPF, dữ liệu mock** | Làm giao diện, không cần backend | .NET 8 SDK |

Chi tiết sâu hơn: API ở `src/LIBERO.Api/README.md`; cờ nối WPF với API ở `src/LIBERO/Services/Api/README.md`; kịch bản test tay ở `docs/MANUAL_TEST_M1_M5.md`.

## 1. Yêu cầu

- Windows 10 (1809+) hoặc Windows 11. WPF không chạy trên Linux/macOS.
- **.NET SDK 8.0** (WPF `net8.0-windows`, Contracts `net8.0`) và **.NET SDK 10.0** (API `net10.0`). Kiểm tra: `dotnet --list-sdks`.
- **Visual Studio 2026** (workload ".NET desktop development" và "ASP.NET and web development"). Visual Studio 2022 thường không build được project `net10.0`: khi đó chạy API bằng dòng lệnh (mục 4.2), chỉ dùng Visual Studio cho WPF.
- **Docker Desktop** (PostgreSQL 16 và Mailpit chạy trong container).

## 2. Cài đặt lần đầu (chế độ A)

Tất cả lệnh chạy bằng PowerShell ở **thư mục gốc repo**.

### 2.1. Database và hộp thư giả

```powershell
# Chỉ PostgreSQL
docker compose up -d

# Kèm Mailpit (bắt buộc nếu test gửi email / OTP)
docker compose --profile mail up -d
```

- `libero-postgres`: PostgreSQL ở `localhost:5433`, database `libero`, user `libero`, mật khẩu `libero_dev` (mặc định; đổi được bằng biến `POSTGRES_DB`, `POSTGRES_USER`, `POSTGRES_PASSWORD`, `POSTGRES_PORT` trong file `.env` ở thư mục gốc, không commit). Schema và dữ liệu tham chiếu tạo tự động từ `database/scripts/0001_init_schema.sql` và `database/seed/0002_seed_reference_data.sql`, **chỉ khi volume còn trống** (lần chạy đầu, hoặc sau `docker compose down -v`).
- `libero-mailpit` (khi bật `--profile mail`): nhận email ở cổng 1025 (đã bật `MP_SMTP_AUTH_ACCEPT_ANY=1`), xem thư ở http://localhost:8025.
- Container đặt `restart: unless-stopped`: chỉ cần chạy lệnh này **một lần**; sau đó mỗi khi Docker Desktop mở, chúng tự chạy lại.
- Nếu báo trùng cổng 1025/8025 (máy đã có Mailpit của project khác): bỏ qua, dùng luôn Mailpit đang chạy.

### 2.2. Dữ liệu demo

```powershell
Get-Content -Raw -Encoding UTF8 database/dev-seed/0001_dev_seed.sql |
  docker exec -i libero-postgres psql -U libero -d libero -v ON_ERROR_STOP=1 `
    -c "SET libero.allow_dev_seed = 'on'" -f -
```

Gồm 30 thể loại, 12 đầu sách (mã vạch `LB-B001-1`…), 5 tài khoản demo (mục 3.3). Chạy lại nhiều lần vẫn an toàn (không ghi đè). Chỉ dùng cho máy phát triển.

Tùy chọn nạp thêm dữ liệu mở rộng (xem chi tiết tại `database/dev-seed/README.md`): `0002_extra_books.sql` (+1.000 đầu sách / 3.483 bản sao) và `0003_demo_reviews.sql` (+20 độc giả phụ, +2.706 lượt mượn & đánh giá tiếng Việt).

### 2.2.1. Nạp thêm 1.000 đầu sách để khám phá danh mục

Nếu muốn màn Tra cứu có nhiều dữ liệu hơn bộ demo mặc định, nạp thêm `0002_extra_books.sql`:

```powershell
Get-Content -Raw -Encoding UTF8 database/dev-seed/0002_extra_books.sql |
  docker exec -i libero-postgres psql -U libero -d libero -v ON_ERROR_STOP=1 `
    -c "SET libero.allow_dev_seed = 'on'" -f -
```

Sau khi tải lại ứng dụng hoặc màn Tra cứu, danh mục có **1.012 đầu sách** thay vì 12. Script có thể chạy lại an toàn. Khi chạy kịch bản `docs/MANUAL_TEST_M1_M5.md`, dùng các kết quả mong đợi ghi cho trường hợp đã nạp `0002_extra_books.sql`; các số đếm tổng sẽ khác bộ demo cơ bản.

### 2.3. Secret của API

API **không khởi động** nếu thiếu `Jwt:Key`. Lưu bằng user-secrets (nằm trong hồ sơ Windows, không vào repo):

```powershell
dotnet user-secrets set "ConnectionStrings:Default" "Host=localhost;Port=5433;Database=libero;Username=libero;Password=libero_dev" --project src/LIBERO.Api
dotnet user-secrets set "Jwt:Key" ([Convert]::ToBase64String([Security.Cryptography.RandomNumberGenerator]::GetBytes(48))) --project src/LIBERO.Api
dotnet user-secrets set "DataEncryption:Key" ([Convert]::ToBase64String([Security.Cryptography.RandomNumberGenerator]::GetBytes(32))) --project src/LIBERO.Api
```

- `DataEncryption:Key` chỉ cần khi lưu App Password SMTP ở màn Cấu hình; thiếu thì API vẫn chạy nhưng lưu App Password lỗi 500. **Đặt một lần rồi giữ nguyên**: đổi khóa thì App Password đã lưu không đọc lại được.
- Kiểm tra đã đặt những khóa nào: `dotnet user-secrets list --project src/LIBERO.Api`.
- Không commit các giá trị này (`CLAUDE.md` §6).

### 2.4. Bật cờ API cho WPF

Tạo file `src/LIBERO/libero.settings.json` (đã nằm trong `.gitignore`, mỗi máy tự tạo):

```json
{
  "Api": {
    "BaseUrl": "http://localhost:5080",
    "TimeoutSeconds": 30,
    "UseAuth": true,
    "UseCatalog": true,
    "UseBooks": true,
    "UseReservations": true,
    "UseLoans": true,
    "UseUsers": true,
    "UseConfig": true,
    "UseReports": true,
    "UseNotifications": true
  }
}
```

- Khi build, file tự được chép ra cạnh `LIBERO.exe` (`src/LIBERO/bin/<Debug|Release>/net8.0-windows/`). Sửa file thì **Rebuild** project `LIBERO`.
- Nên bật **tất cả** cờ: nhóm nào tắt sẽ dùng mock với id riêng, không khớp id của API.
- Thay cho file: biến môi trường `Api__UseAuth=true`, `Api__BaseUrl=...` (biến môi trường thắng file).
- Mẫu đầy đủ: `src/LIBERO/libero.settings.example.json`.

### 2.5. Visual Studio: chạy cả API và WPF

1. Mở `LIBERO.sln`.
2. Chuột phải **Solution 'LIBERO'** → **Configure Startup Projects…**
3. Chọn **Multiple startup projects**, đặt **Action = Start** cho `LIBERO.Api` và `LIBERO`; dùng mũi tên đưa `LIBERO.Api` lên trên.

## 3. Mỗi lần chạy

### 3.1. Các bước

1. Mở **Docker Desktop**, đợi báo đang chạy. Kiểm tra: `docker ps` phải thấy `libero-postgres` (trạng thái `healthy`).
2. Visual Studio: bấm **Ctrl+F5** (*Debug → Start Without Debugging*).
3. Đợi cửa sổ console của API hiện `Now listening on: http://localhost:5080`. Kiểm tra nhanh: mở http://localhost:5080/health, phải thấy `{"status":"ok",...}`.
4. Đăng nhập trên cửa sổ WPF.

### 3.2. Vì sao dùng Ctrl+F5 thay cho F5

API báo lỗi nghiệp vụ (sai mật khẩu, hết sách, trùng đơn giữ…) bằng `ApiException`, được middleware bắt và trả 401/409 đúng. Khi chạy bằng **F5** (có debugger), Visual Studio vẫn **dừng lại ở mỗi exception này** và hiện màn hình mã nguồn, dù ứng dụng đã xử lý đúng. Khi demo hoặc test tay, luôn dùng **Ctrl+F5**.

Nếu cần F5 để gỡ lỗi: trong khung báo exception, bỏ tick *"Break when this exception type is user-unhandled"* cho `LIBERO.Api.Middleware.ApiException` (hoặc *Debug → Windows → Exception Settings*). Visual Studio vẫn dừng ở lỗi thật.

### 3.3. Tài khoản demo

Mật khẩu chung: `12345678`.

| Vai trò | Đăng nhập (email hoặc mã) | Ghi chú |
|---|---|---|
| Admin | `admin@gmail.com` / `AD0001` | Bị bỏ qua nếu đã có Admin tạo từ biến bootstrap (xem `src/LIBERO.Api/README.md`) |
| Thủ thư | `libarian@gmail.com` / `NV0007` | Email viết đúng như vậy (thiếu chữ "r") |
| Độc giả | `user@gmail.com` / `22520001` | |
| Độc giả | `reader2@gmail.com` / `22520002` | Thử truy cập chéo giữa hai độc giả |
| Độc giả bị khóa | `locked@gmail.com` / `22520003` | Thử luồng tài khoản bị khóa |

Mã thẻ thư viện của độc giả (dùng ở Quầy mượn) xem ở màn Tài khoản, hoặc cột "Mã" ở Quản lý người dùng của Admin.

## 4. Các cách chạy khác

### 4.1. Chế độ B: chỉ WPF, dữ liệu mock

Xóa `src/LIBERO/libero.settings.json` (hoặc đặt mọi cờ `Use*` thành `false`), Rebuild `LIBERO`, chạy riêng project `LIBERO`. Không cần Docker hay API. Mock chỉ có 3 tài khoản demo: `user@gmail.com`, `libarian@gmail.com`, `admin@gmail.com` (mật khẩu `12345678`, dữ liệu khác DB). OTP mẫu của luồng quên mật khẩu: `482916`.

### 4.2. Dòng lệnh

```powershell
# Cửa sổ 1: API (để mở)
dotnet run --project src/LIBERO.Api

# Cửa sổ 2: WPF, sau khi API hiện "Now listening"
dotnet run --project src/LIBERO
```

Hoặc chạy thẳng `src/LIBERO/bin/Debug/net8.0-windows/LIBERO.exe` sau khi build.

## 5. Build và test

```powershell
dotnet build src/LIBERO.Contracts
dotnet build src/LIBERO.Api
dotnet build src/LIBERO                    # WPF, chỉ trên Windows
dotnet run --project tests/LogicHarness    # test logic client/adapter, thoát mã 1 nếu có test fail
dotnet test tests/LIBERO.Api.Tests         # test backend, cần Docker Desktop đang chạy (Testcontainers)
```

- `LogicHarness` không kiểm XAML, bố cục hay màu sắc; giao diện phải kiểm tay.
- `LIBERO.Api.Tests` tự tạo PostgreSQL riêng trong container, **không** đụng DB dev. Toàn bộ bộ test mất khoảng 8 phút.

## 6. Xử lý sự cố

| Hiện tượng | Nguyên nhân | Cách xử lý |
|---|---|---|
| Console API báo `Thiếu Jwt:Key` rồi tắt | Chưa đặt secret | Mục 2.3 |
| API báo không kết nối được database; đăng nhập lỗi 500 | Docker Desktop chưa chạy hoặc container dừng | Mở Docker Desktop; `docker ps`; nếu không thấy `libero-postgres` thì `docker compose up -d` |
| Visual Studio dừng ở `throw InvalidCredentials()` hoặc exception khác | Đang chạy bằng F5 | Dùng Ctrl+F5 (mục 3.2) |
| Đăng nhập đúng mật khẩu vẫn báo sai, hoặc dữ liệu khác DB | WPF đang chạy mock | Kiểm `libero.settings.json` (mục 2.4), Rebuild `LIBERO` |
| WPF báo lỗi cấu hình ngay khi mở | `libero.settings.json` sai định dạng (thừa dấu phẩy, giá trị không phải `true`/`false`, URL sai) | Sửa theo mẫu mục 2.4 |
| Lần đăng nhập đầu báo không kết nối được máy chủ | WPF mở trước khi API sẵn sàng | Đợi `Now listening`, đăng nhập lại |
| Đăng nhập/đăng ký báo "thao tác quá nhanh" (429) | Giới hạn 10 yêu cầu/phút/IP cho đăng nhập, đăng ký (`RateLimiting:PublicAuth`) | Đợi 1 phút |
| Không thấy email | Mailpit chưa chạy, hoặc chưa cấu hình SMTP | Mở http://localhost:8025; Admin cấu hình SMTP `localhost:1025` ở màn Cấu hình |
| `docker compose --profile mail up -d` báo trùng cổng 1025/8025 | Máy có Mailpit khác | Bỏ qua, dùng Mailpit đang chạy (mục 2.1) |
| Cổng 5080 đã bị chiếm | Còn một API chạy từ lần trước | Đóng cửa sổ console API cũ (hoặc dừng tiến trình `LIBERO.Api`) |
| Build API lỗi `NETSDK1045` (không hỗ trợ .NET 10) | Visual Studio/SDK cũ | Cài .NET 10 SDK, dùng Visual Studio 2026 hoặc chạy API bằng dòng lệnh (mục 4.2) |

## 7. Làm sạch dữ liệu dev

Muốn xóa toàn bộ dữ liệu dev để chạy lại từ đầu:

```powershell
docker compose down -v      # XÓA toàn bộ dữ liệu PostgreSQL của máy này
docker compose up -d
# rồi chạy lại dev-seed (mục 2.2)
```

`down -v` không hoàn tác được: chỉ làm trên máy của mình, không làm trên DB dùng chung (`CLAUDE.md` §6).
