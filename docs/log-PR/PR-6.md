# PR-6 — [BE-003/BE-005/FE-001] Hook kiểm tài khoản mỗi request (trạng thái + vai trò), test harness API, nền tích hợp WPF

Nhánh: `feat/BE-003-005-FE-001-auth-harness` → `master`

Phụ thuộc: BE-002 (PR-5, đã merge, nhánh rẽ từ `9fded92` = `master`). Lúc viết log chưa có commit nào trên nhánh, toàn bộ thay đổi đang nằm trong working tree.

Căn cứ: D-27, D-A3, D-A4, BR-28, BR-29, BR-32, BR-34, BR-38, BR-39, BR-41, BR-42, NFR-06; CLAUDE.md §1 (nối UI) và §5 (xử lý lỗi dùng chung ở WPF); backlog `docs/BACKEND_PRODUCT_BACKLOG.md` dòng BE-003 / BE-005 / FE-001.

## Đã làm

### BE-003 phần 2: hook kiểm tài khoản (`src/LIBERO.Api/Auth/`)
- `AccountStatusGuard.cs`: hook `OnTokenValidated` đọc `users.status` và `users.role` qua `IAccountStatusReader` cho **mọi** request mang token hợp lệ, một truy vấn khóa chính, không cache. Khóa tài khoản có hiệu lực ở request kế tiếp (BR-28).

| Tình huống | Kết quả |
|---|---|
| `Locked` | 403 `ACCOUNT_LOCKED` (thông báo tiếng Việt theo BR-29), xét **trước** vai trò |
| Tài khoản không còn | 401 |
| Claim `role` ≠ `users.role` (nâng hay hạ quyền đều vậy, kể cả role ngoài enum) | 401, không có mã lỗi riêng; client đăng nhập lại để nhận token đúng vai trò (BR-34) |
| Lỗi khi đọc DB | 500, đóng (không cho qua khi không kiểm chứng được), không lộ chi tiết |
| `[AllowAnonymous]`, token sai chữ ký/hết hạn | Không bị ảnh hưởng và không chạm DB |

- `IAccountStatusReader.GetAccountAsync` trả `AccountState(Status, Role)?`; `DbAccountStatusReader` là bản dùng DB (`AsNoTracking`, `Select` hai cột). Đăng ký bằng `TryAddScoped` trong `AuthExtensions.cs` nên test thay được.
- Quyết định kiểm vai trò trong hook (thay vì rút ngắn thời hạn token) do chủ dự án chọn ngày 04/12/2026; đã ghi vào D-27 trong `ARCHITECTURE_DECISIONS.md`. Không đổi Contracts.

### BE-005 phần 1: test harness (`tests/LIBERO.Api.Tests/Infrastructure/`)
- `PostgresApiFactory`: host API đầy đủ nối PostgreSQL thật (Testcontainers), hook D-27 đọc DB thật.
- `FakeAccountStatusReader`: thay reader cho test không cần DB. Mặc định mọi tài khoản `Active` và có vai trò đúng như trong token; `Set` (khóa/xóa), `SetRole` (Admin đổi vai trò), `FailWith` (DB lỗi), `Calls` (đếm truy vấn). `ApiFactory` đã dùng nó.
- `HttpClient.AsRole(role, userId)` / `Anonymous()`: token thật theo vai trò và người dùng.
- `Concurrent.RunTogetherAsync` / `SendTogetherAsync`: cho nhiều hành động chạy chồng nhau thật (cổng mở một lần), dùng cho test tranh chấp ở các story sau.
- Mẫu test đồng thời ghi ở `src/LIBERO.Api/README.md`, mục "Test harness (BE-005)".

