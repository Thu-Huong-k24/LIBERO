# Kịch bản test tay M1–M5: WPF chạy với API thật và dev-seed

Mục đích: nghiệm thu các mốc M1–M5 theo `docs/BACKEND_PRODUCT_BACKLOG.md` §3.0. Mốc chỉ đạt khi luồng chạy được trên WPF với API thật (cờ bật), không chỉ khi test tự động pass.

Cách ghi kết quả: cột **Đạt** để trống khi bắt đầu. Ca đạt thì ghi `Đạt`; ca không đạt thì ghi `Không đạt: <lí do>` (thông báo trên màn hình, và dòng lỗi trong cửa sổ API nếu có). Gặp lỗi chặn thì ghi lại rồi chạy tiếp các ca không phụ thuộc.

| Thông tin | Ghi vào đây |
|---|---|
| Người test | Trúc Anh |
| Ngày |18/12/2026|
| Commit `master` đang test | |
| Máy (Windows, Visual Studio) | |

---

## 0. Chuẩn bị

### 0.1. Một lần trên mỗi máy

1. Mở **Docker Desktop**, rồi ở thư mục gốc repo chạy `docker compose --profile mail up -d` (PostgreSQL cổng 5433, Mailpit cổng 1025/8025).
   - Lưu ý: nếu chỉ chạy `docker compose up -d` thì container `libero-mailpit` sẽ **không** khởi động (do nằm ở `profiles: ["mail"]`).
   - Nếu máy đã có một Mailpit khác chiếm cổng 1025/8025 thì Compose báo lỗi trùng cổng ở Mailpit; bỏ qua lỗi này, dùng luôn Mailpit đang chạy.
2. Nạp dữ liệu demo (chạy lại nhiều lần vẫn an toàn):
   ```powershell
   Get-Content -Raw -Encoding UTF8 database/dev-seed/0001_dev_seed.sql |
     docker exec -i libero-postgres psql -U libero -d libero -v ON_ERROR_STOP=1 `
       -c "SET libero.allow_dev_seed = 'on'" -f -
   ```
   *(Bộ test tay M1–M5 giả định chạy với `0001_dev_seed.sql` — 12 đầu sách. Nếu đã nạp thêm `0002_extra_books.sql` / `0003_demo_reviews.sql` thì tổng số sách là 1.012 và các số đếm ở M1-14, M4-01 cần cộng tương ứng.)*
3. Secret cho API (lưu trong hồ sơ Windows, không nằm trong repo):
   ```powershell
   dotnet user-secrets set "ConnectionStrings:Default" "Host=localhost;Port=5433;Database=libero;Username=libero;Password=libero_dev" --project src/LIBERO.Api
   dotnet user-secrets set "Jwt:Key" ([Convert]::ToBase64String([Security.Cryptography.RandomNumberGenerator]::GetBytes(48))) --project src/LIBERO.Api
   dotnet user-secrets set "DataEncryption:Key" ([Convert]::ToBase64String([Security.Cryptography.RandomNumberGenerator]::GetBytes(32))) --project src/LIBERO.Api
   ```
4. Tạo `src/LIBERO/libero.settings.json` (đã có trong `.gitignore`), bật **tất cả** cờ để mọi màn dùng chung id của API:
   ```json
   {
     "Api": {
       "BaseUrl": "http://localhost:5080",
       "TimeoutSeconds": 30,
       "UseAuth": true, "UseCatalog": true, "UseBooks": true, "UseReservations": true,
       "UseLoans": true, "UseUsers": true, "UseConfig": true, "UseReports": true,
       "UseNotifications": true
     }
   }
   ```
5. Visual Studio: chuột phải Solution → *Configure Startup Projects…* → *Multiple startup projects* → `LIBERO.Api` và `LIBERO` là *Start* (`LIBERO.Api` đứng trên).

### 0.2. Mỗi lần test

1. Docker Desktop đang chạy.
2. Chạy bằng **Ctrl+F5** (*Start Without Debugging*). Chạy bằng F5 thì Visual Studio dừng ở mọi lỗi nghiệp vụ (401, 409…) dù ứng dụng đã xử lý đúng.
3. Đợi cửa sổ API hiện `Now listening on: http://localhost:5080` rồi mới đăng nhập.
4. Email xem ở http://localhost:8025.

### 0.3. Kiểm tra dữ liệu trước khi test

Kịch bản giả định các sách dưới đây **còn đủ bản** và các độc giả demo **chưa có phiếu mượn, khoản nợ**. Chạy câu sau (trong `docker exec -it libero-postgres psql -U libero -d libero`):

```sql
SELECT b.title, b.total_copies, b.available_copies FROM books b
WHERE b.title IN ('Clean Architecture','AI: A Modern Approach','Design Patterns','Giáo trình Kinh tế vi mô','Nhà giả kim');

SELECT u.user_code,
       (SELECT count(*) FROM loans l WHERE l.user_id = u.user_id AND l.status IN ('Borrowed','Overdue')) AS dang_muon,
       (SELECT count(*) FROM reservations r WHERE r.user_id = u.user_id AND r.status IN ('Pending','Confirmed')) AS don_giu_mo,
       (SELECT count(*) FROM fines f JOIN loans l ON l.loan_id = f.loan_id WHERE l.user_id = u.user_id AND f.status = 'Unpaid') AS no_phat
FROM users u WHERE u.user_code IN ('22520001','22520002');
```

