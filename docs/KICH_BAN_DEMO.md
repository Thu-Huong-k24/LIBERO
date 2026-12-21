# Kịch bản demo LIBERO (khoảng 15–20 phút)

Dữ liệu và kết quả mong đợi lấy từ `docs/MANUAL_TEST_M1_M5.md` (mã case ghi trong ngoặc). Mật khẩu mọi tài khoản demo: `12345678`.

| Vai trò | Đăng nhập | Mã thẻ |
|---|---|---|
| Admin | `admin@gmail.com` | AD0001 |
| Thủ thư | `libarian@gmail.com` (không có chữ "r") | NV0007 |
| Độc giả A | `user@gmail.com` | 22520001 |
| Độc giả B | `reader2@gmail.com` | 22520002 |
| Độc giả bị khóa | `locked@gmail.com` | 22520003 |

## 0. Chuẩn bị trước giờ demo

1. Mở Docker Desktop, chạy `docker compose --profile mail up -d`, đợi `libero-postgres` ở trạng thái `healthy`. Nếu báo trùng cổng 1025/8025 thì bỏ qua, Mailpit của project khác dùng được.
2. Mở Visual Studio, `LIBERO.sln`, bấm **Ctrl+F5** (chạy cả API và WPF). Đợi API báo `Now listening on: http://localhost:5080`.
3. Mở sẵn trình duyệt: **Mailpit http://localhost:8025** và **http://localhost:5080/health**.
4. Dữ liệu nên ở trạng thái mới. Kịch bản đi theo thứ tự, ca sau dùng dữ liệu ca trước; chạy lại lần hai cần reset DB (hỏi trước khi chạy `docker compose down -v`).
5. Cấu hình SMTP trước (mục 1), nếu không email sẽ nằm ở `email_outbox` và không hiện trong Mailpit.

## 1. Admin: cấu hình SMTP để Mailpit nhận thư (M5-06)

