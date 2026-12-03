# LIBERO - Giai đoạn 4: Bộ control dữ liệu và mock data

## Phạm vi
Chỉ bộ control dữ liệu dùng chung + mock data + một trang thử nghiệm (chỉ bản demo). **Không** làm Dashboard, Tra cứu sách,
Chi tiết sách, Đặt giữ, Đang mượn (Giai đoạn 5), không đụng backend, luồng xác thực hay màn hình Phase 1-3.

> Mã chưa được build hay chạy thử trên Windows. Repo `Thu-Huong-k24/LIBERO` (branch `UI`) là private nên tôi không kiểm tra
> được Git status; gói này viết trên mã Phase 1-3 đã bàn giao. Nếu code trên branch `UI` của bạn đã khác ở 6 file nêu dưới đây, hãy áp
> dụng tay phần thay đổi (nêu rõ ở mục 2). Các file mới không xung đột.

## 1. Cách áp dụng (trên branch UI)
1. `git status` trên branch `UI`, commit hoặc stash thay đổi đang dở.
2. Giải nén gói đè lên thư mục gốc workspace (chỉ file thay đổi và file mới). Không thêm package NuGet.
3. Rebuild Solution, F5.

## 2. 6 file có sẵn được sửa (thay đổi nhỏ)
| File | Thay đổi |
|---|---|
| `Models/AppRoute.cs` | Thêm giá trị `ControlGallery` |
| `Services/Navigation/RouteCatalog.cs` | `using LIBERO.Config;`; thêm tiêu đề cho `ControlGallery`; ở case Dashboard thêm `if (AppConfig.IsDemoMode) related.Add(AppRoute.ControlGallery);` |
| `Services/Navigation/PageFactory.cs` | Nhận thêm `IBookService, ILoanService, IUserService`; `Create` trả `DataControlsGalleryViewModel` cho route `ControlGallery` |
| `App.xaml.cs` | Tạo `MockBookService/MockLoanService/MockUserService` truyền vào `PageFactory` |
| `App.xaml` | Nạp thêm `Resources/Styles/DataControls.xaml` |
| `Resources/DataTemplates.xaml` | Thêm DataTemplate cho `DataControlsGalleryViewModel` |

## 3. Cách mở trang thử nghiệm
Đăng nhập (demo) > ở Trang chủ (placeholder) > nút **"Thử nghiệm control dữ liệu"** (chỉ hiện khi `AppConfig.IsDemoMode = true`).
Có nút quay lại. Gõ vào ô lọc trên cùng để lọc theo tab đang mở (Sách, Lượt mượn, Người dùng).

## 4. Cấu trúc file mới
```
Controls/        BookCover.cs  BookCard.cs  StatusBadge.cs  StatCard.cs  Pager.cs  BlockTabs.cs
Data/Mock/       MockDataSeed.cs            (10 sách, 6 người dùng, 6 phiếu mượn - từ prototype)
Models/          Book  BookCoverStyle  StockStatus  Loan  LoanStatus  LibraryUser  AccountStatus  PagedResult
Services/Data/   IBookService  ILoanService  IUserService  Queries (BookQuery, LoanQuery, UserQuery, các *Summary)
                 MockBookService  MockLoanService  MockUserService
Helpers/         TextSearch.cs              (tìm không phân biệt dấu)
Resources/Styles/DataControls.xaml          (style StatusBadge, StatCard, BlockTabs, Pager, BookCard)
ViewModels/Testing/DataControlsGalleryViewModel.cs
Views/Testing/   DataControlsGalleryView.xaml(.cs)
docs/            PHASE4_BUILD_GUIDE.md
```
Không tạo lại control đã có: `EmptyState`, `FormField`, `UnderlineTabs`, `PasswordField` (Phase 3) được dùng lại; `BlockTabButton` (RadioButton, Phase 2) vẫn còn.