Mong đợi: mỗi sách có `available_copies = total_copies`; hai độc giả có `dang_muon = 0`, `no_phat = 0`. Đơn giữ mở ở **sách khác** (ví dụ "Refactoring") không ảnh hưởng. Nếu lệch, ghi lại số thực tế và so kết quả theo **chênh lệch trước/sau** thay vì con số tuyệt đối.

### 0.4. Tài khoản và sách dùng trong kịch bản

Mật khẩu mọi tài khoản demo: `12345678`.

| Vai trò | Đăng nhập | Mã thẻ |
|---|---|---|
| Admin | `admin@gmail.com` | AD0001 |
| Thủ thư | `libarian@gmail.com` (viết đúng như vậy, thiếu chữ "r") | NV0007 |
| Độc giả A | `user@gmail.com` | 22520001 |
| Độc giả B | `reader2@gmail.com` | 22520002 |
| Độc giả bị khóa | `locked@gmail.com` | 22520003 |

| Mã | Tên | Số bản | Mã vạch | Giá |
|---|---|---|---|---|
| B002 | Clean Architecture | 3 | LB-B002-1…3 | 380.000 ₫ |
| B003 | AI: A Modern Approach | 2 | LB-B003-1…2 | 610.000 ₫ |
| B005 | Giáo trình Kinh tế vi mô | 4 | LB-B005-1…4 | 120.000 ₫ |
| B009 | Design Patterns | 2 | LB-B009-1…2 | 420.000 ₫ |
| B012 | Nhà giả kim | 3 | LB-B012-1…3 | 79.000 ₫ |

Tham số nghiệp vụ mặc định: tối đa 5 cuốn, hạn mượn 14 ngày, phạt 5.000 ₫/ngày/cuốn, giữ sách 72 giờ, đền bù = giá sách + 20.000 ₫.

**Các ca chạy theo thứ tự**, ca sau dùng dữ liệu do ca trước tạo.

---

## M1. Đăng nhập, tài khoản, tra cứu

| ID | Bước | Kết quả mong đợi | Đạt |
|---|---|---|---|
| M1-01 | Đăng nhập `user@gmail.com` | Vào Trang chủ độc giả; menu chỉ có chức năng của độc giả; tên hiện "Lê Minh Anh" | Đạt |
| M1-02 | Đăng xuất. Đăng nhập bằng mã `NV0007` | Vào được bằng mã người dùng; menu có Quầy mượn, Quầy trả, Đặt giữ, Kho sách | Đạt |
| M1-03 | Đăng xuất. Đăng nhập `user@gmail.com` với mật khẩu sai | Báo sai thông tin đăng nhập, vẫn ở màn đăng nhập | Đạt |
| M1-04 | Đăng nhập `locked@gmail.com`, mật khẩu đúng | Báo tài khoản bị khóa, không vào được | Đạt |
| M1-05 | Tab Đăng ký: nhập email mới, CCCD mới (ví dụ `079299990001`), mật khẩu ≥ 8 ký tự → Tạo tài khoản. Đăng nhập bằng tài khoản vừa tạo | Toast "Đăng ký thành công! Mã thẻ thư viện của bạn là 22xxxxxx…"; đăng nhập được với vai trò Độc giả. **Ghi lại mã thẻ** | Đạt |
| M1-06 | Đăng ký lại với email `user@gmail.com` | Báo email đã được dùng | Đạt |
| M1-07 | Đăng ký lại với CCCD vừa dùng ở M1-05 (email khác) | Báo "Số CCCD/thẻ sinh viên này đã được đăng ký cho một tài khoản khác." | Đạt |
| M1-08 | Đăng nhập `user@gmail.com` → Tài khoản | Dòng "Mã người dùng" là `22520001` (không phải số nhỏ như `3`); dòng "CCCD / Thẻ SV" là `079200000001` | Đạt |
| M1-09 | Tài khoản: đổi số điện thoại → Lưu. Đăng xuất, đăng nhập lại | Số mới vẫn còn | Đạt |
| M1-10 | Đổi mật khẩu, nhập sai mật khẩu hiện tại | Báo sai mật khẩu hiện tại | Đạt |
| M1-11 | Đổi mật khẩu thành `abcd1234`; đăng xuất, đăng nhập bằng mật khẩu mới; đổi lại về `12345678` | Đăng nhập được bằng mật khẩu mới; đổi lại thành công | Đạt |
| M1-12 | Tra cứu, gõ `nha gia kim` (không dấu) | Ra "Nhà giả kim" | Đạt |
| M1-13 | Gõ `9780134494166` (ISBN không gạch), rồi `978-0-134-49416-6` | Cả hai lần đều ra "Clean Architecture" | Đạt |
| M1-14 | Lọc thể loại "Công nghệ phần mềm"; rồi Xóa bộ lọc | Ra Clean Architecture, Design Patterns, Refactoring (và sách cùng thể loại nếu đã nạp `0002_extra_books.sql`); xóa lọc thì hiện lại đủ 12 sách (hoặc 1.012 nếu đã nạp `0002_extra_books.sql`) | Đạt |
| M1-15 | Mở chi tiết "Clean Architecture" | Đúng tác giả, ISBN, thể loại, kệ; tổng 3, khả dụng 3 | Đạt |
| M1-16 | Ở chi tiết, bấm Yêu thích; mở danh sách Yêu thích; bỏ yêu thích; mở lại chi tiết | Sách có trong danh sách, bỏ thì mất; trạng thái nút đúng khi mở lại | Đạt |

