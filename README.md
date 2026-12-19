# LIBERO — Hệ thống quản lý thư viện

Ứng dụng quản lý thư viện gồm **client desktop WPF** (MVVM, giao diện Espresso với `MaterialDesignThemes 5.1.0`), **backend ASP.NET Core Web API**, **thư viện DTO dùng chung `LIBERO.Contracts` (`v2.2.0`)** và **PostgreSQL 16** (chạy qua Docker Compose, tùy chọn **Mailpit** để thử email).

Client WPF hỗ trợ bật/tắt từng nhóm cờ `Api:Use*` trong `src/LIBERO/libero.settings.json` (file cục bộ đã `.gitignore`) để chạy ở **chế độ Mock** (trong bộ nhớ) hoặc **chế độ API thật** kết nối PostgreSQL.

## 1. Yêu cầu môi trường

- **Hệ điều hành:** Windows 10 (1809+) hoặc Windows 11 (WPF chỉ chạy trên Windows).
- **.NET SDK:**
  - `.NET 8.0 SDK` cho `LIBERO` (`net8.0-windows`) và `LIBERO.Contracts` (`net8.0`).
  - `.NET 10.0 SDK` cho `LIBERO.Api` (`net10.0`) và `LIBERO.Api.Tests`.
- **Docker Desktop** để chạy PostgreSQL 16 (cổng host `5433`) và Mailpit (tùy chọn, cổng `1025` / `8025`).
- **Visual Studio 2022/2026** với workload *.NET desktop development* (hoặc dùng `dotnet` CLI).
- **Python 3** (tùy chọn, để chạy `tools/xaml_check.py`).

## 2. Cấu trúc thư mục

```text
src/LIBERO              Client desktop WPF (Views, ViewModels, Services, Data/Mock, Resources, Controls, Helpers)
src/LIBERO.Api          Backend ASP.NET Core Web API (EF Core + Npgsql, JWT, MailKit, job nền)
src/LIBERO.Contracts    DTO, enum và mã lỗi dùng chung (v2.2.0, không phụ thuộc WPF/ASP.NET)
tests/LIBERO.Api.Tests  Integration & unit test cho API (cần Docker PostgreSQL)
tests/LogicHarness      Dự án chạy bộ kiểm thử logic WPF (nạp tests/LIBERO.LogicTests/*.cs)
database/               Schema (scripts/), dữ liệu tham chiếu (seed/), dev-seed/, kiểm tra toàn vẹn (tests/), erd/
tools/                  xaml_check.py, extract_prototype_assets.py
docs/                   SRS, hợp đồng API (api-contracts/), log PR (log-PR/), kịch bản test tay (MANUAL_TEST_M1_M5.md)
```

## 3. Khởi chạy nhanh (Chế độ API thật + PostgreSQL)

Mở PowerShell tại thư mục gốc repo:

### Bước 1 — Khởi động Docker PostgreSQL (và Mailpit nếu cần test email)

```powershell
# Chỉ PostgreSQL (cổng host 5433, tránh đụng PostgreSQL cài sẵn ở 5432)
docker compose up -d

# Hoặc kèm Mailpit (SMTP localhost:1025, giao diện xem email http://localhost:8025)
docker compose --profile mail up -d
```

> Lần đầu chạy (khi volume `libero_pgdata` trống), container tự khởi tạo schema từ `database/scripts/0001_init_schema.sql` và dữ liệu tham chiếu từ `database/seed/0002_seed_reference_data.sql`.

### Bước 2 — Nạp dữ liệu demo (chỉ dùng cho môi trường dev)

Chi tiết và điều kiện guard `libero.allow_dev_seed = 'on'` xem tại `database/dev-seed/README.md`:

```powershell
# Bắt buộc cho bộ test tay M1–M5 (30 thể loại, 12 đầu sách / 33 bản sao, 5 tài khoản demo)
Get-Content -Raw -Encoding UTF8 database/dev-seed/0001_dev_seed.sql |
  docker exec -i libero-postgres psql -U libero -d libero -v ON_ERROR_STOP=1 `
    -c "SET libero.allow_dev_seed = 'on'" -f -

# Tùy chọn: thêm 1.000 đầu sách / 3.483 bản sao vật lý
Get-Content -Raw -Encoding UTF8 database/dev-seed/0002_extra_books.sql |
  docker exec -i libero-postgres psql -U libero -d libero -v ON_ERROR_STOP=1 `
    -c "SET libero.allow_dev_seed = 'on'" -f -

# Tùy chọn: thêm 20 độc giả phụ + 2.706 lượt mượn & đánh giá tiếng Việt phủ 1.011 sách
Get-Content -Raw -Encoding UTF8 database/dev-seed/0003_demo_reviews.sql |
  docker exec -i libero-postgres psql -U libero -d libero -v ON_ERROR_STOP=1 `
    -c "SET libero.allow_dev_seed = 'on'" -f -