- Đăng nhập `admin@gmail.com` → **Cấu hình**.
- Tích **Bật gửi email**, **bỏ tích** Dùng SSL/TLS, Máy chủ `localhost`, Cổng `1025`, Email gửi `admin@gmail.com`, Mật khẩu ứng dụng nhập bất kỳ → **Lưu cấu hình** → **Gửi email thử**.
- **Chỉ cho cô:** mở **Mailpit** (http://localhost:8025) thấy thư tới `admin@gmail.com`. Đóng và mở lại màn Cấu hình, ô mật khẩu hiện `********` (mật khẩu không bao giờ trả về, chỉ che).

## 2. Độc giả: đăng nhập, tra cứu, đặt giữ (M1, M2)

- Đăng nhập `user@gmail.com`. Tra cứu sách, xem trạng thái khả dụng.
- Đặt giữ **"AI: A Modern Approach"** (còn 2 bản) → báo mã RS-xxxx, khả dụng còn 1 (M2-01).
- Đăng nhập `reader2@gmail.com`, đặt giữ cùng sách (bản cuối) → khả dụng **0, "Hết sách"** (M2-03). Nói: hai người cùng đặt bản cuối thì đúng một người nhận 201, người kia 409, tồn kho không âm.
- Mở **Đơn giữ của tôi** ở mỗi tài khoản: chỉ thấy đơn của mình, không thấy đơn người kia (M2-05, kiểm tra truy cập chéo).
- Độc giả B hủy đơn → khả dụng về 1 (M2-06).
- **Mailpit:** thư xác nhận đặt giữ của độc giả.

## 3. Thủ thư: xác nhận đơn, mượn, trả, gia hạn, phạt (M2, M3)

Đăng nhập `libarian@gmail.com`.

1. **Đặt giữ** → xác nhận đơn của độc giả A → "Đã xác nhận" (M2-07).
2. **Quầy mượn** → thẻ `22520003` → Kiểm tra thẻ: báo bị khóa, không tạo phiếu (M3-02).
3. Thẻ `22520001` → Kiểm tra thẻ: hoạt động, đang mượn 0/5, nợ 0 ₫ (M3-01).
4. Quét `LB-B002-1` và `LB-B009-1` → **Xác nhận mượn**: phiếu TX-xxxx, hạn trả = hôm nay + 14 ngày (M3-03).
5. Mượn tiếp bản đang giữ của "AI: A Modern Approach" cho độc giả A: đơn giữ thành "Hoàn tất", tồn kho không bị trừ hai lần (M3-04).
6. Thẻ `22520002` quét `LB-B002-1` (đang có người mượn): báo bản sao không khả dụng (M3-05).
7. Độc giả A gia hạn "Design Patterns": hạn +7 ngày. Gia hạn lần hai: báo hết lượt, 409 `RENEWAL_LIMIT_REACHED` (M3-07).
8. **Quầy trả** `LB-B009-1`, tình trạng Tốt: trễ 0 ngày, phạt 0 ₫ (M3-08). Nói về BR-05: đúng hạn không phạt.
9. **Trả trễ có phạt** (cần SQL A trong `MANUAL_TEST_M1_M5.md`, phần "Câu SQL hỗ trợ", để đẩy phiếu `LB-B002-1` quá hạn 3 ngày): quét `LB-B002-1` → trễ 3 ngày, phạt **15.000 ₫** (M3-09). Chọn tình trạng **Hỏng**, không tích thu tiền: tổng **415.000 ₫** = 15.000 + 380.000 + 20.000 (M3-10).
10. Độc giả A xem tab **Tiền phạt**: hai dòng riêng, quá hạn 15.000 ₫ và đền bù 400.000 ₫ (M3-11). Nút Gia hạn bị khóa vì còn nợ (M3-12). Thủ thư thử mượn tiếp cho thẻ này: báo còn nợ phạt, không cho mượn (M3-13).
11. **Thu tiền mặt** đủ 415.000 ₫ ở Quầy mượn → hai khoản thành "Đã thanh toán"; kiểm tra lại, nợ 0 ₫, không thu trùng (M5-01, M5-02).

## 4. Quên mật khẩu bằng OTP qua Mailpit (E104)

- Ở màn Đăng nhập bấm **Quên mật khẩu?**, nhập `user@gmail.com` → **Gửi mã OTP**.
- Mở **Mailpit** lấy OTP 6 chữ số (OTP không hiện sẵn trên WPF khi chạy API; đừng chụp màn hình có OTP hay mật khẩu).
- Nhập OTP sai nhiều lần: từ lần sai thứ 5 OTP bị vô hiệu, mã đúng cũ cũng bị từ chối, phải xin mã mới (E104-02, BR-31).
- Yêu cầu OTP mới → xác thực → đặt mật khẩu mới `abcd1234` → đăng nhập → **đổi lại** `12345678` (E104-03).

## 5. Thủ thư: quản lý kho sách (M4)

- **Quản lý kho sách**: 5 thẻ thống kê khớp số liệu các bước trước (M4-01).
- Thêm sách với ISBN mới (ví dụ `978-6-049-99999-1`, thể loại "Toán học", 2 bản, mã vạch `LB-T001-1`) → thành công (M4-02).
- Thêm sách ISBN trùng `978-0-134-49416-6`: báo trùng ISBN (M4-03). Nhập bản với mã vạch đã có `LB-B002-2`: báo trùng mã vạch (M4-05).

## 6. Admin: người dùng, khóa tài khoản, Audit (M4, M5)

- **Quản lý người dùng**: lọc vai trò Độc giả, cột Mã là mã thẻ (M4-07).
- Tạo thủ thư mới → đăng nhập bằng tài khoản đó (M4-08).
- **Khóa** độc giả B kèm lý do → đăng nhập độc giả B bị từ chối, 403 `ACCOUNT_LOCKED`; mở khóa rồi đăng nhập lại được (M4-09, M4-10). Admin tự khóa mình bị chặn (M4-11). Đổi vai trò độc giả đang mượn/nợ thành thủ thư bị chặn (M4-12).
- Sai mật khẩu 5 lần tự khóa tài khoản và báo Admin (BR-28). **Mailpit/chuông thông báo:** Admin nhận thông báo.
- **Cấu hình**: đổi **MaxBooks** từ 5 thành 2 → Quầy mượn hiện hạn mức `/ 2` ngay, không cần khởi động lại (M5-04). Sau đó đổi lại 5 (M5-05).
- **Audit log**: thấy các dòng khóa/mở khóa, tạo tài khoản, đổi cấu hình, thu phạt, nhập kho, gửi email thử; mới nhất đứng đầu (M5-08).

## 7. Thông báo, báo cáo, đánh giá (E111, E307, E208)

- **Chuông thông báo** của độc giả: thông báo đặt giữ, phạt.
- **Báo cáo và Dashboard** của Admin/Thủ thư (có nút xuất CSV).
- **Đánh giá sách**: độc giả đã mượn sách gửi đánh giá 1–5 sao.

## 8. Email hết hạn đặt giữ (M5-07)

- Độc giả B đặt giữ "Nhà giả kim", chạy **SQL B** (làm đơn quá hạn 72 giờ), mở Đơn giữ của tôi: đơn thành "Hết hạn", khả dụng hoàn lại.
- **Mailpit:** có email báo hết hạn (có thể chậm vài phút vì job nền chạy mỗi 10 phút).

## 9. Bản đồ nhanh: chức năng ↔ nơi xem bằng chứng

| Cần chứng minh | Xem ở đâu |
|---|---|
| Email, OTP | Mailpit http://localhost:8025 |
| API sống | http://localhost:5080/health |
| Dữ liệu trong DB | `docker exec -it libero-postgres psql -U libero -d libero` |
| Ai làm gì | Admin → Audit log |
| Tranh chấp, 401/403, BR | `dotnet test tests/LIBERO.Api.Tests --filter "FullyQualifiedName~Concurrency"` |

## 10. Không demo được (nói thẳng)

Kiosk, import sách, xuất Excel/PDF, in phiếu, refresh token: ngoài phạm vi vì chưa có API hay chức năng tương ứng (Test Plan 2.3 §4.2).