## M2. Đặt giữ

| ID | Bước | Kết quả mong đợi | Đạt |
|---|---|---|---|
| M2-01 | Độc giả A: đặt giữ "AI: A Modern Approach" → xác nhận | Báo thành công kèm mã RS-xxxx; khả dụng còn 1. Nếu chưa cấu hình SMTP (M5-06) thì email nằm ở `email_outbox` (`Pending`) và được đẩy sang Mailpit sau khi cấu hình ở M5-06 | Đạt |
| M2-02 | Độc giả A xem lại "AI: A Modern Approach" (hoặc bấm đặt giữ nếu còn bật) | UI khóa sẵn nút (hiện "Đã đặt giữ") hoặc báo đã có đơn giữ cho đầu sách này; khả dụng vẫn 1 | Đạt |
| M2-03 | Độc giả B đặt giữ cùng sách (bản cuối) | Thành công; khả dụng 0, trạng thái "Hết sách" | Đạt |
| M2-04 | Tài khoản vừa tạo ở M1-05 xem "AI: A Modern Approach" | UI khóa sẵn nút ("Hết sách") hoặc báo hết sách; khả dụng vẫn 0, không âm | Đạt |
| M2-05 | Độc giả A: Đơn giữ của tôi | Thấy đơn của mình (thời gian còn lại, Chờ xác nhận); **không** thấy đơn của độc giả B | Đạt |
| M2-06 | Độc giả B hủy đơn vừa đặt | Đơn thành "Đã hủy"; khả dụng thành 1 | Đạt |
| M2-07 | Thủ thư: Đặt giữ → xác nhận đơn của độc giả A | Đơn thành "Đã xác nhận"; độc giả A thấy trạng thái mới | Đạt |
| M2-08 | Độc giả B đặt giữ "Design Patterns"; thủ thư từ chối đơn đó | Đơn thành "Từ chối"; khả dụng "Design Patterns" quay về 2 | Đạt |
| M2-09 | Thủ thư bấm xác nhận lại đơn vừa từ chối (nếu nút còn hiện) | Báo đơn không còn xử lý được; hoặc nút đã bị ẩn | Đạt |

Giữ nguyên đơn **đã xác nhận** của độc giả A (sách "AI: A Modern Approach") để dùng ở M3-04.

## M3. Mượn, trả, gia hạn, phạt

| ID | Bước | Kết quả mong đợi | Đạt |
|---|---|---|---|
| M3-01 | Thủ thư: Quầy mượn → nhập `22520001` → Kiểm tra thẻ | Hoạt động, đang mượn 0/5, nợ 0 ₫ | Đạt |
| M3-02 | Kiểm tra thẻ `22520003` | Báo tài khoản bị khóa, không cho tạo phiếu | Đạt |
| M3-03 | Thẻ `22520001`: quét `LB-B002-1` và `LB-B009-1` → Xác nhận mượn | Tạo phiếu TX-xxxx, hạn trả = hôm nay + 14 ngày; khả dụng Clean Architecture 2, Design Patterns 1 | Đạt |
| M3-04 | Thẻ `22520001`: quét mã vạch bản "AI: A Modern Approach" đang giữ cho độc giả A (tra bằng **SQL C**) → Xác nhận mượn | Thành công; đơn giữ thành "Hoàn tất"; khả dụng sách này **không** bị trừ thêm | Đạt |
| M3-05 | Thẻ `22520002`: quét `LB-B002-1` (đang được độc giả A mượn) | Báo bản sao không khả dụng | Đạt |
| M3-06 | Độc giả A: Sách của tôi | Thấy 3 cuốn, hạn trả, có nút Gia hạn | Đạt |
| M3-07 | Độc giả A gia hạn "Design Patterns"; bấm gia hạn lần nữa | Lần 1: hạn mới = hạn cũ + 7 ngày. Lần 2: báo đã hết lượt gia hạn | Đạt |
| M3-08 | Thủ thư: Quầy trả → quét `LB-B009-1`, tình trạng Tốt → Xác nhận trả sách | Hiện đúng độc giả và hạn trả; trễ 0 ngày, phạt 0 ₫; khả dụng Design Patterns về 2 | Đạt |
| M3-09 | Chạy **SQL A** (đẩy phiếu `LB-B002-1` quá hạn 3 ngày). Quầy trả → quét `LB-B002-1` | Trễ 3 ngày, phạt quá hạn **15.000 ₫** | Đạt |
| M3-10 | Tiếp M3-09: chọn tình trạng Hỏng, **không** tích "Đã thu tiền mặt" → Xác nhận trả sách | Tổng **415.000 ₫** (15.000 + 380.000 + 20.000); khả dụng Clean Architecture vẫn 2 (bản hỏng không về kho) | Đạt |
| M3-11 | Độc giả A: Sách đang mượn → tab **Tiền phạt (2)** | Tách thành 2 dòng riêng, đều "Chưa thu": quá hạn **15.000 ₫** và đền bù **400.000 ₫** (không gộp thành 1 dòng 415.000 ₫) | Đạt |
| M3-12 | Độc giả A mở tab Đang mượn (cuốn "AI: A Modern Approach") | Nút Gia hạn bị khóa kèm tooltip báo còn nợ phạt, không gia hạn được | Đạt |
| M3-13 | Thủ thư: Quầy mượn → thẻ `22520001` → quét `LB-B005-1` → Xác nhận mượn | Báo còn nợ phạt, không cho mượn | Đạt |