### FE-001: nền tích hợp WPF (`src/LIBERO/`)
- `Services/Api/ApiClient.cs` (+ `ApiClientFactory`): trả `ApiResult`/`ApiResult<T>` mang `ApiFailure`, không ném exception cho lỗi HTTP hay mất mạng. Riêng người dùng hủy thì ném `OperationCanceledException`.
- `ApiFailure.cs` phân loại: `Unauthorized`, `AccountLocked`, `Forbidden`, `Validation` (kèm `FieldErrors`), `NotFound`, `Conflict` (kèm `Code`), `Server`, `Network`, `Unexpected`.
- `BearerTokenHandler` chỉ gắn token cho đúng host API. `ITokenStore` + `InMemoryTokenStore` giữ token.
- `IApiFailureHandler` + `UiApiFailureHandler` theo CLAUDE.md §5: 401 về đăng nhập; 403 `ACCOUNT_LOCKED` thông báo rồi đăng xuất; 400 để `FieldErrors` cạnh ô nhập; 409 hiện toast theo `Code`.
- `ApiIds` (đổi id `int` ↔ `string`, có kiểm hợp lệ), `ServiceSelector.Pick` (chọn mock hay API theo cờ; **cờ bật mà chưa có adapter thì lỗi ngay lúc khởi động**, không âm thầm quay về mock).
- `Config/ApiOptions.cs`: đọc `libero.settings.json` (mục `Api`) và biến môi trường `Api__<Khóa>` (biến môi trường thắng). Gồm `BaseUrl`, `TimeoutSeconds` (1–600) và cờ `UseAuth`, `UseCatalog`, `UseBooks`, `UseReservations`, `UseLoans`, `UseUsers`, `UseConfig`. Giá trị sai thì lỗi rõ ngay khi khởi động. Có `libero.settings.example.json`; `.gitignore` thêm `libero.settings.json`.
- `Models/ServiceResult.cs` thêm `ErrorCode`, `FieldErrors` (không đổi chữ ký cũ).
- `App.xaml.cs` dựng client và chọn service theo cờ. `ShellViewModel.OnSessionChanged`: phiên bị hủy từ ngoài (vd. 401 từ API) khi đang đăng nhập thì đóng thông báo, đóng menu, về màn đăng nhập và reset form.
- `LIBERO.csproj` tham chiếu `LIBERO.Contracts`; `src/LIBERO/Services/Api/README.md` hướng dẫn viết `ApiXxxService` (đoạn mã trong đó chỉ để minh họa).

## Test
Có 37 test mới ở API và 116 check mới ở client.

- `AccountStatusGuardTests` (20 ca, fake reader, không cần DB):
  - D-27/BR-28: tài khoản Active qua; Locked → 403 `ACCOUNT_LOCKED` + thông báo tiếng Việt, kiểm trên từng endpoint theo vai trò (kể cả sai vai trò, khóa được báo trước); token phát trước khi khóa bị chặn ngay rồi qua lại sau khi mở khóa; tài khoản bị xóa → 401 không mã; Locked vẫn vào được endpoint công khai và `/health`; đúng một truy vấn mỗi request; token không hợp lệ không chạm DB; DB lỗi → 500 và không lộ chuỗi kết nối.
  - BR-34 (mới 8 ca): đổi vai trò sau khi phát token → token cũ 401 (Admin→Reader, Admin→Librarian, Librarian→Reader, và cả nâng quyền Reader→Librarian/Admin) trên endpoint ai cũng vào được; token mới đúng vai trò được nhận; Locked + lệch vai trò báo 403 chứ không phải 401; endpoint công khai không bị ảnh hưởng.
- `AccountStatusIntegrationTests` (9 ca, PostgreSQL thật qua host đầy đủ): user Active/Locked/không tồn tại; khóa rồi mở khóa trong DB có hiệu lực ở request kế tiếp với cùng một token; sai vai trò vẫn 403 không mã `ACCOUNT_LOCKED`; 24 request đồng thời đều thành công, không cạn connection pool; BR-34: đổi `users.role` trong DB thì token cũ 401 và token mới đúng vai trò dùng được (403 ở endpoint Admin); token ký đúng khóa nhưng khai Admin cho độc giả thật → 401.
- `HarnessTests` (8 ca): các hành động của `Concurrent` thật sự chồng nhau, kết quả đúng thứ tự, một hành động lỗi thì các hành động khác vẫn xong rồi mới ném lại, yêu cầu tối thiểu hai hành động; `AsRole`/`Anonymous` gắn và gỡ token đúng.
- `tests/LIBERO.LogicTests/ApiFoundationTests.cs` (116 check, chạy qua `LogicHarness`): `ApiOptions` (mặc định, JSON, biến môi trường thắng, giá trị sai), ánh xạ từng loại lỗi của `ApiClient`, chỉ gắn token đúng host, `UiApiFailureHandler` theo §5, `ApiIds`, `ServiceSelector`, `ServiceResult` mang `ErrorCode`/`FieldErrors`, `ApiResult` → `ServiceResult`.

Test cũ sửa kỳ vọng: `JwtAuthTests.BE_003_BR_32_TokenWithUnknownRole_IsForbidden_OnEveryRolePolicy` đổi tên thành `BE_003_BR_32_BR_34_TokenWithUnknownRole_IsRejected_OnEveryRolePolicy` và kỳ vọng **403 → 401**. Lý do: token ký đúng nhưng mang role ngoài enum trước đây bị policy chặn bằng 403; giờ hook BR-34 chặn sớm hơn bằng 401 vì role không khớp tài khoản. Vẫn không bao giờ 200, nên chặt hơn chứ không yếu đi. Người review nên xem riêng thay đổi này.

