# LIBERO - Giai đoạn 5: Tinh chỉnh Phase 4 + màn hình Độc giả

> **Trạng thái kiểm chứng (đọc trước):** mã này **chưa được build và chưa chạy** (môi trường của tôi không có .NET/Windows).
> Chỉ có kiểm tra tĩnh (mục 8). Repo `Thu-Huong-k24/LIBERO` là private nên tôi **không kiểm tra được branch `UI` và `git status`**;
> gói được viết trên mã Phase 1-4 đã bàn giao (dựng lại từ 4 gói zip). Hãy `git status` trên branch `UI`, commit/stash thay đổi dở rồi giải nén đè.
> Điều kiện chuyển từ Phần A sang Phần B ("build thành công") **chưa thể xác nhận**; tôi vẫn làm cả hai phần theo yêu cầu "tự quyết định",
> vì vậy phần nào lỗi build thì gửi lại nguyên văn lỗi để sửa.

## 1. Phần A - tinh chỉnh Phase 4
- **A1. Icon xu hướng KPI:** `StatCard` có thêm `TrendDirection` (None/Up/Down) và `TrendTone` (Success mặc định/Warning/Danger).
  Dùng icon đường biểu đồ có mũi tên (vector `Icon.trendingup`, `Icon.trendingdown` trong `Resources/Icons.Extra.xaml`), thay cho ký tự tam giác trong chữ.
  Chữ `Trend` không còn chứa ▲/▼. Chiều tăng/giảm phân biệt bằng hình dạng, màu chỉ là phụ (tăng không luôn là tốt: dùng `TrendTone="Danger"`).
  **Lưu ý:** tin nhắn không kèm hình tham khảo (chỉ có chữ) nên tôi vẽ theo mô tả (đường gấp khúc + đầu mũi tên, nét 1,8, 24 x 24); nếu bạn muốn dáng khác, gửi hình.
- **A2. Danh sách người dùng:** cột "Người dùng" dùng `Grid` 2 cột (avatar 36 px | tên + email, có cắt "…" và tooltip), ô và tiêu đề căn trái bằng style mới
  `AppDataGridCellStretch` / `AppDataGridColumnHeaderLeft` (trong `Resources/Styles/Tables.xaml`). Không còn căn giữa theo độ dài nội dung.
  Cũng dùng cho cột "Sách" (bìa + tên) ở các màn Độc giả.
- **A3. Rà soát hồi quy Phase 4:** đọc lại mã BookCover (9 kiểu + dự phòng), Pager, BookCard, StatusBadge, StatCard, BlockTabs và trang thử nghiệm.
  Logic phân trang đã kiểm bằng bản port Python: 1/3 -> `[1] 2 3`; 1/31 -> `[1] 2 3 … 31`; 15/31 -> `1 … 14 [15] 16 … 31`; 31/31 -> `1 … 29 30 [31]`; 1/1 -> `[1]`.
  Không tìm thấy lỗi mới qua đọc mã; **hiển thị thực tế của BookCover/Pager vẫn cần bạn kiểm trên máy**.

## 2. Phần B - 5 màn hình Độc giả (chỉ khi vai trò Độc giả)
| Màn hình | File | Nội dung |
|---|---|---|
| Trang chủ | `Views/Reader/ReaderDashboardView.xaml`, `ViewModels/Reader/ReaderDashboardViewModel.cs` | Hero tìm sách + chip từ khóa; 4 `StatCard` (đang mượn x/5, sắp đến hạn, quá hạn, đặt giữ còn hiệu lực); thao tác nhanh; bảng "Sách cần trả"; "Sách nổi bật" (BookCard); banner |
| Tra cứu sách | `BrowseBooksView`, `BrowseBooksViewModel` | Từ khóa, thể loại, tình trạng, Xóa bộ lọc, lưới/bảng, `Pager`, đang tải/rỗng/lỗi (Thử lại). Ô tìm kiếm trên cùng và ô từ khóa của trang đồng bộ hai chiều |
| Chi tiết sách | `BookDetailView`, `BookDetailViewModel` | Bìa, thông tin có trong model, tình trạng + số bản sao, **Đặt giữ** (có hộp xác nhận), **Thêm/Bỏ yêu thích**, banner đơn đặt giữ hiện có, vị trí kệ |
| Sách đã đặt giữ | `ReservationsView`, `ReservationsViewModel` | Tab Đang hiệu lực / Đã đóng, còn giữ bao lâu (đỏ khi <= 12 giờ), **Hủy đặt** có xác nhận |
| Đang mượn | `MyLoansView`, `MyLoansViewModel` | Tab Đang mượn / Lịch sử / Tiền phạt; trạng thái Đang mượn / Sắp đến hạn / Quá hạn; **Gia hạn**; cảnh báo khi có sách quá hạn |