## M4. Kho sách, người dùng

| ID | Bước | Kết quả mong đợi | Đạt |
|---|---|---|---|
| M4-01 | Thủ thư: Quản lý kho sách | Có đủ 5 thẻ thống kê (**Đầu sách**, **Tổng bản sao**, **Bản khả dụng**, **Đang mượn / đặt giữ**, **Hỏng / mất**); số liệu khớp các bước trên và **Hỏng / mất** tăng 1 so với trước M3-10 | Đạt |
| M4-02 | Thêm sách: ISBN mới (ví dụ `978-6-049-99999-1`), tên, tác giả mới, thể loại "Toán học", 2 bản, mã vạch bắt đầu `LB-T001-1` | Tạo thành công; tra cứu ra sách mới, 2 bản | Đạt |
| M4-03 | Thêm sách với ISBN `978-0-134-49416-6` | Báo trùng ISBN | Đạt |
| M4-04 | Sửa sách vừa tạo: nhập thêm 1 bản, mã vạch bắt đầu `LB-T001-3` | Tổng thành 3 bản | Đạt |
| M4-05 | Nhập thêm bản với mã vạch đã tồn tại `LB-B002-2` | Báo trùng mã vạch | Đạt |
| M4-06 | Trong form thêm sách, tra ISBN của "Nhà giả kim" (`978-6-041-00012-8`) | Hiện thông tin sách đã có | Đạt |
| M4-07 | Admin: Quản lý người dùng → tìm `2252`, lọc vai trò Độc giả | Ra các độc giả demo; cột **Mã** là mã thẻ (`22520001`…), cột **CCCD / Thẻ SV** có số, bảng không bị chật | Đạt |
| M4-08 | Tạo thủ thư mới (mật khẩu tạm ≥ 8 ký tự) → đăng xuất → đăng nhập bằng tài khoản đó → mở hồ sơ | Có mã NVxxxx; đăng nhập được với vai trò Thủ thư; hồ sơ hiện "Thủ thư · Mã NVxxxx"; cột CCCD của tài khoản này là "—" | Đạt |
| M4-09 | Admin khóa độc giả B kèm lý do. Đăng nhập độc giả B | Bị từ chối, báo tài khoản bị khóa | Đạt |
| M4-10 | Admin mở khóa độc giả B; đăng nhập lại | Đăng nhập được | Đạt |
| M4-11 | Admin tự khóa chính mình | Bị chặn (nút khóa bị vô hiệu hoặc báo không thể tự khóa) | Đạt |
| M4-12 | Admin đổi vai trò độc giả A (đang mượn sách, đang nợ) thành Thủ thư | Bị chặn, báo độc giả còn phiếu mượn/nợ phạt | Đạt |

## M5. Thu phạt, cấu hình, job nền, Audit

