# Báo cáo sửa Giai đoạn 6

## Yêu cầu và kết quả

| Yêu cầu | Kết quả |
|---|---|
| Hero Độc giả: mascot trong khung tròn như prototype | Đã làm bằng `MascotCircle` (160 px, nền kem, viền mờ 7 px, ảnh 128 px). **Chưa kiểm tra bằng mắt** (không chạy được WPF ở đây). |
| Hero Thủ thư: mascot #4 trong khung tròn | Đã làm: `Assets/Images/Mascot/mascot-librarian.png` (480x480, tách nền từ bảng thương hiệu), khóa `Img.MascotLibrarian`. |
| Đồng bộ dữ liệu mẫu: mượn/trả, hỏng/mất, mã vạch, xác nhận/từ chối đặt giữ, kho, thêm/sửa sách, bản sao, phạt | `MockDataSeed` là kho dữ liệu dùng chung; mọi dịch vụ đọc/ghi cùng một kho nên các màn hình luôn khớp. Có kiểm tra toàn vẹn dữ liệu (27 test). |
| Kiểm thử hồi quy Giai đoạn 5-6 | 117 kiểm tra logic, đạt cả 117 (xem bên dưới). |

## Thay đổi chính

- `Models/BookCopy.cs`, `ScannedCopy.cs`; `Book.Copies` và các số đếm tính từ bản sao.
- `Loan` có `CopyBarcode`, `FinePaidAt`, `FineCollectedBy`, snapshot mức phạt; `Reservation` có `Completed`, `CopyBarcode`.
- `MockLoanService`: quét mã vạch, mượn từ đơn đã xác nhận → `Completed`, trả Tốt/Hỏng/Mất.
- `MockReservationService`: đặt giữ chiếm một bản Available → Reserved; hủy/từ chối/hết hạn trả lại.
- `MockBookService`: bản sao, sinh mã vạch khi thêm/nhập, ghi hỏng/mất/khôi phục, sửa vị trí.
- Giao diện: cột "Mã vạch" ở Quầy mượn/trả.

## Kiểm thử đã chạy (bộ logic, không phải WPF)

| Nhóm | Số kiểm tra | Đạt |
|---|---|---|
| Toàn vẹn dữ liệu mẫu | 27 | 27 |
| Mượn theo mã vạch | 26 | 26 |
| Trả: Tốt/Hỏng/Mất, phạt | 20 | 20 |
| Đặt giữ theo bản sao | 20 | 20 |
| Gia hạn (hồi quy GĐ 5) | 5 | 5 |
| Thêm/sửa sách, bản sao | 19 | 19 |
| **Tổng** | **117** | **117** |

## Chưa kiểm chứng

Biên dịch WPF, chạy ứng dụng, hiển thị khung tròn mascot, layout thật. Xem `FINAL_FRONTEND_QA_REPORT.md`.