Tất cả dùng `BookCover`, `BookCard`, `StatusBadge`, `StatCard`, `BlockTabs`, `Pager`, `EmptyState` và dịch vụ mock; dữ liệu không nằm trong View hay code-behind.
Điều hướng: Trang chủ -> Tra cứu (nút Tìm sách/chip/Thao tác nhanh) -> Chi tiết (bấm thẻ sách hoặc tên sách trong bảng) -> Đặt giữ -> Sách đã đặt giữ (thấy đơn mới, số bản sao giảm).
Sau mỗi thao tác (đặt, hủy, gia hạn, yêu thích) ViewModel gọi dịch vụ rồi **tải lại dữ liệu**; thông báo thành công/thất bại lấy từ kết quả dịch vụ.
Các vai trò Thủ thư/Quản trị vẫn thấy trang placeholder như trước. Trang thử nghiệm Phase 4 mở từ nút "Thử nghiệm control dữ liệu (demo)" cuối Trang chủ Độc giả.

## 3. Dịch vụ và mock data mở rộng
- `ILoanService`: thêm `RenewAsync`, `GetRenewalChecksAsync`; `LoanQuery` thêm `BorrowerId`.
- `IReservationService` + `MockReservationService` (mới): xem, đặt, hủy, tự hết hạn sau 72 giờ.
- `IFavoriteService` + `MockFavoriteService` (mới, tối thiểu): kiểm tra/đổi yêu thích. Màn "Yêu thích" vẫn thuộc Giai đoạn 6.
- `IBookService.GetFeaturedBooksAsync`: sách còn bản sao, điểm đánh giá cao nhất trước.
- Model: `Reservation`, `ReservationStatus`, `ServiceResult(<T>)`, `LoanPolicy` (các quy tắc BR), `LoanDisplayStatus`; `Loan` thêm `Book`, `RenewalCount`, `IsFinePaid`; `Book.AvailableCopies` và `Loan.DueDate` đổi `init` thành `set` để mock sửa trực tiếp.
- `ISessionContext.UserId` (mới): Độc giả = `22520001` (Lê Minh Anh), Thủ thư `NV0007`, Quản trị `AD0001`.
- Dữ liệu mẫu: 8 phiếu mượn, 4 đơn đặt giữ, 2 sách yêu thích; "bây giờ" của dữ liệu mẫu cố định **18/10/2026 09:00** (`MockDataSeed.Now`) để khớp thông báo mẫu.
  Dữ liệu kết quả: Lê Minh Anh đang mượn 3/5 (1 sắp đến hạn, 2 quá hạn), 2 đơn đặt giữ còn hiệu lực.
- Dữ liệu mock nằm trong bộ nhớ: đặt/hủy/gia hạn/yêu thích mất khi tắt ứng dụng.

## 4. Quy tắc nghiệp vụ áp dụng (từ SRS; chi tiết ở `Models/LoanPolicy.cs`)
BR-01 tối đa 5 cuốn; BR-02 14 ngày; BR-03 gia hạn 1 lần +7 ngày; BR-04 giữ 72 giờ; BR-05 phạt 5.000 ₫/ngày, nợ phạt thì khóa đặt giữ; BR-09 đặt giữ trừ, hủy/hết hạn cộng 1 bản sao; BR-11 nhắc trước 2 ngày (sắp đến hạn) và 12 giờ (đơn sắp hết hạn).

## 5. Các quyết định cần bạn xác nhận
1. **Gia hạn theo SRS, chặt hơn prototype.** SRS BR-03: chỉ gia hạn khi tài khoản không có sách quá hạn/nợ phạt và sách không bị người khác đặt giữ; prototype chỉ chặn theo từng phiếu.
   Với dữ liệu mẫu hiện tại, Lê Minh Anh có 2 sách quá hạn nên **nút Gia hạn bị khóa ở cả 3 phiếu** (tooltip và banner nêu lý do). Muốn hành vi như prototype (để thấy gia hạn thành công với phiếu TX-2402):
   đặt `LoanPolicy.BlockRenewalWhenAccountHasOverdue = false` rồi build lại.
2. "Nợ tiền phạt" làm khóa đặt giữ chỉ tính khoản **đã ghi nhận khi trả sách mà chưa thu**; khoản tạm tính của sách quá hạn chưa trả không khóa (nếu không, độc giả mẫu không thể đặt giữ).
3. Hủy đặt giữ cho phép cả đơn **Chờ xác nhận và Đã xác nhận** (SRS UC-07 ghi "Pending" nhưng mô tả "còn hiệu lực").
4. Không cho đặt giữ trùng một cuốn khi đã có đơn còn hiệu lực (phòng thủ, SRS chưa nêu).
5. "Sách nổi bật" = đánh giá cao nhất còn bản sao (model chưa có "sách mới nhập").
6. KPI trang chủ Độc giả **không có icon xu hướng** vì chưa có dữ liệu theo thời gian (không bịa số); icon xu hướng đã sẵn trong `StatCard` cho Báo cáo (Giai đoạn 8).

