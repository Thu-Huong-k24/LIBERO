# LIBERO - Giai đoạn 6: Sửa lỗi header bảng + giao diện Thủ thư

## 0. Trạng thái kiểm chứng (đọc trước)
- **Đã chạy thật:** (a) biên dịch phần logic (Models, Services, dữ liệu mock, ViewModel của Độc giả và Thủ thư) bằng .NET 8 SDK: **0 lỗi, 0 cảnh báo**;
  (b) chương trình kiểm thử chạy các dịch vụ mock: **60/60 kiểm tra đạt** (mục 7).
- **Chưa build/chạy được:** toàn bộ dự án WPF (XAML, control, cửa sổ). Môi trường của tôi không có Windows Desktop SDK và không tải được gói NuGet (MaterialDesignThemes, LiveCharts).
  Vì vậy: **chưa xác minh trực quan** việc sửa header bảng, giao diện các màn Thủ thư, theme sáng/tối, hoạt ảnh; đây là việc bạn cần chạy trên Visual Studio (mục 6).
- Không tuyên bố "build thành công" cho dự án WPF. Nếu build lỗi, gửi nguyên văn lỗi.
- Tôi **không thấy** được repo/branch `UI` (private); làm trên bản source bạn gửi (khớp byte-for-byte, trừ CRLF/BOM, với các gói Phase 1-5 tôi đã giao).

## A. Sửa lỗi header bảng
**Hiện tượng (ảnh lỗi):** nền nâu + gạch vàng của hàng tiêu đề chỉ phủ cột đầu ("Sách"); các cột còn lại nền sáng, chữ nhạt. Ở mọi bảng Phase 5.
**Chuẩn đối chiếu (prototype HTML):** `th { background: var(--p) (nâu đậm); color: var(--s); border-bottom: 3px solid var(--g) (vàng); font-weight: 700 }` áp cho **mọi** `th`, theme tối `#7A5238`. Khớp với chú thích thiết kế trong `Tables.xaml`.
**Nguyên nhân (suy luận từ ảnh + source, chưa tái hiện vì không chạy được WPF):**
1. `App.xaml` nạp `MaterialDesign3.Defaults` trước `Tables.xaml`; bộ này có sẵn một style **ngầm định** cho `DataGridColumnHeader` (nền trong suốt, chữ nhạt) khớp đúng hình dạng các cột 2-4 trong ảnh.
2. Ở Phase 5 tôi thêm `HeaderStyle="{StaticResource AppDataGridColumnHeaderLeft}"` **chỉ cho cột đầu** của các bảng (để căn trái). Cột đặt `HeaderStyle` tường minh nhận style LIBERO (nâu); các cột còn lại không nhận `DataGrid.ColumnHeaderStyle` mà rơi về style ngầm định của MaterialDesign.
**Cách sửa (một chỗ, dùng chung):** `Resources/Styles/Tables.xaml` thêm style ngầm định `<Style TargetType="DataGridColumnHeader" BasedOn="{StaticResource AppDataGridColumnHeader}" />` (nạp sau MaterialDesign nên thay thế style ngầm định của nó). Mọi tiêu đề cột, kể cả phần đệm bên phải khi các cột không lấp đầy, đều nhận nền nâu + gạch vàng ở cả hai theme (dùng `DynamicResource`). Không sửa từng bảng; thứ tự cột, căn lề, kích thước, viền, co giãn, cuộn và nền hàng dữ liệu giữ nguyên.
**Kiểm tra:** chỉ tĩnh (XAML hợp lệ, `StaticResource` tham chiếu đúng thứ tự). **Cần bạn xem trực quan**: mở Trang chủ Độc giả (bảng "Sách cần trả") và bất kỳ bảng nào để thấy header nâu liên tục hết chiều ngang, ở theme sáng và tối.

## B. Quyết định nghiệp vụ Phase 5 đã áp dụng
Xem `docs/BUSINESS_DECISIONS.md` (gia hạn theo SRS BR-03, điều kiện đặt giữ, hủy đặt giữ, đặt giữ trùng, đánh giá/nhận xét chưa làm). Đã kiểm bằng chương trình kiểm thử (mục 7).

