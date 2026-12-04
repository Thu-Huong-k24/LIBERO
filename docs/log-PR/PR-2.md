# PR-2 — [BE-001] Skeleton LIBERO.Api (NFR-13, D-A2)

Nhánh: `feat/BE-001-api-skeleton` → `master`

## Đã làm
- Tạo `src/LIBERO.Api` (ASP.NET Core, `net10.0`), tham chiếu `LIBERO.Contracts`, **không** tham chiếu WPF.
- Thêm `LIBERO.Api` và `tests/LIBERO.Api.Tests` vào `LIBERO.sln`.
- `Program.cs` chỉ có `GET /health` (trả `status` và `contractVersion`) để CI và test dùng. Đây không phải endpoint nghiệp vụ.
- `appsettings.json` đặt `Jwt:AccessTokenMinutes = 480` (D-A3). Đã có `UserSecretsId`. README hướng dẫn đặt `Jwt:Key` và `ConnectionStrings:Default` bằng user-secrets. **Không commit secret nào.**
- Thêm CI `.github/workflows/ci.yml`:
  - Job `backend` (Ubuntu): build Contracts, build Api, chạy `dotnet test tests/LIBERO.Api.Tests`.
  - Job `client` (Windows): build WPF, chạy LogicHarness.
  - Ba project build độc lập.

## Kết quả thử gói theo D-A2
EF Core 10.0.15, Npgsql.EntityFrameworkCore.PostgreSQL 10.0.4, JwtBearer 10.0.15, BCrypt.Net-Next 4.2.0, EF Design 10.0.15 đều restore và build được trên `net10.0`, nên **không phải lùi `net8.0`**.

Gói 11.x trên NuGet chỉ hỗ trợ `net11.0`, nên đã **ghim 10.x**. Đừng nâng lên 11.x khi chưa đổi TFM.

## Test
Có 6 test mới trong `tests/LIBERO.Api.Tests/SkeletonTests.cs`:
- `/health` trả 200 kèm `ContractVersion`.
- Contracts đang ở 2.1.0.
- Api chạy `net10.0`, không tham chiếu WPF, có kéo theo Contracts vào output.
- BCrypt băm và xác thực đúng.
- Npgsql + EF Core dựng được options.
- JwtBearer nạp được.

| Lệnh | Kết quả |
|---|---|
| `dotnet test tests/LIBERO.Api.Tests` | 6 pass / 0 fail |
| `dotnet build` Contracts, Api, WPF, `LIBERO.sln` | 0 warning, 0 error |
| `dotnet run --project tests/LogicHarness` | 441 đạt, 0 lỗi |

Ngoài ra đã chạy một test tạm trên PostgreSQL 16 (Docker, cổng 5433): kết nối được qua Npgsql + EF Core và thấy đủ 15 bảng. Test này đã xóa, không nằm trong PR.

## Chưa kiểm chứng
- Workflow CI chưa chạy trên GitHub. Kết quả của PR này là lần chạy đầu tiên.
- Chưa kiểm tra giao diện WPF, chỉ build.
- Chưa có test đồng thời trên PostgreSQL (thuộc BE-005).

## Lưu ý cho review
- Backlog ghi `tests/LIBERO.Api.Tests` do BE-005 tạo. PR này tạo bản tối thiểu để BE-001 có test, nên BE-005 cần mở rộng project này thay vì tạo mới.
- Contracts, DB và `CONTRACT_MAPPING.md` không đổi.

🤖 Generated with [Claude Code](https://claude.com/claude-code)
