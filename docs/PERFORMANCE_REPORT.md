# Báo cáo đo hiệu năng LIBERO API

Ngày đo: 2026-12-29. Công cụ: k6. Kịch bản: [`tools/loadtest/`](../tools/loadtest/).

## 1. Phạm vi

| NFR | Yêu cầu | Đo thế nào |
|---|---|---|
| NFR-02 | Tìm sách và tra cứu lịch sử mượn dưới 2 giây | p95 của `GET /api/books/search`, `GET /api/loans/mine` |
| NFR-03 | 50–100 client đồng thời, máy chủ không treo | Hai lượt 50 và 100 người dùng ảo, tỉ lệ lỗi dưới 1% |
| NFR-04 | Khoảng 500–700 tài khoản, phân trang phía server | Dữ liệu 725 tài khoản; đo `GET /api/admin/users` có phân trang |

NFR-01 (chuyển màn hình không quá 1 giây) là chỉ tiêu của giao diện WPF, **không nằm trong lần đo này**.

## 2. Môi trường

- Máy: Intel Core i5-10500H (12 luồng), 16 GB RAM, Windows 11.
- API bản Release (.NET 10), môi trường `Production`, chạy trên cùng máy với k6 và PostgreSQL.
- PostgreSQL 16 trong container tạm (cổng 5599), xóa sau khi đo.
- Dữ liệu: 725 tài khoản, 1.012 đầu sách, 3.516 bản sao, 9.706 phiếu mượn.
- Giới hạn tần suất đăng nhập được nới (`RateLimiting:PublicAuth:PermitLimit`), vì mọi người dùng ảo đi chung một địa chỉ IP.

## 3. Kịch bản

Mỗi người dùng ảo là một độc giả riêng: đăng nhập một lần, rồi lặp *tìm sách → xem chi tiết → xem lịch sử mượn*, nghỉ 1 giây giữa các bước. Tăng tải trong 15 giây, giữ 90 giây. Một người dùng ảo gọi thêm danh sách tài khoản bằng quyền Admin.

## 4. Kết quả

Thời gian phản hồi p95 (ms); trong ngoặc là p99.

| Endpoint | 50 client | 100 client | Ngưỡng |
|---|---|---|---|
| Tìm sách | 19,4 (26,6) | 17,2 (30,7) | < 2000 |
| Lịch sử mượn | 28,9 (36,8) | 26,1 (43,4) | < 2000 |
| Chi tiết sách | 20,9 (25,9) | 16,6 (30,1) | < 2000 |
| Danh sách tài khoản | 7,1 (25,4) | 6,0 (8,4) | < 2000 |
| Đăng nhập | 313,6 (505,1) | 315,5 (332,2) | không đặt |

| Chỉ số | 50 client | 100 client |
|---|---|---|
| Số request | 4.966 | 9.918 |
| Request/giây | 45,7 | 91,6 |
| Tỉ lệ lỗi | 0% | 0% |

Đăng nhập chậm hơn hẳn các request khác do băm mật khẩu BCrypt, đây là chủ ý về bảo mật.

## 5. Kết luận

NFR-02, NFR-03 và NFR-04 **đạt trong điều kiện đo ở trên**.

## 6. Giới hạn của lần đo

- Đo qua `127.0.0.1`, không có độ trễ mạng LAN.
- Tải sinh ra trên cùng máy với máy chủ.
- Chủ yếu là thao tác đọc; chưa đo tải ghi (đặt giữ, mượn, trả). Tính đúng đắn khi tranh chấp đã có test đồng thời riêng, nhưng chưa đo thời gian.
- Chưa tìm ngưỡng chịu tải tối đa, mới xác nhận mức NFR yêu cầu.
- Một lượt đo cho mỗi mức tải, mỗi lượt khoảng 105 giây; chưa có bài chạy dài (soak test).

## 7. Chạy lại

```bash
# Cần Docker, .NET 10 SDK và k6 trong PATH
bash tools/loadtest/run-loadtest.sh
```

Kết quả thô nằm ở `TestResults/loadtest/` (không commit).
