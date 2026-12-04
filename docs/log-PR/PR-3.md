# PR-3 — [BE-004] Middleware lỗi → ApiError, [BE-003 phần 1] JWT HS256 và policy theo vai trò

Nhánh: `feat/BE-004-error-middleware` → `master`

Phụ thuộc: BE-001 (PR-2). Nhánh này rẽ ra từ commit BE-001, nên nếu PR-2 chưa merge thì diff sẽ gồm cả phần skeleton.

Căn cứ: BR-32, BR-41…BR-45, NFR-06, D-02, D-A3, DR-08.

## Đã làm

### BE-004: lỗi và quy ước JSON (`src/LIBERO.Api/Middleware/`)
- `ApiException` (`NotFound`, `Conflict(code, message)`, `Validation`, `Forbidden`, `Unauthorized`, `BadGateway`). Service ném ngoại lệ này, `ExceptionHandlingMiddleware` đổi thành `ApiError` đúng mã HTTP. `Code` luôn là hằng trong `ApiErrorCodes`.
- 401/403/404/405/415 do framework sinh (thân rỗng) cũng thành `ApiError` nhờ `UseStatusCodePages`. `[ApiController]` không tự sinh `ProblemDetails` (`SuppressMapClientErrors = true`).
- 400: `InvalidModelStateResponseFactory` → `ApiError` có `Code = VALIDATION_FAILED` và `FieldErrors`:
  - Khóa là tên trường PascalCase như DTO (`Email`, `Items[0].BookCopyId`).
  - DTO dùng `required` nên thiếu trường được tách thành lỗi theo từng trường.
  - Lỗi không gắn được với trường nào (thân rỗng, JSON hỏng) dùng khóa `Body`.
- Thông báo DataAnnotations và lỗi binding mặc định bằng tiếng Anh được thay bằng tiếng Việt ở tầng API (`VietnameseValidationMetadataProvider`), không sửa Contracts.
- 500: chỉ trả thông báo chung, chi tiết ngoại lệ chỉ ghi log.
- JSON camelCase, enum là chuỗi PascalCase (nhờ `JsonStringEnumConverter` trên từng enum trong Contracts), khóa dictionary không bị đổi kiểu chữ, tiếng Việt không bị escape.

### BE-003 phần 1: JWT và phân quyền (`src/LIBERO.Api/Auth/`)
- `JwtTokenService` phát access token HS256 với claim `sub` (UserId), `role`, `jti`. Mặc định 480 phút (`Jwt:AccessTokenMinutes`, D-A3).
- Kiểm issuer, audience, hạn, chữ ký. Chỉ chấp nhận HS256 (token HS512 hoặc `alg: none` bị 401). `ClockSkew` mặc định 5 giây.
- `Jwt:Key` bắt buộc, tối thiểu 32 byte. Thiếu hoặc quá ngắn thì ứng dụng không khởi động, thông báo chỉ dẫn dùng user-secrets.
- Fallback policy: mọi endpoint cần JWT, endpoint công khai phải ghi `[AllowAnonymous]` (`/health` đã ghi).
- Policy theo vai trò (BR-32): `ReaderOnly`, `LibrarianOnly`, `AdminOnly`, `ReaderOrLibrarian`, `LibrarianOrAdmin`, `AnyRole`.
- `ICurrentUser` lấy `UserId` và `Role` từ JWT, request không nhận `UserId` (NFR-06).

## Test
Có 83 test mới (tổng 89 trong `tests/LIBERO.Api.Tests`), dùng `WebApplicationFactory` và controller giả trong `Infrastructure/`:
- `ErrorHandlingTests`: 404, 409 + `Code`, 403 `ACCOUNT_LOCKED`, 502 `SMTP_TEST_FAILED`, 400 + `FieldErrors` (DataAnnotations, thiếu `required`, JSON hỏng, thân rỗng, enum sai, query sai và ngoài khoảng), 500 không lộ chi tiết, 405, 415, quy ước JSON, mọi enum của Contracts có `JsonStringEnumConverter`.
- `JwtAuthTests`: nội dung và thời hạn token, validate cấu hình khóa; 401 (không token, hết hạn, sai khóa, bị sửa payload, rác, sai issuer/audience, HS512, `alg: none`); ma trận vai trò × policy (OK hoặc 403); mọi policy không token → 401; vai trò lạ → 403; `ICurrentUser`.

| Lệnh | Kết quả |
|---|---|
| `dotnet test tests/LIBERO.Api.Tests` | 89 pass / 0 fail |
| `dotnet build` Contracts, Api, WPF, `LIBERO.sln` | 0 warning, 0 error |
| `dotnet run --project tests/LogicHarness` | 441 đạt, 0 lỗi |

Đã thử phá có chủ đích: bỏ `ValidAlgorithms` thì test HS512 đỏ, bỏ fallback policy thì hai test BR-41 đỏ. Sau đó đã khôi phục code.

Trong lúc viết test đã phát hiện và sửa hai lỗi thật: `[ApiController]` tự sinh `ProblemDetails` thay vì `ApiError`, và `EmailAddress` vẫn ra thông báo tiếng Anh.

## Chưa kiểm chứng
- Workflow CI chưa chạy trên GitHub.
- Chưa có test với PostgreSQL (các test này không đụng DB).
- Chưa làm BE-003 phần 2: hook `OnTokenValidated` kiểm `UserStatus == Active` (D-27, 403 `ACCOUNT_LOCKED`), cần `DbContext` của BE-002. Test 403 `ACCOUNT_LOCKED` hiện mới ở mức `ApiException`, chưa qua luồng token thật.

## Lưu ý cho review
Cần xác nhận ba quyết định tôi tự chọn khi tài liệu chưa nêu:
1. Route không tồn tại mà **không có token** trả **401** (có token trả 404). Cách này không lộ danh sách route, hệ quả của fallback policy. Muốn 404 cho mọi route lạ thì bỏ fallback policy và gắn `[Authorize]` từng endpoint.
2. Khóa `Body` trong `FieldErrors` cho lỗi không gắn được với trường nào. Contracts chưa quy định, FE cần biết.
3. `ClockSkew` 5 giây (D-A3 chỉ ghi "nhỏ"). Thêm `Jwt:Issuer` và `Jwt:Audience` (mặc định `LIBERO.Api` và `LIBERO.Client`).

Thay đổi ảnh hưởng đến người chạy API cục bộ: từ PR này `dotnet run --project src/LIBERO.Api` **bắt buộc có `Jwt:Key`** (user-secrets hoặc biến môi trường `Jwt__Key`), nếu không ứng dụng không khởi động. Test tự cấp khóa giả nên không bị ảnh hưởng.

Contracts, DB và `CONTRACT_MAPPING.md` không đổi (không có endpoint nghiệp vụ mới). `Infrastructure/ApiFactory` và `TestTokens` dùng lại được cho BE-005.

🤖 Generated with [Claude Code](https://claude.com/claude-code)