| ID | Bước | Kết quả mong đợi | Đạt |
|---|---|---|---|
| M5-01 | Thủ thư: Quầy mượn → thẻ `22520001` → Kiểm tra thẻ → bấm **Thu tiền mặt** | Không hiện số `0/5` giả khi đang chặn nợ phạt; hiện cảnh báo nợ kèm nút **Thu tiền mặt**. Bấm thu đủ 415.000 ₫; độc giả A thấy cả 2 khoản "Đã thanh toán" | Đạt |
| M5-02 | Kiểm tra lại thẻ `22520001` | Nợ 0 ₫; không thu trùng | Đạt |
| M5-03 | Độc giả A gia hạn "AI: A Modern Approach" | Thành công, hạn mới = hạn cũ + 7 ngày | Đạt |
| M5-04 | Admin: Cấu hình → **Số sách mượn tối đa (MaxBooks)** từ `5` thành `2` → **Lưu cấu hình**. Sau đó sang Thủ thư (Quầy mượn → Kiểm tra thẻ `22520002`) và Độc giả (`22520002` → Trang chủ) | Lưu thành công; Quầy mượn hiển thị hạn mức **`/ 2`** (không còn `/ 5`); Trang chủ độc giả đồng bộ **`/ 2`** ngay không cần khởi động lại API | Đạt |
| M5-05 | Thủ thư mượn cho thẻ `22520002` ba bản thuộc 3 đầu sách khác nhau: `LB-B005-1`, `LB-B009-1`, `LB-B012-1` (mỗi đầu sách chỉ mượn 1 bản). Sau đó Admin đổi Số sách tối đa lại thành 5 | Báo vượt hạn mức 2 (cấu hình có hiệu lực ngay, không phải khởi động lại); đổi lại 5 thành công | Đạt |
| M5-06 | Cấu hình SMTP (với Mailpit chạy qua `--profile mail`): **(a)** tích **Bật gửi email**, bỏ tích **Dùng SSL/TLS**, Máy chủ `localhost`, Cổng `1025`, Email gửi / tên đăng nhập `admin@gmail.com`, nhập **Mật khẩu ứng dụng** bất kỳ → **Lưu cấu hình** → **Gửi email thử** (ở chế độ API, ô **Email nhận thư thử** bị bỏ qua theo `D-15`, thư luôn gửi tới email Admin đang đăng nhập). Đóng rồi mở lại màn Cấu hình. **(b)** Xóa trắng ô **Mật khẩu ứng dụng** → **Lưu cấu hình** → **Gửi email thử**. Đóng rồi mở lại màn Cấu hình | **(a)** Gửi thử thành công; Mailpit (`http://localhost:8025`) nhận email tới `admin@gmail.com`; mở lại ô **Mật khẩu ứng dụng** hiện `********`. **(b)** Xóa trắng lưu thành công (`ClearAppPassword`); gửi thử vẫn thành công; mở lại ô **Mật khẩu ứng dụng** trống (không còn `********`) | Đạt |
| M5-07 | Độc giả B đặt giữ "Nhà giả kim". Chạy **SQL B**. Độc giả B mở Đơn giữ của tôi | Đơn thành "Hết hạn" (mở danh sách là tự dọn đơn quá hạn; job nền cũng chạy lúc API khởi động và mỗi 10 phút); khả dụng "Nhà giả kim" hoàn lại; Mailpit có email báo hết hạn (có thể chậm vài phút) | Đạt |
| M5-08 | Admin: Cấu hình → tab Audit log | Có các dòng: khóa/mở khóa tài khoản, tạo tài khoản, đổi cấu hình, thu phạt, nhập kho, gửi email thử; mới nhất đứng đầu; lọc theo từ khóa được | Đạt |

## Mở rộng sau M1–M5: BE-104, BE-210, BE-307, BE-111, BE-110, BE-208

Các ca sau chạy với API thật, sau M1–M5. Mỗi ca độc lập trừ khi ghi rõ phụ thuộc. Khi cần đọc email OTP, dùng Mailpit. Không ghi OTP hay mật khẩu vào ảnh chụp/báo cáo.

### BE-104 — Quên mật khẩu / OTP

**Điều kiện đầu:** Mailpit đang chạy; SMTP đã cấu hình như M5-06; tài khoản `user@gmail.com` đang hoạt động và mật khẩu ban đầu là `12345678`.

| ID | Bước | Kết quả mong đợi | FR / BR | Đạt |
|---|---|---|---|---|
| E104-01 | Ở Đăng nhập bấm **Quên mật khẩu?**, nhập `user@gmail.com` → **Gửi mã OTP**; mở Mailpit lấy OTP mới nhất. | Chuyển sang bước 2; Mailpit có thư OTP 6 chữ số cho đúng email; OTP không hiện sẵn trên WPF khi chạy API. | FR-AUTH-07; BR-11, BR-31 | Đạt |
| E104-02 | Nhập OTP sai 4 lần (mỗi lần xác thực); lần thứ 5 nhập sai hoặc tiếp tục xác thực bằng mã đúng vừa nhận. | Sau 4 lần sai vẫn báo OTP không hợp lệ; từ lần sai thứ 5 OTP bị vô hiệu, mã đúng cũ cũng bị từ chối và phải yêu cầu mã mới. | FR-AUTH-07; BR-31 | Đạt |
| E104-03 | Yêu cầu OTP mới, xác thực OTP mới → nhập mật khẩu mới `abcd1234` và xác nhận → đăng nhập; sau đó đổi lại `12345678`. | Đi hết 3 bước, đặt lại mật khẩu thành công; đăng nhập được bằng mật khẩu mới; OTP đã dùng không dùng lại được. | FR-AUTH-07; BR-31 | Đạt |

### BE-210 — Tải ảnh bìa