## 5. Cách dùng từng control (namespace `LIBERO.Controls`)
- **BookCover**: `<controls:BookCover Width="190" Height="260" CoverStyle="Algorithms" Title="..." Author="..." CornerRadius="8" />`.
  8 kiểu: Algorithms, Architecture, ArtificialIntelligence, Database, Economics, OperatingSystems, Networking, Culture; `Generic` là dự phòng
  (màu chọn theo tên sách). `CoverImagePath` (ảnh tải lên) có thì thay cho bìa thiết kế. Màu bìa cố định ở cả sáng/tối.
- **StatusBadge**: `Status="{Binding StockStatus}"` (nhận `StockStatus`, `LoanStatus`, `AccountStatus`) hoặc đặt tay `Kind="Warning" Text="..."`.
- **StatCard**: có icon `IconKind="swap" Tone="Info" Value="642" Label="Đang mượn"`; dạng KPI (bỏ `IconKind`) `Label Value Trend Tone`.
- **BlockTabs**: `<controls:BlockTabs SelectedIndex="{Binding Tab, Mode=TwoWay}"><ListBoxItem Content="..."/></controls:BlockTabs>`.
- **Pager**: `<controls:Pager CurrentPage="{Binding Page, Mode=TwoWay}" PageSize="{Binding PageSize, Mode=TwoWay}" TotalItems="{Binding Total}" />`.
  Tự ẩn khi `TotalItems = 0`; đổi `PageSize` thì về trang 1; `PageSizeOptions` mặc định 4/8/24; `ShowPageSize="False"` để ẩn ô chọn.
- **BookCard**: `<controls:BookCard Book="{Binding}" Command="..." CommandParameter="{Binding}" />` (rộng 190, là Button).
- **Trạng thái rỗng**: dùng `controls:EmptyState` (đã có từ Phase 3), xem trang thử nghiệm.

## 6. Mock data và dịch vụ
- `IBookService/ILoanService/IUserService` trả `PagedResult<T>` bất đồng bộ (mock có trễ ~150 ms); `BookQuery(Keyword, Category, Status, Page, PageSize)`.
  Tìm kiếm không phân biệt dấu và nhận ISBN gõ liền. Có sẵn `Get*SummaryAsync` cho thẻ thống kê của dashboard sau này.
- Mô hình giữ như prototype (đầu sách có Tổng/Khả dụng, chưa có BookCopy). `Book.StockStatus` theo BR-08 (> 3 sẵn sàng, 1 - 3 còn ít, 0 hết).
- Thay bằng API: viết lớp `*Service` mới gọi API, đổi 3 dòng `new Mock*Service()` trong `App.xaml.cs`; View/ViewModel không đổi.
- Dữ liệu phiếu mượn khớp thông báo mẫu (TX-2401 quá hạn 3 ngày phạt 15.000 ₫...).

## 7. Danh sách kiểm tra
- [ ] Trang thử nghiệm mở được, có nút quay lại; 9 bìa hiển thị đúng (8 kiểu + dự phòng), kể cả ảnh thu nhỏ 36 x 50.
- [ ] 9 badge đúng màu ở cả sáng và tối; 6 thẻ StatCard có số từ dịch vụ mock; 3 thẻ KPI.
- [ ] BlockTabs đổi tab Sách / Lượt mượn / Người dùng; bảng có tiêu đề đậm, căn giữa, badge trạng thái.
- [ ] Tab Sách: 4 thẻ mỗi trang, Pager 1 2 3, đổi 4/8/24 mỗi trang thì về trang 1; bấm thẻ sách hiện toast.
- [ ] Gõ "kinh te" vào ô lọc trên cùng: còn 1 sách; gõ chuỗi vô nghĩa: hiện trạng thái rỗng (mascot).
- [ ] Hồi quy Phase 3: đăng nhập, đăng ký, quên mật khẩu, đăng xuất, công tắc sáng/tối vẫn hoạt động.

## 8. Hạn chế
- BookCover vẽ bằng code nên không hiện ở trình thiết kế XAML trước khi chạy.
- Pager chưa có phím tắt bàn phím cho trang (dùng Tab + Enter).
- Chưa có kiểu bìa theo thể loại mới; sách thêm mới dùng `Generic`.
