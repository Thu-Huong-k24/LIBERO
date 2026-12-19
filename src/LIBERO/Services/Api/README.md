# Services/Api — nền nối WPF với LIBERO.Api (FE-001)

Không phụ thuộc WPF (build được trong `tests/LogicHarness`). Mỗi lát cắt thêm `ApiXxxService` implement **đúng interface UI đang dùng**; ViewModel và View không đổi.

| Thành phần | Việc |
|---|---|
| `ApiOptions` (`Config/`) | `BaseUrl` và cờ `Api:Use*`, từ `libero.settings.json` cạnh tệp chạy (mẫu: `src/LIBERO/libero.settings.example.json`) hoặc biến môi trường `Api__UseAuth=true`. Mặc định mọi cờ tắt = mock. Giá trị sai báo lỗi ngay |
| `ApiClient` | `GetAsync/PostAsync/PutAsync/DeleteAsync` bằng DTO của Contracts. **Không ném ngoại lệ** cho lỗi HTTP/mạng, trả `ApiResult` mang `ApiFailure` |
| `BearerTokenHandler` + `ITokenStore` | Gắn Bearer ở mỗi request, chỉ tới đúng máy chủ API. Đăng nhập thành công thì `tokens.Set(jwt)` |
| `UiApiFailureHandler` | Xử lý lỗi chung (CLAUDE.md §5): 401 → báo, xóa token, đăng xuất; 403 `ACCOUNT_LOCKED` → báo rồi đăng xuất; 409 → toast theo `Code`; 400 → `FieldErrors` cho form |
| `ApiIds` | Id UI `string` ↔ Contracts `int`. Id sai → `ServiceResult.Fail`, không để thành 500 |
| `SessionTokenBinding` | Xóa token mỗi khi phiên chuyển sang chưa đăng nhập (đăng xuất chủ động hoặc sau 401/403), để không gửi JWT cũ. Adapter đăng nhập ghi token **trước** khi bắt đầu phiên |
| `ServiceSelector` | Chọn mock/API theo cờ trong `App.xaml.cs`. Cờ bật mà chưa có adapter thì lỗi ngay lúc khởi động |

## Dùng chung giữa các adapter và ViewModel

- `ApiPaging.FetchAllAsync`: tải hết mọi trang của một endpoint phân trang (loại trùng theo id, quá 50 trang thì báo lỗi). Dùng cho phiếu, phạt, đặt giữ, yêu thích; adapter mới đừng tự viết lại vòng lặp.
- `Services/Time/IClock`: "bây giờ" của giao diện. `App.xaml.cs` dùng `SystemClock` khi có bất kỳ cờ `Api:Use*` nào bật, `MockClock` (`MockDataSeed.Now`) khi toàn mock. ViewModel nhận `IClock?` (mặc định mock) thay vì đọc `MockDataSeed.Now`. Giới hạn: bật API cho một nhóm mà nhóm khác vẫn mock thì dữ liệu mock (hạn trả tháng 10/2026) được so với giờ thật.
- `Loan.OverdueDaysFromServer`: phiếu chưa trả từ API mang số ngày trễ và phạt tạm tính (`Fine`) do máy chủ tính theo ngày lịch Việt Nam; quầy trả dùng hai số này, chỉ tự tính khi chạy mock (CLAUDE.md §2: công thức nghiệp vụ một nguồn).
- `ViewModels/Pages/PagedPageViewModelBase` (phân trang) và `BookFilterPageViewModelBase` (bộ lọc sách): lớp cha cho màn danh sách.

## Viết một adapter

Đoạn dưới chỉ để minh họa (rút gọn, `Map` tự viết, chưa phải mã chạy được); chữ ký phải khớp interface thật ở `Services/Data/`.

```csharp
public sealed class ApiReservationService(ApiClient api) : IReservationService
{
    // userId có trong interface UI nhưng API lấy danh tính từ JWT (NFR-06): adapter bỏ qua tham số này.
    public async Task<ServiceResult<Reservation>> ReserveAsync(string userId, string bookId, CancellationToken ct = default)
    {
        if (!ApiIds.TryToApi(bookId, out var id)) return ServiceResult<Reservation>.Fail("Mã sách không hợp lệ.");
        var result = await api.PostAsync<ReservationDto>("api/reservations", new CreateReservationRequest { BookId = id }, ct);
        return result.IsSuccess
            ? ServiceResult<Reservation>.Ok(Map(result.Value!))                 // DTO của Contracts → model UI
            : result.Failure!.ToServiceResult<Reservation>();                  // mang Message, ErrorCode, FieldErrors
    }

    // Phương thức ĐỌC cũng trả ServiceResult<T>: lỗi (mất mạng, 500, 403…) là Fail, KHÔNG trả danh sách rỗng,
    // để trang phân biệt "không có dữ liệu" với "không tải được" và hiện trạng thái lỗi kèm nút Thử lại.
    public async Task<ServiceResult<IReadOnlyList<Reservation>>> GetAllReservationsAsync(ReservationQuery query, CancellationToken ct = default)
    {
        var result = await api.GetAsync<PagedResult<ReservationDto>>("api/reservations", ct);
        return result.IsSuccess
            ? ServiceResult<IReadOnlyList<Reservation>>.Ok(result.Value!.Items.Select(Map).ToList())
            : result.Failure!.ToServiceResult<IReadOnlyList<Reservation>>();
    }
}
```

