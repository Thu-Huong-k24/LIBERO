# Báo cáo hoàn thành Giai đoạn 8 - Độc giả + Thủ thư

## Độc giả

| Màn hình | Chức năng |
|---|---|
| **Yêu thích** (`WishlistView`) | Lưới thẻ sách đã lưu, mở chi tiết, **Bỏ yêu thích** (cập nhật ngay + toast), trạng thái rỗng, nút Tra cứu thêm. Mỗi độc giả chỉ thấy danh sách của mình. |
| **Tài khoản** (`AccountView`) | Thẻ thông tin (mã, vai trò, ngày tham gia, số đang mượn, nợ phạt); sửa họ tên + số điện thoại (Lưu / Hoàn tác), email chỉ đọc; đổi mật khẩu (3 ô có nút mắt, kiểm tra từng ô). |

Đặt giữ, Mượn & Lịch sử, Chi tiết sách, Tra cứu đã có từ Giai đoạn 5-6 và được hồi quy.

## Thủ thư

| Chức năng | Mô tả |
|---|---|
| **Quản lý bản sao** | Nút mới ở mỗi dòng Quản lý kho mở hộp thoại: mã vạch, trạng thái, tình trạng, vị trí, ghi chú; **Lưu** vị trí, **Hỏng**, **Mất** (bắt buộc lý do), **Đưa lại kho**. Bản đang mượn/giữ bị khóa. Đóng hộp thoại thì danh sách kho tải lại. |
| **Thu nợ phạt** | Ở Quầy mượn, khi độc giả có nợ: nút **Thu tiền mặt** + xác nhận; thu xong kiểm tra lại điều kiện và mở lại quyền mượn. Ghi Audit Log và người thu. |
| **Báo cáo** | Dùng chung màn Báo cáo của Admin (BR-32). |
| Mượn/Trả theo mã vạch, đặt giữ, thêm/sửa sách | Từ Giai đoạn 6. |

## Kiểm thử (đạt 54/54)

Tài khoản (hồ sơ, mật khẩu) 25, Yêu thích 8, Quản lý bản sao 14, Thu nợ phạt 7.

## Còn thiếu / hạn chế

- Không có đánh giá/xếp hạng (D-08) và màn Chi tiết sách của Thủ thư (D-31).
- Thu nợ phạt chỉ thu toàn bộ (câu hỏi C-1).
- Mật khẩu chỉ là dữ liệu mẫu trong bộ nhớ; đăng nhập demo không dùng nó.
- Các màn mới chưa được xem bằng mắt trong WPF.
