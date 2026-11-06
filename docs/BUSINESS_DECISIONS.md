# LIBERO - Các quyết định nghiệp vụ đã chốt

Áp dụng từ Giai đoạn 5 (bổ sung Giai đoạn 6). Nguồn quy tắc: SRS (số hiệu BR/UC). Hằng số tập trung ở `Models/LoanPolicy.cs`.

| # | Chủ đề | Quyết định | Nơi thực hiện |
|---|---|---|---|
| 1 | Gia hạn (BR-03) | Theo SRS, không theo prototype. Không gia hạn nếu tài khoản có sách quá hạn hoặc còn khoản phạt **đã ghi nhận chưa thanh toán**, hoặc sách đang bị độc giả khác đặt giữ; tối đa 1 lần, +7 ngày. Giữ `LoanPolicy.BlockRenewalWhenAccountHasOverdue = true`. Dữ liệu mẫu **không** bị sửa để nút Gia hạn hoạt động; nút bị khóa kèm lý do. | `MockLoanService.EvaluateRenewal`, `MyLoansView` |
| 2 | Điều kiện đặt giữ (BR-05) | Chặn khi còn khoản phạt **đã ghi nhận** chưa thanh toán. **Tiền phạt tạm tính** của sách đang quá hạn **không** phải khoản đã ghi nhận (SRS/mô hình dữ liệu không quy định như vậy). | `MockReservationService.ReserveAsync`, ghi chú tại `Loan.Fine` |
| 3 | Hủy đặt giữ | Hủy được đơn còn hiệu lực: Chờ xác nhận và Đã xác nhận. Không hủy đơn Hết hạn / Đã hủy / Đã từ chối. | `Reservation.IsActive`, `CancelAsync` |
| 4 | Đặt giữ trùng | Một độc giả không có hai đơn còn hiệu lực cho cùng một cuốn. | `ReserveAsync` |
| 5 | Đánh giá/nhận xét sách | Chưa triển khai (mô hình và dịch vụ chưa hỗ trợ; không thuộc phạm vi Giai đoạn 6). Ghi nhận là việc còn thiếu. | không có mã |

## Phân biệt "tiền phạt tạm tính" và "khoản nợ đã ghi nhận"
- **Tạm tính**: phiếu chưa trả, quá hạn; tăng 5.000 ₫/ngày (BR-05). Hiển thị cho độc giả, chưa chặn mượn/đặt giữ/gia hạn bởi chính nó (nhưng chính sách sách quá hạn thì có chặn mượn và gia hạn).
- **Đã ghi nhận**: tạo ra khi thủ thư xử lý trả sách. Nếu thủ thư tích "Đã thu tiền mặt" thì đã thanh toán; nếu không thì thành nợ và khóa mượn mới, đặt giữ, gia hạn.

## Quyết định bổ sung ở Giai đoạn 6 (cần xác nhận nếu muốn đổi)
- Mượn sách (UC-10) chặn khi: tài khoản khóa, nợ phạt đã ghi nhận, có sách quá hạn, đã đủ 5 cuốn (BR-01/07); mã không phải độc giả cũng bị từ chối.
- Trả sách (UC-11): phạt quá hạn = ngày trễ x 5.000 ₫ (BR-05); sách Hỏng/Mất đền 100% giá + 20.000 ₫ (BR-06); không bắt buộc đã thu tiền mặt (không thu thì ghi nhận nợ).
- **Thiếu thông tin trong SRS:** tồn kho khi sách trả về ở tình trạng Hỏng/Mất. Hiện **không** cộng vào số khả dụng; cần quy định (có thể liên quan BookCopy).