Rồi trong `App.xaml.cs` đổi `api: null` của nhóm thành `() => new ApiReservationService(api)`.

- **Phương thức đọc** (`Get…`, `Find…`, `Is…`) trả `ServiceResult<T>`. Không tìm thấy là **thành công với `Value = null`** (`ServiceResult<Book?>`), khác với lỗi tải (`Success = false`, mang `Message`/`ErrorCode`). Trang kế thừa `AsyncPageViewModelBase` dùng `(await svc.GetXAsync(...)).ValueOrThrow()` trong `LoadCoreAsync`: lỗi vào trạng thái lỗi của trang (thông báo của dịch vụ hiện nguyên văn, có Thử lại). **Lệnh** (nút bấm) và hộp thoại không được dùng `ValueOrThrow` (lệnh ném lại trên luồng UI): kiểm `Success` và báo toast/ghi chú.
- **Không** dùng `ConfigureAwait(false)` trong adapter: lỗi được xử lý trên luồng giao diện (toast, đăng xuất).
- `LIBERO.Models` và Contracts đều có `UserRole`: dùng alias (`using ContractRole = LIBERO.Contracts.Users.UserRole;`).
- Adapter phải có test ở `tests/LogicHarness`: ánh xạ DTO → model UI, id, từng loại lỗi (401, 403, 400 có `FieldErrors`, 409 theo `Code`, 500, mất mạng).
- Đăng nhập thất bại (401 `INVALID_CREDENTIALS`, 403 `ACCOUNT_LOCKED` khi chưa đăng nhập) **không** kích hoạt đăng xuất; form đăng nhập tự hiện `ServiceResult.Message`.

## Chạy tay với API thật: tổ hợp cờ

Mỗi nhóm dịch vụ bật riêng bằng cờ `Api:Use*`; nhóm nào tắt vẫn là mock với dữ liệu và **id riêng của mock**. Id từ API là số (ví dụ `"7"`), nên màn dùng một nhóm đã nối API cùng một nhóm còn mock có thể trống hoặc không khớp. Chỉ bật những cờ đã có `ApiXxxService` (cờ bật mà chưa có adapter thì ứng dụng báo lỗi ngay lúc khởi động).