**Điều kiện đầu:** Đăng nhập Thủ thư; có sẵn một ảnh JPG/PNG/WEBP hợp lệ không quá 5 MB và một tệp sai định dạng hoặc ảnh lớn hơn 5 MB. Dùng sách mới ở M4-02, hoặc tạo sách thử khác nếu chưa có.

| ID | Bước | Kết quả mong đợi | FR / BR | Đạt |
|---|---|---|---|---|
| E210-01 | Kho sách → sửa sách thử → **Chọn ảnh**, chọn ảnh hợp lệ → Lưu; đóng/mở lại chi tiết sách và tra cứu sách đó. | Lưu thành công; ảnh bìa vừa chọn hiển thị ổn định ở form và chi tiết/tra cứu sau khi tải lại. | FR-BOOK-04; BR-22 | Đạt |
| E210-02 | Sửa lại sách, chọn tệp không phải JPG/PNG/WEBP hoặc ảnh vượt 5 MB → Lưu. | Báo rõ tệp không hợp lệ hoặc “Ảnh vượt quá 5 MB”; ảnh đã lưu trước đó không bị thay đổi. | FR-BOOK-04; BR-22, BR-45 | Đạt |

### BE-307 — Dashboard và báo cáo

**Điều kiện đầu:** `UseReports: true`; đã nạp dev-seed và có dữ liệu do M1–M5 tạo. Chuẩn bị đăng nhập bằng Độc giả, Thủ thư và Admin.

| ID | Bước | Kết quả mong đợi | FR / BR | Đạt |
|---|---|---|---|---|
| E307-01 | Lần lượt đăng nhập Độc giả, Thủ thư, Admin và mở Trang chủ/dashboard. | Mỗi vai trò chỉ thấy dashboard phù hợp; số liệu tải từ API, không lỗi và hợp lý với dữ liệu hiện có (độc giả: sách đang mượn/mới; thủ thư: mượn/trả hôm nay, chờ xác nhận, quá hạn/tồn thấp; admin: người dùng, khóa, phạt và hoạt động gần đây). | FR-LOAN-04; FR-RPT-01, FR-RPT-02; BR-32 | Đạt |
| E307-02 | Đăng nhập Thủ thư hoặc Admin → **Báo cáo & thống kê**; lần lượt chọn 3 tháng, 6 tháng, năm nay. | KPI, so sánh kỳ trước, biểu đồ xu hướng, top sách, danh sách quá hạn và doanh thu phạt đổi theo kỳ; kỳ không có dữ liệu hiển thị KPI 0, không lỗi. | FR-RPT-03, FR-RPT-04; BR-32 | Đạt |

### BE-111 — Thông báo trong ứng dụng

**Điều kiện đầu:** `UseNotifications: true`; có ít nhất một sự kiện tạo thông báo: độc giả đặt giữ sách hoặc thủ thư/Admin tạo thao tác tương ứng. Chuẩn bị một tài khoản nhận thông báo chưa đọc.

| ID | Bước | Kết quả mong đợi | FR / BR | Đạt |
|---|---|---|---|---|
| E111-01 | Tạo sự kiện (ví dụ Độc giả A đặt giữ); đăng nhập người nhận, bấm chuông thông báo. | Huy hiệu số chưa đọc tăng; danh sách có thông báo mới với nội dung/thời gian phù hợp, điều hướng được nếu thông báo có liên kết. | FR-NTF-01; BR-11 | Đạt |
| E111-02 | Mở một thông báo chưa đọc, rồi bấm **Đọc tất cả**; đóng/mở lại chuông. | Mở một mục giảm số chưa đọc đúng 1; Đọc tất cả đưa số chưa đọc về 0 và trạng thái vẫn được lưu khi tải lại. | FR-NTF-02; BR-40 | Đạt |

### BE-110 — Giờ mở cửa công khai

**Điều kiện đầu:** `UseConfig: true`; Admin có thể mở Cấu hình. Ghi lại giờ hiện hành để khôi phục sau ca test.

| ID | Bước | Kết quả mong đợi | FR / BR | Đạt |
|---|---|---|---|---|
| E110-01 | Ở màn Đăng nhập quan sát khung Giờ mở cửa; so với cấu hình mặc định. | Hiển thị 07:30–20:00, Thứ 2–Thứ 7, Chủ nhật nghỉ; trạng thái đúng theo giờ máy (07:30 ≤ giờ < 20:00 trong ngày mở là “Đang mở cửa”, ngoài khoảng là “Đang đóng cửa”). | FR-AUTH-08; BR-37 | Đạt |
| E110-02 | Admin đổi giờ mở/đóng sang một khoảng bao gồm giờ hiện tại → Lưu; quay lại màn Đăng nhập hoặc mở lại app. Sau đó khôi phục giá trị cũ. | Màn Đăng nhập lấy giờ mới từ API và trạng thái đổi phù hợp; trạng thái chỉ để hiển thị, vẫn cho đăng nhập/thao tác online khi “Đang đóng cửa”. | FR-AUTH-08; BR-35, BR-37 | Đạt |

