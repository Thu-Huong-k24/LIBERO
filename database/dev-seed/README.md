# database/dev-seed — dữ liệu demo cho máy phát triển (BE-007)

**Chỉ dùng cho môi trường Development.** Không đặt script này vào migration, `docker-entrypoint-initdb.d` hay quy trình triển khai.

| Thứ | Giá trị |
|---|---|
| Thể loại | 30 (5 thể loại đầu trùng `database/seed/0002_seed_reference_data.sql`) |
| Sách | 12 đầu sách, 2–4 bản sao mỗi đầu (mã vạch `LB-B001-1`…), tác giả chính, `search_text` điền sẵn |
| Người dùng | 5, dùng chung mật khẩu **`12345678`** (mật khẩu công khai của bản demo) |

| Vai trò | Email | Mã | Ghi chú |
|---|---|---|---|
| Admin | `admin@gmail.com` | `AD0001` | Bị bỏ qua nếu đã có Admin tạo từ biến môi trường (D-A5) |
| Thủ thư | `libarian@gmail.com` | `NV0007` | Viết đúng như tài khoản demo của bản WPF mock |
| Độc giả | `user@gmail.com` | `22520001` | |
| Độc giả | `reader2@gmail.com` | `22520002` | Để thử truy cập chéo giữa hai độc giả |
| Độc giả (bị khóa) | `locked@gmail.com` | `22520003` | Để thử luồng `ACCOUNT_LOCKED` |

## Chạy

Cần schema có sẵn (`docker compose up -d` tạo từ `database/scripts/0001_init_schema.sql` và dữ liệu tham chiếu). Script **từ chối chạy**
nếu phiên chưa đặt `libero.allow_dev_seed = 'on'`; cả script nằm trong một transaction nên khi bị chặn không có gì được ghi.

```powershell
# Từ thư mục gốc repo, với PostgreSQL của docker-compose (container libero-postgres):
Get-Content -Raw -Encoding UTF8 database/dev-seed/0001_dev_seed.sql |
  docker exec -i libero-postgres psql -U libero -d libero -v ON_ERROR_STOP=1 `
    -c "SET libero.allow_dev_seed = 'on'" -f -
```

```bash
# Có psql cài sẵn:
PGCLIENTENCODING=UTF8 psql "Host=localhost Port=5433 dbname=libero user=libero" -v ON_ERROR_STOP=1 \
  -c "SET libero.allow_dev_seed = 'on'" -f database/dev-seed/0001_dev_seed.sql
```

Chạy lại nhiều lần an toàn (không ghi đè dữ liệu đã có). Xóa sạch để làm lại: `docker compose down -v` rồi `docker compose up -d` (xóa **toàn bộ** dữ liệu dev).

## Dữ liệu sách và đánh giá mở rộng (`0002_extra_books.sql`, `0003_demo_reviews.sql`)

Tùy chọn nạp thêm **1.000 đầu sách** tuyển chọn đa dạng cả 30 thể loại kèm **3.483 bản sao vật lý** (`LB-DS-0001-1`…`LB-DS-1000-4`), tách riêng khỏi `0001_dev_seed.sql` để không ảnh hưởng test `DevSeedTests` (chạy sau `0001_dev_seed.sql` hoặc khi 30 thể loại đã có sẵn):

```powershell
Get-Content -Raw -Encoding UTF8 database/dev-seed/0002_extra_books.sql |
  docker exec -i libero-postgres psql -U libero -d libero -v ON_ERROR_STOP=1 `
    -c "SET libero.allow_dev_seed = 'on'" -f -
```

Tùy chọn nạp thêm **20 độc giả phụ** (`22520010`…`22520029`, mật khẩu `12345678`), **2.706 phiếu mượn `Returned`** và **2.706 đánh giá mẫu** phủ toàn bộ 1.011 đầu sách còn lại (không đụng `user@gmail.com` / `reader2@gmail.com` để giữ nguyên luồng test tay `BR-10`/`BR-24`, đặt ngày mượn phần mở rộng ở năm 2024 để không làm nhiễu KPI Báo cáo 2025–2026):

```powershell
Get-Content -Raw -Encoding UTF8 database/dev-seed/0003_demo_reviews.sql |
  docker exec -i libero-postgres psql -U libero -d libero -v ON_ERROR_STOP=1 `
    -c "SET libero.allow_dev_seed = 'on'" -f -
```

## Admin thật và Admin demo

- Admin thật (D-A5): đặt `LIBERO_BOOTSTRAP_ADMIN_EMAIL` và `LIBERO_BOOTSTRAP_ADMIN_PASSWORD` khi chạy API; lần khởi động đầu, nếu chưa có Admin nào, API tạo `AD0001`.
- Nếu đã chạy dev-seed trước thì đã có Admin demo, nên API bỏ qua biến bootstrap. Muốn dùng Admin thật trên máy dev: chạy API với hai biến trên **trước** khi chạy dev-seed.
