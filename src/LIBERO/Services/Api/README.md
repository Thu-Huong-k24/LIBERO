# Services/Api — nền nối WPF với LIBERO.Api (FE-001)

Không phụ thuộc WPF (build được trong `tests/LogicHarness`). Mỗi lát cắt thêm `ApiXxxService` implement **đúng interface UI đang dùng**; ViewModel và View không đổi.

| Thành phần | Việc |
|---|---|
| `ApiOptions` (`Config/`) | `BaseUrl` và cờ `Api:Use*`, từ `libero.settings.json` cạnh tệp chạy (mẫu: `src/LIBERO/libero.settings.example.json`) hoặc biến môi trường `Api__UseAuth=true`. Mặc định mọi cờ tắt = mock. Giá trị sai báo lỗi ngay |
| `ApiClient` | `GetAsync/PostAsync/PutAsync/DeleteAsync` bằng DTO của Contracts. **Không ném ngoại lệ** cho lỗi HTTP/mạng, trả `ApiResult` mang `ApiFailure` |
| `BearerTokenHandler` + `ITokenStore` | Gắn Bearer ở mỗi request, chỉ tới đúng máy chủ API. Đăng nhập thành công thì `tokens.Set(jwt)` |
| `UiApiFailureHandler` | Xử lý lỗi chung (CLAUDE.md §5): 401 → báo, xóa token, đăng xuất; 403 `ACCOUNT_LOCKED` → báo rồi đăng xuất; 409 → toast theo `Code`; 400 → `FieldErrors` cho form |
| `ApiIds` | Id UI `string` ↔ Contracts `int`. Id sai → `ServiceResult.Fail`, không để thành 500 |
| `ServiceSelector` | Chọn mock/API theo cờ trong `App.xaml.cs`. Cờ bật mà chưa có adapter thì lỗi ngay lúc khởi động |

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

    // Phương thức trả danh sách thuần: lỗi đã được toast bởi UiApiFailureHandler, trả danh sách rỗng.
    public async Task<IReadOnlyList<Reservation>> GetAllReservationsAsync(ReservationQuery query, CancellationToken ct = default)
    {
        var result = await api.GetAsync<PagedResult<ReservationDto>>("api/reservations", ct);
        return result.IsSuccess ? result.Value!.Items.Select(Map).ToList() : [];
    }
}
```

Rồi trong `App.xaml.cs` đổi `api: null` của nhóm thành `() => new ApiReservationService(api)`.

- **Không** dùng `ConfigureAwait(false)` trong adapter: lỗi được xử lý trên luồng giao diện (toast, đăng xuất).
- `LIBERO.Models` và Contracts đều có `UserRole`: dùng alias (`using ContractRole = LIBERO.Contracts.Users.UserRole;`).
- Adapter phải có test ở `tests/LogicHarness`: ánh xạ DTO → model UI, id, từng loại lỗi (401, 403, 400 có `FieldErrors`, 409 theo `Code`, 500, mất mạng).
- Đăng nhập thất bại (401 `INVALID_CREDENTIALS`, 403 `ACCOUNT_LOCKED` khi chưa đăng nhập) **không** kích hoạt đăng xuất; form đăng nhập tự hiện `ServiceResult.Message`.