## 6. Chưa làm / ghi nhận cho giai đoạn sau
Đánh giá và nhận xét sách (BR-10, chưa mô hình hóa), màn "Yêu thích" và "Tài khoản" (Giai đoạn 6), trả sách/thu phạt (Thủ thư), chi tiết sách cho Thủ thư (Giai đoạn 7),
sắp xếp theo độ liên quan (dịch vụ mock sắp theo mã sách), ghi nhớ bộ lọc khi tắt ứng dụng.

## 7. File đã sửa / thêm
Xem `FILES.txt` trong gói (danh sách đầy đủ, chia "ghi đè" và "tạo mới"). File có sẵn bị sửa nhỏ: `App.xaml(.cs)`, `Controls/StatCard.cs`, `Controls/StatusBadge.cs`,
`Models/Book.cs`, `Models/Loan.cs`, `Data/Mock/MockDataSeed.cs`, `Services/Data/*` (Queries, IBook/ILoan, MockBook/MockLoan), `Services/Navigation/PageFactory.cs`,
`Services/Session/ISessionContext.cs` + `DemoSessionContext.cs`, `Services/Notifications/MockNotificationService.cs` (tham số chi tiết sách là mã "B002"),
`ViewModels/Pages/PageViewModelBase.cs`, `ViewModels/Shell/ShellViewModel.cs` (đồng bộ ô tìm kiếm), `Resources/DataTemplates.xaml`, `Resources/Styles/DataControls.xaml`, `Resources/Styles/Tables.xaml`,
`Views/Testing/DataControlsGalleryView.xaml`.

## 8. Kết quả kiểm tra
**Đã chạy (tĩnh):** 46 file XAML hợp lệ; không thiếu resource/namespace/kiểu/icon; 2 bảng màu cùng bộ khóa; `x:Class` khớp code-behind; 119 file C# qua kiểm tra cú pháp;
bản port Python của logic phân trang, KPI và quy tắc đặt giữ/gia hạn cho kết quả như mô tả.
**Chưa chạy (cần bạn kiểm):** build .NET 8; chạy ứng dụng; hiển thị BookCover/icon xu hướng/bố cục các màn mới; thao tác đặt giữ, hủy, gia hạn, yêu thích; chuyển sáng/tối; hồi quy Phase 1-4.

## 9. Danh sách kiểm tra khi chạy
- [ ] Đăng nhập Độc giả: Trang chủ có 4 KPI (3 / 5, 1, 2, 2), bảng "Sách cần trả" 3 dòng (TX-2406 quá hạn, TX-2401 quá hạn, TX-2402 còn 1 ngày), 5 sách nổi bật.
- [ ] Gõ "algorithms" ở hero rồi Enter: sang Tra cứu với từ khóa đó, ô trên cùng cũng hiện từ khóa; "kinh te" tìm ra "Giáo trình Kinh tế vi mô".
- [ ] Tra cứu: lọc thể loại/tình trạng, Xóa bộ lọc, đổi lưới/bảng, đổi 4/8/24 mỗi trang, trang rỗng; quay lại từ Chi tiết vẫn giữ bộ lọc.
- [ ] Chi tiết "Introduction to Algorithms": nút Đặt giữ -> xác nhận -> toast + banner "Bạn đã đặt giữ...", số khả dụng 7 thành 6; mở "Sách đã đặt giữ" thấy đơn mới; Hủy đặt -> số về 7.
- [ ] "Clean Architecture" hiện "Đã đặt giữ" (đã có RS-1031); "AI: A Modern Approach" hiện "Hết sách" (nút khóa).
- [ ] Đang mượn: 3 phiếu với trạng thái đúng; Gia hạn bị khóa kèm lý do (xem mục 5.1); tab Lịch sử 2 phiếu, tab Tiền phạt 3 khoản (30.000 đã thanh toán, 15.000 và 30.000 tạm tính).
- [ ] Sáng/tối: chữ trong ô hero luôn tối trên nền trắng; badge, banner cảnh báo đủ tương phản.
- [ ] Hồi quy: đăng nhập, đăng ký, quên mật khẩu, đăng xuất, trang thử nghiệm Phase 4 (KPI có icon xu hướng, bảng người dùng thẳng cột).