### BE-208 — Đánh giá sách

**Điều kiện đầu:** Độc giả A đã mượn và trả thành công ít nhất một sách sạch nợ (có thể dùng `LB-B009-1` sau M3-08); có thêm một sách mà độc giả chưa từng trả để kiểm tra điều kiện.

| ID | Bước | Kết quả mong đợi | FR / BR | Đạt |
|---|---|---|---|---|
| E208-01 | Độc giả A mở chi tiết sách chưa từng mượn/trả. | Không cho gửi đánh giá (nút/biểu mẫu bị khóa hoặc báo điều kiện); không tạo đánh giá. | FR-REV-02; BR-10 | Đạt |
| E208-02 | Mở chi tiết sách đã trả → chọn 1–5 sao và nhận xét hợp lệ → gửi; tải lại chi tiết. | Đánh giá xuất hiện trong danh sách; số lượng và điểm trung bình cập nhật, điểm trung bình làm tròn 2 chữ số. | FR-REV-01, FR-REV-02; BR-10, BR-24 | Đạt |
| E208-03 | Với sách đủ điều kiện khác, thử gửi không có nhận xét, nhận xét >1.000 ký tự, rồi sao ngoài 1–5 (nếu UI cho nhập). | Từng dữ liệu sai bị từ chối và nêu lỗi; không làm thay đổi điểm trung bình/danh sách đánh giá. | FR-REV-02; BR-24, BR-40, BR-45 | Đạt |

## X. Ca chung

| ID | Bước | Kết quả mong đợi | Đạt |
|---|---|---|---|
| X-01 | Đang dùng app, tắt cửa sổ API, bấm tải lại một danh sách. Bật lại API (Ctrl+F5 chỉ cho `LIBERO.Api`, hoặc `dotnet run --project src/LIBERO.Api`), bấm Thử lại | Lúc API tắt: báo lỗi kết nối kèm nút Thử lại, app không đóng. Bật lại: tải được | Đạt |
| X-02 | Thủ thư đang đăng nhập; Admin đổi vai trò thủ thư đó thành Độc giả; thủ thư bấm một thao tác bất kỳ | Thủ thư bị đăng xuất (token cũ hết hiệu lực); đăng nhập lại thì menu theo vai trò mới. Cần hai cửa sổ WPF; làm được thì làm | Đạt |
| X-03 | Đổi mọi cờ `Use*` trong `libero.settings.json` thành `false`, Rebuild `LIBERO`, chạy lại WPF | App chạy bằng dữ liệu mock, không lỗi. Xong thì bật lại cờ | Đạt |

### X bổ sung: FR chỉ kiểm được trên WPF

Bổ sung ngày 21/12/2026 để phủ các FR chưa có ca thủ công (Test Plan 2.2). Phần logic đã có kiểm tra trong LogicHarness; các ca dưới đây kiểm phần hiển thị và thao tác.

| ID | Bước | Kết quả mong đợi | Yêu cầu | Đạt |
|---|---|---|---|---|
| X-04 | Ở màn Đăng nhập, gõ một mật khẩu bất kỳ vào ô Mật khẩu. Bấm biểu tượng con mắt ("Hiện mật khẩu"), rồi bấm lại | Lần bấm đầu: mật khẩu hiện dạng chữ. Lần bấm sau: ẩn lại thành dấu chấm. Nội dung ô không đổi. (Ô "Ghi nhớ đăng nhập" kiểm riêng ở X-08) | FR-AUTH-04 (phần hiện/ẩn mật khẩu) | Đạt |
| X-05 | Đăng nhập độc giả A, mở Yêu thích. Gõ vài chữ đầu tên một cuốn vào ô lọc trên thanh trên cùng (thử cả chữ hoa, không dấu). Nhấn Esc. Gõ `zzzz` | Danh sách chỉ còn sách khớp từ khóa, không phân biệt hoa thường và dấu. Esc xóa ô lọc và hiện lại đủ danh sách. `zzzz`: hiện "Không có sách phù hợp" | FR-CAT-06 | Đạt |
| X-06 | (a) Bấm nút "Thu gọn / mở menu" ở góc trái thanh trên cùng, rồi bấm lại. (b) Lần lượt đăng nhập Độc giả, Thủ thư, Admin, xem menu bên trái. (c) Độc giả mở chi tiết một cuốn sách, bấm nút Quay lại | (a) Sidebar thu hẹp chỉ còn biểu tượng, rồi mở rộng lại. (b) Mỗi vai trò chỉ thấy menu của mình (Độc giả không thấy Quầy mượn trả, Người dùng, Cấu hình; Thủ thư không thấy Người dùng, Cấu hình; Admin không thấy Quầy mượn trả). (c) Về lại danh sách trước đó | FR-UI-02, BR-32 | Đạt |
| X-07 | Độc giả A bỏ hết sách yêu thích (hoặc dùng độc giả chưa có sách yêu thích), mở Yêu thích. Sau đó ở Tra cứu, lọc bằng từ khóa không khớp | Yêu thích: hiện hình minh họa, tiêu đề "Chưa có sách yêu thích" và gợi ý cách thêm. Tra cứu: hiện "Không tìm thấy sách phù hợp" kèm gợi ý. Không hiện bảng trống | FR-UI-04 | Đạt |
| X-08 | Đăng xuất. Ở màn Đăng nhập, gõ `22520001` và mật khẩu đúng, tích "Ghi nhớ đăng nhập", đăng nhập. Đăng xuất, rồi đóng và mở lại ứng dụng. Sau đó bỏ tích, đăng nhập, đăng xuất và mở lại ứng dụng | Sau lần đầu: khi đăng xuất và khi mở lại, ô tên đăng nhập có sẵn `22520001`, ô Ghi nhớ đã tích, ô mật khẩu trống. Mở `%LOCALAPPDATA%\LIBERO\remembered-login.json` chỉ thấy tên đăng nhập, không có mật khẩu. Sau khi bỏ tích: ô tên đăng nhập trống, file bị xóa | FR-AUTH-04 (Ghi nhớ đăng nhập), DEF-02 | Đạt |