## C. Phạm vi Giai đoạn 6: giao diện Thủ thư (dữ liệu mock)
Chỉ khi đăng nhập vai trò Thủ thư; Độc giả và Quản trị không đổi (Quản trị vẫn thấy trang placeholder).
| Màn hình | File chính | Nội dung (nguồn: prototype + SRS UC-10/11/13) |
|---|---|---|
| Tổng quan | `LibrarianDashboardView/ViewModel` | Lời chào + tóm tắt; 4 `StatCard`: lượt mượn hôm nay, lượt trả hôm nay, đơn giữ chờ xác nhận, sách quá hạn; thao tác nhanh; bảng đơn chờ xác nhận; bảng sách sắp hết kho (<= 3 bản) |
| Quầy mượn/trả | `DeskView` + 3 tab | **Mượn sách**: kiểm tra thẻ độc giả (BR-07), quét từng cuốn (tồn kho, hạn mức 5), giỏ mượn, xác nhận lập phiếu 14 ngày. **Trả sách**: quét mã, chọn phiếu (một mã có thể khớp nhiều phiếu vì chưa có BookCopy), tình trạng Tốt/Hỏng/Mất, phí (phạt quá hạn BR-05, đền bù BR-06), "Đã thu tiền mặt". **Đơn đặt giữ**: hàng đợi, Xác nhận / Từ chối (có hộp xác nhận) |
| Quản lý kho sách | `ManageBooksView/ViewModel` | 4 thẻ số liệu kho; lọc tên/ISBN/tác giả, thể loại, tình trạng (BR-08); bảng phân trang; Sửa; Thêm sách mới; **Xuất CSV** theo bộ lọc |
| Thêm/Sửa sách | `AddEditBookView/ViewModel` | Tra cứu ISBN (có sẵn thì điền thông tin và chỉ nhập thêm bản; chưa có thì nhập đầy đủ); thể loại chọn hoặc thêm mới ngay tại đây; ảnh bìa (chọn file JPG/PNG <= 5 MB); vị trí tầng/kệ; số bản nhập; kiểm tra từng ô; Sửa + nhập thêm bản |
Điều hướng: Tổng quan -> Quầy (nút Mượn/Trả, tab Đơn giữ) / Quản lý kho -> Thêm/Sửa sách; sidebar đã có sẵn từ Phase 2. Sách mới thêm xuất hiện ngay ở Tra cứu của Độc giả (cùng dịch vụ).
Dịch vụ mock mở rộng: `ILoanService` (điều kiện mượn, lập phiếu, tìm phiếu, trả sách), `IReservationService` (hàng đợi, xác nhận, từ chối), `IBookService` (thêm, sửa, nhập bản, tra cứu mã, sắp hết kho), `IBookExportService`, `IFileDialogService` (hộp thoại chọn/lưu file).
Quy tắc phí dùng chung `LoanPolicy.LateFine/Compensation` (một nơi, không lặp công thức).

## D. Điểm còn thiếu thông tin / chưa làm (không tự đoán)
1. **Tồn kho khi trả sách Hỏng/Mất:** SRS không quy định; hiện không cộng vào khả dụng (xem BUSINESS_DECISIONS).
2. **BookCopy / mã vạch từng bản, tình trạng từng bản:** chưa mô hình hóa; "mã vạch" hiện là ISBN hoặc mã sách. Biểu mẫu Thêm sách chưa có "tình trạng", "mã vạch bắt đầu" như prototype.
3. **Import Excel:** cần thư viện đọc Excel (không thêm NuGet theo quy định); chỉ có Xuất CSV. Prototype có cả Import.
4. **Giao sách đặt giữ thành phiếu mượn:** SRS/prototype chưa mô tả; độc giả đến nhận được lập phiếu ở tab Mượn sách.
5. **Thu tiền phạt nợ tại quầy (thanh toán khoản nợ đã ghi nhận):** chưa có thao tác riêng (ngoài ô "Đã thu tiền mặt" lúc trả sách); chưa có màn hình.
6. In phiếu mượn/trả, chi tiết sách cho Thủ thư, Báo cáo (Giai đoạn 8), đánh giá/nhận xét sách: chưa làm.
7. Thẻ "Hỏng/Mất" ở màn quản lý kho (prototype) bỏ vì không có dữ liệu thật.

## E. File đã sửa / tạo
Xem `FILES.txt` trong gói delta. Tóm tắt lý do:
- **Sửa lỗi bảng:** `Resources/Styles/Tables.xaml`.
- **Quyết định Phase 5 / dữ liệu:** `Models/Loan.cs`, `Models/LoanPolicy.cs`, `Models/Book.cs`, `Models/Reservation.cs`, `Data/Mock/MockDataSeed.cs`, `Services/Data/*` (hợp đồng + mock), `ViewModels/Reader/LoanRowViewModel.cs`, `ReservationRowViewModel.cs`, `BookDetailViewModel.cs` (thay đổi nhỏ để dùng chung), `Controls/StatusBadge.cs` (thêm trạng thái "Đã từ chối").
- **Giao diện Thủ thư (mới):** `ViewModels/Librarian/*`, `Views/Librarian/*`, `Services/Dialogs/IFileDialogService.cs` + `FileDialogService.cs`, `Services/Data/IBookExportService.cs` + `CsvBookExportService.cs`, `Models/ReturnCondition.cs`, `BorrowEligibility.cs`, `BookDraft.cs`.
- **Nối route theo vai trò:** `Services/Navigation/PageFactory.cs`, `Resources/DataTemplates.xaml`, `App.xaml.cs`, `Resources/Styles/ReaderPages.xaml` (ô sách không liên kết).

