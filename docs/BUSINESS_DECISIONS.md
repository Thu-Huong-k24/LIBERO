# LIBERO - Sổ quyết định nghiệp vụ (Giai đoạn 5-8)

Thứ tự ưu tiên nguồn: quyết định của chủ dự án > SRS/BR > use case > SDD/Contracts > mã hiện có > prototype HTML (chỉ tham khảo giao diện) > tài liệu khác.

**Loại**: **A** = làm đúng đặc tả. **B** = giả định hợp lý: đã cài đặt, có chú thích trong mã, có kiểm thử. **C** = quyết định nghiệp vụ quan trọng cần chủ dự án xác nhận.

| ID | Chủ đề | Nguồn | Quyết định / giả định | Loại | Ảnh hưởng | Trạng thái |
|---|---|---|---|---|---|---|
| D-01 | Bản sao hỏng/mất | Chủ dự án | Bản sao Hỏng hoặc Mất có trạng thái `Unavailable`, không tính vào số khả dụng. | A | `MockLoanService.ReturnBookAsync`, `MockBookService.SetCopyConditionAsync`, `Book.AvailableCopies` | Đã cài, có test |
| D-02 | Mã vạch | Chủ dự án, BR-19 | Mỗi `BookCopy` có mã vạch riêng, duy nhất, liên tiếp (`LB-000001`...). Quét ISBN/mã đầu sách ở quầy mượn bị từ chối vì không xác định được bản sao. | A | `MockDataSeed.NextBarcode`, `ScanCopyForBorrowAsync` | Đã cài, có test |
| D-03 | Gia hạn | Chủ dự án, BR-03 | Không gia hạn nếu có sách quá hạn, còn nợ phạt đã ghi nhận hoặc có người đặt giữ; tối đa 1 lần, +7 ngày. | A | `EvaluateRenewal` | Đã cài, có test |
| D-04 | Đặt giữ khi còn nợ | Chủ dự án | Chặn đặt giữ khi còn khoản phạt **đã ghi nhận** chưa thanh toán. | A | `ReserveAsync` | Đã cài, có test |
| D-05 | Phạt tạm tính | Chủ dự án | Tiền phạt tạm tính của sách đang quá hạn **không** phải nợ đã ghi nhận. | A | `Loan.Fine`, `HasUnpaidRecordedFine` | Đã cài |
| D-06 | Hủy đơn giữ | Chủ dự án | Hủy được đơn Chờ xác nhận và Đã xác nhận; khi hủy/từ chối/hết hạn, bản sao đang giữ trả về Available. | A | `CancelAsync`, `RejectAsync` | Đã cài, có test |
| D-07 | Đơn giữ trùng | Chủ dự án | Một độc giả không có hai đơn còn hiệu lực cho cùng một đầu sách. | A | `ReserveAsync` | Đã cài, có test |
| D-08 | Đánh giá/nhận xét | Chủ dự án | Không làm đánh giá, xếp hạng (yêu cầu không quy định). Màn Yêu thích và Chi tiết sách không có sao/bình luận. | A | không có mã | Đã chốt |
| D-09 | Mượn từ đơn đã xác nhận | BR-13 | Mượn đúng bản sao đang giữ cho độc giả thì đơn chuyển `Completed`. | A | `CreateLoansAsync` | Đã cài, có test |
| D-10 | Đền sách hỏng/mất | BR-06, BR-18 | Đền 100% giá + 20.000 ₫ phí xử lý; trả Tốt thì bản sao về Available. | A | `LoanPolicy.Compensation` | Đã cài, có test |
| D-11 | Không hồi tố | BR-35 | Mức phạt và phí xử lý được **chụp lại** trên từng phiếu lúc lập; đổi cấu hình chỉ áp dụng cho phiếu/đơn tạo sau đó. | A | `Loan.FinePerDay`, `LateFine(due, ret, rate)` | Đã cài, có test |
| D-12 | Khoảng giá trị tham số | BR-35 (không nêu khoảng) | MaxBooks 1-20, LoanDays 1-60, FineRate 0-100.000 ₫, ReserveHours 1-168. Ngoài khoảng bị từ chối. | B | `SystemSettingsRules` | Đã cài, có test |
| D-13 | Tự khóa / tự đổi vai trò | BR-30; B cho đổi vai trò | Admin không tự khóa mình (A). Không tự đổi vai trò của chính mình (B, tránh tự mất quyền quản trị). | A + B | `LockAsync`, `UpdateAsync` | Đã cài, có test |
| D-14 | Đổi vai trò khi còn giao dịch | BR-34 (không nêu) | Không đổi vai trò của Độc giả còn sách mượn, đơn giữ hoặc nợ phạt. Đổi vai trò luôn ghi Audit Log. | B | `MockUserService.UpdateAsync` | Đã cài, có test |
| D-15 | Mã người dùng | BR-33 | Độc giả `22`+6 số, Thủ thư `NV`+4 số, Admin `AD`+4 số; tăng dần theo số lớn nhất hiện có. | A | `MockUserService.CreateAsync` | Đã cài, có test |
| D-16 | Mật khẩu tạm | BR-27, BR-33 | Mật khẩu tạm ≥ 8 ký tự; có tùy chọn gửi email kích hoạt (hiện chỉ mô phỏng, chưa gửi thật). | A + B | `UserEditorDialogViewModel` | Đã cài |
| D-17 | Audit Log chỉ đọc | BR-36 | Dịch vụ chỉ có thao tác đọc; Admin xem, lọc, tìm kiếm, phân trang. Dữ liệu là bộ nhớ tạm, **không** lưu bền. | A + B | `IAuditLogService` | Đã cài, có test |
| D-18 | Nhóm sự kiện nhật ký | BR-36 (không liệt kê) | 6 nhóm: Tài khoản, Cấu hình, Mượn trả & phạt, Kho sách, Đặt giữ, Bảo mật. Các thao tác ghi dữ liệu của mock service đều ghi một dòng. | B | `AuditCategory` | Đã cài |
| D-19 | Bí mật SMTP | An toàn | Mật khẩu SMTP luôn hiện `********`, để nguyên nghĩa là giữ mật khẩu cũ; không bao giờ ghi vào Audit Log. | B | `SystemConfigViewModel` | Đã cài, có test |
| D-20 | Báo cáo dùng chung | BR-32 | Admin và Thủ thư cùng xem Báo cáo; Độc giả không vào được. | A | `RouteCatalog.IsRouteAllowed` | Đã cài, có test |
| D-21 | Định nghĩa KPI báo cáo | Không nêu | "Tháng này" theo đồng hồ mock (18/10/2026). Lượt mượn = phiếu có ngày mượn trong tháng; Phạt đã thu = phiếu có ngày thu tiền trong tháng; Quá hạn = phiếu trạng thái Overdue. Kỳ: 3 tháng, 6 tháng, năm nay. | B | `MockReportService` | Đã cài, có test |
| D-22 | Định dạng xuất báo cáo | Không nêu | Chỉ xuất CSV UTF-8 có BOM. PDF/Excel cần thư viện bên thứ ba (hiện không thêm NuGet). | B | `CsvReportExportService` | Còn thiếu |
| D-23 | Phân quyền route ở giao diện | BR-32 | Route không thuộc vai trò → toast + về Tổng quan. Chỉ là lớp bảo vệ giao diện; máy chủ phải kiểm tra lại khi có API. | B | `PageFactory.Create` | Đã cài, có test |
| D-24 | Yêu thích theo người dùng | UC-06 | Mỗi độc giả chỉ thấy/sửa danh sách của mình. | A | `WishlistViewModel` | Đã cài, có test |
| D-25 | Hồ sơ và mật khẩu | UC-03, BR-26/27 | Độc giả tự sửa họ tên, số điện thoại; email chỉ đọc (định danh duy nhất). Đổi mật khẩu cần mật khẩu hiện tại, mới ≥ 8 ký tự và khác cũ. Mật khẩu mẫu mặc định `12345678`; đăng nhập demo không kiểm tra mật khẩu. | B | `MockUserService`, `AccountViewModel` | Đã cài, có test |
| D-26 | Thu nợ phạt tại quầy | BR-16 | Thu **toàn bộ** nợ đã ghi nhận của độc giả bằng tiền mặt, có hộp thoại xác nhận; sau đó mở lại quyền mượn. | B | `BorrowDeskViewModel.CollectDebtCommand` | Đã cài, có test. **Xem câu hỏi C-1** |
| D-27 | Khôi phục bản sao | BR-18 (không nêu) | Bản Hỏng/Mất có thể "Đưa lại kho" (về Available, Tốt) và ghi Audit Log; bản đang mượn/giữ không đổi được; ghi hỏng/mất bắt buộc có lý do. | B | `SetCopyConditionAsync` | Đã cài, có test |
| D-28 | Không xóa sách có lịch sử | Chủ dự án | Không có thao tác xóa sách trong giao diện. | A | `ManageBooksView` | Đã chốt |
| D-29 | Hero Admin không có linh vật | Prototype | Giữ theo prototype: Admin không có mascot; Độc giả và Thủ thư dùng mascot trong khung tròn. | A | `*DashboardView.xaml` | Đã cài (chưa kiểm tra bằng mắt) |
| D-30 | Dữ liệu mẫu | Chủ dự án | 18 đầu sách, 120 bản sao, 34 người dùng (30 độc giả), 296 phiếu mượn (28 đang mở, phần còn lại là lịch sử từ 02/01/2026), 9 đơn giữ, 13 dòng Audit. Đủ để báo cáo có xu hướng; **không** phải 10-20 nghìn bản ghi, nên phân trang/lọc trong mock là mô phỏng. | B | `MockDataSeed.Builder` | Đã cài |
| D-31 | Chi tiết sách cho Thủ thư | Phạm vi | Thủ thư không có màn "Chi tiết sách" riêng: việc cần làm (xem tồn kho theo bản, sửa vị trí, ghi hỏng/mất) nằm trong Quản lý kho + hộp thoại Bản sao. Route chi tiết sách chỉ mở cho Độc giả. | B | `RouteCatalog` | Đã chốt |

## Câu hỏi cần chủ dự án quyết định (loại C)

**C-1.** Hiện thu nợ phạt là *thu toàn bộ một lần* (D-26). Thư viện có cần **thu từng phần** hoặc **miễn/giảm phạt** (có người duyệt và ghi lý do) không? Nếu có, cần thêm trường "đã thu" trên khoản phạt và quy tắc phân quyền (Thủ thư hay chỉ Admin được miễn).