| Lệnh | Kết quả |
|---|---|
| `dotnet test tests/LIBERO.Api.Tests -c Release -warnaserror` | 382 pass / 0 fail (trước PR: 345) |
| `dotnet run --project tests/LogicHarness -c Release` | 557 pass / 0 fail (trước PR: 441). Chạy lần cuối **trước** thay đổi BR-34, phần BR-34 chỉ ở API nên không ảnh hưởng nhưng chưa chạy lại |
| `dotnet build` `src/LIBERO.Contracts`, `src/LIBERO.Api` (Release, `-warnaserror`) | 0 warning, 0 error (`src/LIBERO.Api` chạy lại sau thay đổi BR-34) |
| `dotnet build src/LIBERO -c Release`, `LIBERO.sln` | 0 warning, 0 error (chạy trước thay đổi BR-34, thay đổi này không chạm WPF) |

Kiểm chứng ngược (phá có chủ ý, test đều đỏ, đã khôi phục):
- bỏ đăng ký hook → 12 test D-27 fail;
- bỏ sắp xếp trong helper khóa hàng → `40P01: deadlock detected`;
- bỏ kiểm host trong `BearerTokenHandler`/`IsSignedIn` → 5 check client fail;
- BR-34 viết test trước: 8 test mới fail khi hook chưa so vai trò, pass sau khi thêm `RoleMatches`.

Khởi động thử exe WPF thật: cấu hình mặc định (mock) chạy ổn định 7 giây; `Api__UseAuth=true` chết ngay với thông báo "Cờ Api:UseAuth đang bật nhưng nhóm 'Auth' chưa có ApiXxxService. Tắt cờ để dùng mock." đúng thiết kế.

## Nối UI
Chỉ có nền (FE-001), **chưa có `ApiXxxService` nào** nên chưa nhóm nào bật được cờ API. Chưa chạy tay luồng nào trên WPF; mới chạy thử khởi động exe như trên. Hook BE-003 không có màn hình riêng, UI chỉ tiêu thụ 401/403 qua `UiApiFailureHandler`.

## Chưa kiểm chứng / chưa làm
- CI: nhánh chưa có kết quả CI. Job `backend` cần Docker (Testcontainers).
- Giao diện WPF: `LogicHarness` không kiểm XAML. Đường "phiên bị hủy từ ngoài → về đăng nhập" trong `ShellViewModel` chưa được chạy bằng màn hình thật; test chỉ phủ `ServiceResult`, `UiApiFailureHandler` và `ApiClient`.
- Chưa có endpoint đăng nhập thật (BE-101…), nên chưa chạy được vòng "phát token → dùng token → Admin đổi vai trò → 401" trên API đang chạy; mới kiểm bằng token phát từ `JwtTokenService` trong test.
- Chưa có chính sách làm mới token. Sau khi bị 401 vì đổi vai trò, người dùng phải đăng nhập lại; refresh token chưa nằm trong phạm vi.
- BE-005 mới có phần hạ tầng. Test đồng thời cho đặt giữ/mượn/trả (BE-311) làm sau khi có nghiệp vụ.

## Lưu ý cho review
1. **Chi phí mỗi request:** hook thêm một truy vấn khóa chính (`status`, `role`) cho mọi request đã xác thực. Với ~700 người dùng chấp nhận được (D-27); nếu cần cache sau này, phải bảo đảm khóa/đổi vai trò vẫn hiệu lực ngay (BR-28).
2. **401 khi lệch vai trò không kèm mã lỗi.** Phía WPF `UiApiFailureHandler` xử lý như phiên hết hạn (về đăng nhập). Nếu muốn thông báo riêng ("Quyền của bạn đã thay đổi") thì phải thêm mã vào `ApiErrorCodes` (đổi Contracts, cần changelog và tăng version).
3. **Giả định về `Api__UseX`:** cờ bật khi chưa có adapter cố ý làm app dừng lúc khởi động thay vì quay về mock.
4. **Đổi interface `IAccountStatusReader`** (`GetStatusAsync` → `GetAccountAsync`, trả `AccountState`). Chưa có chỗ gọi nào khác ngoài hook và `ApiFactory`, nhưng nếu nhánh khác dùng interface cũ sẽ lỗi biên dịch khi gộp.
5. **Không thuộc PR này:** `.env.example` ở thư mục gốc là của người dùng và đang chưa theo dõi (untracked); đừng stage nhầm.

Contracts, `database/scripts/0001_init_schema.sql` và migration không đổi. `CONTRACT_MAPPING.md` không đổi (chưa có endpoint nào được triển khai). Tài liệu đổi: `ARCHITECTURE_DECISIONS.md` (D-27), `src/LIBERO.Api/README.md`, `tests/LogicHarness/README.md`, `src/LIBERO/Services/Api/README.md` (mới).