---

## Câu SQL hỗ trợ

Chạy trong `docker exec -it libero-postgres psql -U libero -d libero`.

**SQL A** – đẩy phiếu đang mở của bản `LB-B002-1` thành quá hạn 3 ngày (dùng ở M3-09):
```sql
UPDATE loans SET borrow_date = now() - interval '17 days', due_date = now() - interval '3 days'
WHERE status IN ('Borrowed','Overdue')
  AND book_copy_id = (SELECT book_copy_id FROM book_copies WHERE barcode = 'LB-B002-1');
```

**SQL B** – đẩy đơn giữ "Nhà giả kim" của độc giả B thành quá hạn (dùng ở M5-07):
```sql
UPDATE reservations SET reserved_at = now() - interval '4 days', expiration_date = now() - interval '1 hour'
WHERE status IN ('Pending','Confirmed')
  AND user_id = (SELECT user_id FROM users WHERE user_code = '22520002')
  AND book_id = (SELECT book_id FROM books WHERE title = 'Nhà giả kim');
```

**SQL C** – mã vạch bản sao đang giữ cho độc giả A (dùng ở M3-04):
```sql
SELECT r.reservation_code, c.barcode, r.status
FROM reservations r JOIN book_copies c ON c.book_copy_id = r.book_copy_id
WHERE r.user_id = (SELECT user_id FROM users WHERE user_code = '22520001')
  AND r.status IN ('Pending','Confirmed');
```

## Ngoài phạm vi M1–M5 (không ghi là lỗi của bộ ca trên)

Các phần dưới đây **không** nằm trong luồng nghiệm thu M1–M5 (hoặc chưa có endpoint):

- **Đã triển khai sau M1–M5:** Quên mật khẩu / OTP (`BE-104`), Tải ảnh bìa sách (`BE-210`), Báo cáo & 3 Dashboard (`BE-307`), Chuông thông báo & Giờ mở cửa công khai (`BE-111`, `BE-110`), Đánh giá sách (`BE-208`), Sửa bản sao lẻ trong hộp thoại Quản lý bản sao (`#56`/`#57`, `SYS-DF06` đã đóng ở `[Module4 -4]`) có kịch bản nghiệm thu ở mục **Mở rộng sau M1–M5** phía trên và `System Test Case.xlsx`.
- **Chưa có endpoint / ngoài phạm vi hiện tại:**
  - Import/export Excel qua API (FR-BOOK-06, FR-BOOK-07, BR-23), xuất báo cáo PDF/Excel (FR-RPT-05), chế độ Kiosk.
  - In phiếu mượn và biên nhận (FR-DESK-03, FR-DESK-07): client chưa có chức năng in.

## Tổng kết

| Mốc | Số ca | Đạt | Không đạt | Ghi chú |
|---|---|---|---|---|
| M1 | 16 | 16 | 0 | Đã chạy tay: tất cả đạt |
| M2 | 9 | 9 | 0 | Đã chạy tay: tất cả đạt |
| M3 | 13 | 13 | 0 | Đã chạy tay: tất cả đạt |
| M4 | 12 | 12 | 0 | Đã chạy tay: tất cả đạt |
| M5 | 8 | 8 | 0 | Đã chạy tay: tất cả đạt |
| Mở rộng sau M1–M5 | 14 | 14 | 0 | Đã chạy tay: tất cả đạt |
| X | 3 | 3 | 0 | Đã chạy tay: tất cả đạt |
| Cộng 75 ca gốc | 75 | 75 | 0 | |
| X bổ sung (X-04…X-07) | 4 | 4 | 0 | Thêm và chạy tay ngày 21/12/2026: tất cả đạt |
| X-08 (thêm sau khi sửa DEF-02) | 1 | 1 | 0 | Chạy tay ngày 21/12/2026: đạt |
| **Tổng** | **80** | **80** | **0** | **Đạt** |