```

### Bước 3 — Cấu hình `user-secrets` cho API (một lần trên mỗi máy)

```powershell
dotnet user-secrets set "ConnectionStrings:Default" "Host=localhost;Port=5433;Database=libero;Username=libero;Password=libero_dev" --project src/LIBERO.Api
dotnet user-secrets set "Jwt:Key" ([Convert]::ToBase64String([Security.Cryptography.RandomNumberGenerator]::GetBytes(48))) --project src/LIBERO.Api
dotnet user-secrets set "DataEncryption:Key" ([Convert]::ToBase64String([Security.Cryptography.RandomNumberGenerator]::GetBytes(32))) --project src/LIBERO.Api
```

### Bước 4 — Bật cờ API cho client WPF

Sao chép `src/LIBERO/libero.settings.example.json` thành `src/LIBERO/libero.settings.json` và đặt các cờ `Use*` thành `true`:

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

> **Chế độ Mock:** nếu không tạo `libero.settings.json` hoặc để toàn bộ cờ `Use*` là `false`, WPF sẽ chạy hoàn toàn bằng `Mock*Service` (dữ liệu trong bộ nhớ, mất khi đóng ứng dụng; mã OTP giả lập là `482916`).

### Bước 5 — Chạy API và WPF

Mở 2 cửa sổ PowerShell (hoặc cấu hình *Multiple startup projects* trong Visual Studio với `LIBERO.Api` đứng trên `LIBERO`, chạy bằng **Ctrl+F5** để VS không dừng ở lỗi nghiệp vụ 401/409):

```powershell
# Terminal 1 — Backend API (http://localhost:5080, kiểm tra sống tại GET /health)
dotnet run --project src/LIBERO.Api --launch-profile LIBERO.Api

# Terminal 2 — Giao diện desktop WPF
dotnet run --project src/LIBERO
```

Khi dùng xong: đóng cửa sổ WPF, nhấn `Ctrl+C` ở terminal API, rồi chạy `docker compose down` (không thêm `-v` nếu muốn giữ dữ liệu).

## 4. Tài khoản demo

Mật khẩu chung cho các tài khoản dev-seed (và mock): **`12345678`**.

| Vai trò | Email | Mã thẻ | Ghi chú |
| --- | --- | --- | --- |
| Admin | `admin@gmail.com` | `AD0001` | |
| Thủ thư | `libarian@gmail.com` | `NV0007` | Viết đúng chính tả như trong dữ liệu demo |
| Độc giả | `user@gmail.com` | `22520001` | |
| Độc giả | `reader2@gmail.com` | `22520002` | Dùng kiểm tra tách dữ liệu giữa 2 độc giả |
| Độc giả (bị khóa) | `locked@gmail.com` | `22520003` | Chỉ có trong dev-seed (test `ACCOUNT_LOCKED`) |
| Độc giả phụ (tùy chọn) | — | `22520010`…`22520029` | Được thêm khi nạp `0003_demo_reviews.sql` |

Đây chỉ là tài khoản mẫu cho môi trường phát triển, không dùng cho production.

## 5. Build và kiểm thử

```powershell
# Build solution
dotnet restore LIBERO.sln
dotnet build LIBERO.sln

# Bộ kiểm thử logic WPF (không cần giao diện Windows)
dotnet run --project tests/LogicHarness

# Bộ kiểm thử API (cần Docker PostgreSQL đang chạy)
dotnet test tests/LIBERO.Api.Tests

# Kiểm tra XAML tĩnh (cần Python 3)
python tools/xaml_check.py src/LIBERO
```

Kịch bản nghiệm thu tay M1–M5: xem `docs/MANUAL_TEST_M1_M5.md`.

## 6. Tính năng đã tích hợp trên nhánh `master`

Ngoài các luồng cốt lõi M1–M5 (xác thực JWT, tra cứu/quản lý sách & bản sao, đặt giữ, mượn/trả/gia hạn/tính & thu phạt, quản lý người dùng, cấu hình hệ thống & SMTP, job nền, Audit log), `master` hiện đã tích hợp thêm:

- **Quên mật khẩu bằng OTP** (`BE-104`, PR #44 & #49).
- **Tải ảnh bìa đầu sách** (`BE-210`, PR #48) và khóa sửa bản sao lẻ khi bật API.
- **Dashboard & Báo cáo theo vai trò** (`BE-307`, PR #36, #45, #46).
- **Thông báo trong ứng dụng & giờ mở cửa công khai** (`BE-111`, `BE-110`, PR #51).
- **Đánh giá sách của độc giả** (`BE-208`, PR #52) kèm `GET/POST /api/books/{id}/reviews` và UI trên màn chi tiết sách.
- **Sửa lỗi đợt test tay M1–M5** (`#38`–`#43`, PR #47 & PR #50): thu tiền mặt khi `409 READER_HAS_UNPAID_FINES`, đồng bộ `MaxBooks`, tách từng dòng khoản phạt, thẻ thống kê **Hỏng / mất**, xóa App Password SMTP (`ClearAppPassword`), bật SMTP AUTH cho Mailpit.
- **Dev-seed mở rộng** (PR #53): `0002_extra_books.sql` và `0003_demo_reviews.sql`.

## 7. Tài liệu liên quan

- `docs/BACKEND_PRODUCT_BACKLOG.md` — Backlog & mốc nghiệm thu.
- `docs/api-contracts/` — Hợp đồng API (`CONTRACT_MAPPING.md`, `CONTRACT_CHANGELOG.md`, `ARCHITECTURE_DECISIONS.md`).
- `docs/MANUAL_TEST_M1_M5.md` — Kịch bản kiểm thử thủ công M1–M5.
- `docs/log-PR/` — Nhật ký thay đổi theo từng Pull Request.
- `database/dev-seed/README.md` — Hướng dẫn nạp dữ liệu demo.