## F. Build, chạy và kiểm tra trên Windows / Visual Studio
1. `git status` trên branch `UI`; commit hoặc stash thay đổi dở.
2. Giải nén gói đè lên workspace (`src/LIBERO` trong gói = thư mục dự án có `LIBERO.csproj`). Không thêm package.
3. Mở solution bằng Visual Studio 2022, **Rebuild Solution** (net8.0-windows). Nếu lỗi, gửi nguyên văn.
4. F5. Đăng nhập (demo): chọn vai trò **Độc giả** để kiểm hồi quy Phase 5; chọn **Thủ thư** để kiểm Phase 6.
5. Danh sách kiểm tra:
   - [ ] **Header bảng** nâu liên tục hết chiều ngang ở mọi bảng, sáng và tối (kể cả bảng "Người dùng" ở trang thử nghiệm Phase 4).
   - [ ] Độc giả: Trang chủ, Tra cứu (lọc, lưới/bảng, phân trang, ô tìm kiếm đồng bộ), Chi tiết (Đặt giữ, Yêu thích), Đã đặt giữ (Hủy), Đang mượn (Gia hạn bị khóa kèm lý do vì có sách quá hạn).
   - [ ] Thủ thư > Tổng quan: số liệu 0 / 0 / 1 / 3 (mượn, trả hôm nay, đơn chờ, sách quá hạn); bảng đơn chờ có RS-1031; sách sắp hết kho (Clean Architecture, AI, Operating System...).
   - [ ] Quầy > Mượn: mã `22520117` hợp lệ; `22520001` báo có sách quá hạn; `21520345` báo bị khóa; quét `9780262046305` rồi Xác nhận mượn; Tổng quan đổi "Lượt mượn hôm nay".
   - [ ] Quầy > Trả: quét `9780262046305` ra 2 phiếu, chọn phiếu; trả `B002` ở tình trạng Hỏng hiện tổng 415.000 ₫ và hộp xác nhận.
   - [ ] Sau khi trả hết sách quá hạn của Lê Minh Anh và thu nợ: đăng nhập Độc giả, "Gia hạn" mở khóa (không cần sửa dữ liệu mẫu).
   - [ ] Quầy > Đơn đặt giữ: Xác nhận / Từ chối; đơn Độc giả vừa đặt xuất hiện ở đầu hàng đợi.
   - [ ] Quản lý kho: lọc, phân trang, Sửa, Thêm sách (tra cứu ISBN `9780262046305` điền sẵn; ISBN mới nhập đầy đủ), Xuất CSV mở được bằng Excel.
   - [ ] Hồi quy: đăng nhập/đăng ký/quên mật khẩu/đăng xuất/đổi theme; trang thử nghiệm Phase 4.

## G. Kết quả kiểm tra thực tế
- **Đã chạy:** biên dịch logic (.NET 8.0.133): 0 lỗi, 0 cảnh báo. Kiểm thử logic: 60/60 đạt, gồm: khóa gia hạn kèm lý do; đặt giữ không bị chặn bởi tiền phạt tạm tính nhưng bị chặn bởi nợ đã ghi nhận; hủy đơn Chờ/Đã xác nhận, không hủy đơn hết hạn/đã hủy; chặn đặt trùng; điều kiện mượn BR-07; lập phiếu (tồn kho, hạn 14 ngày, hạn mức 5); trả sách và phí (415.000 ₫ cho sách hỏng quá hạn 3 ngày); gia hạn thành công sau khi xử lý quá hạn và nợ; hàng đợi đặt giữ; thêm/sửa/nhập bản, trùng ISBN; xuất CSV.
  Lưu ý: bước "thu nợ" trong kiểm thử được mô phỏng bằng cách đặt `IsFinePaid = true` (chưa có thao tác thanh toán nợ trong ứng dụng).
- **Tĩnh:** 53 file XAML hợp lệ; không thiếu resource, namespace, kiểu, icon; `x:Class` khớp code-behind; 140 file C# qua kiểm tra cú pháp.
- **Chưa thể kiểm:** build WPF, chạy ứng dụng, hiển thị và hoạt ảnh, theme sáng/tối, hộp thoại chọn file, hồi quy trực quan Phase 1-5 (lý do ở mục 0).