| Muốn thử | Bật | Ghi chú |
|---|---|---|
| Đăng nhập, đăng ký & quên mật khẩu (`FE-101`, `BE-104`, `BE-110`) | `UseAuth` | Chạy API với PostgreSQL và có tài khoản (`database/dev-seed`, mật khẩu demo `12345678`, hoặc Admin bootstrap, xem `src/LIBERO.Api/README.md`). Đăng nhập gọi `POST /auth/login` rồi `GET /me` nên tên và email hiển thị là của tài khoản thật; `/me` lỗi thì đăng nhập thất bại. Đăng ký (`POST /auth/register`) trả mã thẻ `UserCode` do máy chủ cấp; quên mật khẩu 3 bước (`POST /auth/forgot-password`, `POST /auth/verify-otp`, `POST /auth/reset-password`) gửi OTP qua outbox/SMTP. Khi bật bất kỳ cờ API nào, màn Đăng nhập tự đọc giờ mở cửa từ `GET /public/opening-hours` (lỗi mạng giữ mặc định BR-37) |
| Chuông thông báo (`BE-111`) | `UseNotifications` | Ngăn thông báo tải danh sách và tổng số chưa đọc (`GET /api/notifications`), lọc Tất cả / Chưa đọc, đánh dấu đã đọc khi mở (`PUT /api/notifications/{id}/read`) và nút "Đọc tất cả" (`PUT /api/notifications/read-all`), điều hướng tới đúng màn/tab theo `TargetScreen`/`TargetTab` |
| Hồ sơ và đổi mật khẩu của chính mình | `UseAuth` + `UseUsers` | Màn Tài khoản (độc giả) và hộp thoại hồ sơ (thủ thư/admin) chạy qua `GET/PUT /me`, `PUT /me/password`. Dòng "Mã người dùng" hiện mã thẻ do máy chủ cấp (`UserCode`, ví dụ 22520007), kèm dòng CCCD/Thẻ SV nếu có |
| Màn Quản lý người dùng của Admin (FE-105) | `UseAuth` + `UseUsers` (đăng nhập bằng Admin) | Danh sách/lọc/tìm, tạo, sửa (kể cả đổi vai trò) và khóa/mở khóa gọi API thật. Chặn tự khóa và tự đổi vai trò, chặn đổi vai trò Độc giả còn mượn/đặt giữ/nợ phạt hiện lỗi của server trong hộp thoại. Số điện thoại không được lưu (hợp đồng chưa có trường này). Cột "Mã" hiện mã thẻ (`UserCode`), có thêm cột CCCD/Thẻ SV; id số của API chỉ dùng nội bộ để gọi sửa/khóa |
| Đăng nhập rồi tra cứu, chi tiết, đánh giá & thêm/sửa sách (mốc M1 + FE-203 + BE-207 + BE-208 + BE-210) | `UseAuth` + `UseCatalog` (hoặc `UseBooks`) | Tìm kiếm, lọc thể loại, chi tiết (`GET /books/{id}` kèm `IsWishlisted`, `CanReview`), yêu thích (`ApiFavoriteService` qua `GET/POST/DELETE /api/wishlist`), đánh giá sách (`ApiReviewService` qua `GET/POST /api/books/{id}/reviews`), tra cứu ISBN/Barcode (`GET /books/lookup`), thêm sách (`POST /books`), sửa sách / nhập thêm bản sao (`PUT /books/{id}`), tải ảnh bìa (`POST /books/{id}/cover`, JPG/PNG/WEBP ≤ 5 MB), thống kê kho (`GET /books/inventory/stats`), sách sắp hết kho và sách mới nhập (`GET /dashboard`) gọi API thật. Hộp thoại Quản lý bản sao lẻ khóa/ẩn thao tác sửa tình trạng và vị trí khi bật `UseCatalog`/`UseBooks` (chưa có route hợp đồng) |
| Màn Mượn, Trả, Gia hạn & Thu phạt (`FE-302` + `FE-501` phần thu phạt) | `UseAuth` + `UseCatalog` + `UseLoans` | Quầy Mượn (`GET /readers/{code}/eligibility`, `GET /books/lookup?barcode=`, `POST /loans`), Thu nợ phạt tại quầy (`CollectFinesAsync` qua `GET /api/fines?userCode=…&status=Unpaid` + `PUT /api/fines/{id}/collect` từng khoản; khoản đã được thu ở quầy khác (409) thì bỏ qua; lỗi giữa chừng thì thông báo nêu số tiền đã thu, bấm thu lại để thu phần còn lại), quầy Trả (`GET /loans/by-barcode/{barcode}`, `POST /loans/{id}/return`), phiếu & phạt của độc giả (`GET /loans/mine`, `GET /fines/mine`), Gia hạn (`POST /loans/{id}/renew`) và tổng quan thủ thư (`GetSummaryAsync` qua `GET /dashboard`) gọi API thật. Màn "Sách của tôi" (`MyLoans`) cần server đã có BE-304 (`#36`, `#38`). `Loan.Id` trên UI là id số của API, mã TX-xxxx chỉ có trong thông báo/DTO |
| Màn Báo cáo thống kê & 3 Dashboard (`BE-307`) | `UseAuth` + `UseReports` (+ `UseCatalog` + `UseLoans` + `UseReservations`) | Màn Báo cáo (`GET /reports/summary?range=...`) và Tổng quan Admin (`GET /dashboard` kèm 3 đếm vai trò qua `GET /admin/users`) dùng `ApiReportService` khi bật `Api:UseReports`. Trang chủ Độc giả (`GetFeaturedBooksAsync`) và Tổng quan Thủ thư (`GetSummaryAsync`, `GetLowStockBooksAsync`) dùng số liệu thật từ `GET /dashboard` khi bật `UseCatalog`/`UseLoans` |
| Màn Cấu hình hệ thống của Admin (BE-106, BE-107, BE-108) | `UseAuth` + `UseConfig` (đăng nhập bằng Admin) | Tab Tham số nghiệp vụ và Email SMTP đọc `GET /admin/config`, lưu `PUT /admin/config`; "Gửi email thử" gọi `POST /admin/config/smtp-test`. App Password không bao giờ được trả về: đã đặt thì ô hiện `********`, để nguyên khi lưu là giữ mật khẩu cũ, xóa trắng ô rồi lưu gửi `ClearAppPassword = true` để xóa trong DB (`v2.2.0`). Email thử luôn gửi tới email của Admin đang đăng nhập bằng cấu hình **đã lưu** (D-15), ô "Gửi thử tới" bị bỏ qua. Lỗi 400 hiện thông báo của trường đầu tiên; 502 `SMTP_TEST_FAILED` hiện lý do của máy chủ. Tab Audit log đọc `GET /admin/audit-logs` (`ApiAuditLogService`, cùng cờ `UseConfig`): máy chủ chỉ phân trang (D-16), nên khi đặt bộ lọc từ khóa/nhóm/kết quả adapter tải hết (tối đa 5.000 dòng) rồi lọc phía máy khách; nhóm và thành công/thất bại suy ra từ loại đối tượng và tên hành động; chi tiết JSON hiện dạng "trường: cũ → mới" |

Biến môi trường tương đương: `Api__UseAuth=true`, `Api__UseCatalog=true`, `Api__BaseUrl=http://localhost:5080`.
