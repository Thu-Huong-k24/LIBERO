# PR-4 — [BE-310] Domain thuần (ngày trễ, phạt, gia hạn, máy trạng thái), [BE-301 phần logic] Đặt giữ trên repository giả

Nhánh: `feat/BE-310-domain-logic` → `master`

Phụ thuộc: BE-004/BE-003 (PR-3) và BE-001 (PR-2). Nhánh này rẽ ra từ nhánh BE-004, nên nếu PR-3 chưa merge thì diff sẽ gồm cả phần middleware lỗi và JWT.

Căn cứ: BR-01…BR-07, BR-09, BR-12…BR-15, BR-17, BR-18, BR-35, BR-38, BR-39, BR-40; D-04, D-05, D-19; AC-03, AC-04, AC-05, AC-06, AC-08, AC-10.

## Đã làm

### BE-310: tầng domain thuần, không DB (`src/LIBERO.Api/Domain/`)
- `VietnamCalendar`: ngày lịch theo múi giờ Asia/Ho_Chi_Minh (D-05, D-19). Dùng độ lệch cố định UTC+7 vì Việt Nam không có giờ mùa hè, nên Windows và Linux CI cho cùng kết quả. Test đối chiếu với `TimeZoneInfo`.
- `LoanRules`:
  - `DueDate = BorrowDate + LoanDays` (BR-02).
  - `OverdueDays = max(0, ngày(trả) − ngày(DueDate))` (BR-05). Trả trong chính ngày hạn thì bằng 0.
  - `LateFine = OverdueDays × FineRate`.
  - Phạt tạm tính cho phiếu Overdue (BR-17) và `StatusAt` (idempotent).
- `FineRules`:
  - Đền bù = 100% giá + 20.000 ₫ (BR-06).
  - `SettleReturn` tính các khoản phạt khi trả sách (có thể có cả phạt quá hạn và đền bù) kèm trạng thái bản sao mới và tác động tồn kho (BR-09, BR-18). Chỉ tạo khoản phạt khi số tiền > 0 (BR-40).
- `BorrowEligibility`: điều kiện mượn theo thứ tự cố định của D-04 (khóa → nợ phạt → quá hạn → hạn mức) và công thức `MaximumAdditionalBooks` của BR-12.
- `RenewalRules`: gia hạn BR-03, +7 ngày tính từ `DueDate` cũ, kiểm 4 điều kiện đúng thứ tự, kèm cờ `CanRenew`.
- `StateMachines`: máy trạng thái bản sao, đơn đặt giữ, phiếu mượn (SRS 4.5, CONTRACT_MAPPING §5). Chuyển trạng thái sai trả lỗi 409 với `Code` tương ứng.
- `BusinessParameters` (MaxBooks, LoanDays, FineRate, ReserveHours và các hằng số nghiệp vụ). Domain không giữ trạng thái toàn cục, luôn nhận tham số từ ngoài (BR-35, không hồi tố).
- `RuleViolation` và `Result<T>`: kết quả nghiệp vụ không dùng ngoại lệ. `Kind` (NotFound, Forbidden, Conflict) độc lập với HTTP, nên cùng mã `ACCOUNT_LOCKED` ra 403 ở đặt giữ nhưng 409 ở kiểm tra điều kiện mượn, đúng với `CONTRACT_MAPPING` #21 so với #32/#33 và D-04.
- `Violations`: nơi duy nhất tạo thông báo lỗi tiếng Việt, mã lỗi luôn là hằng của `ApiErrorCodes`.

### BE-301 phần logic: đặt giữ trên repository giả (`src/LIBERO.Api/Reservations/`)
- `ReservationService`: đặt giữ, hủy (chỉ chủ đơn), xác nhận, từ chối, hết hạn (cho job).
  - Mọi thao tác ghi chạy trong một transaction (BR-38).
  - Khóa bản sao theo `BookCopyId` tăng dần rồi mới khóa đầu sách (BR-38, BR-39).
  - Hạn giữ = `ReservedAt + ReserveHours`, chốt theo tham số lúc đặt.
  - Giữ bản có `BookCopyId` nhỏ nhất, tình trạng Good hoặc MinorDamage (D-05).
- `IReservationRepository` và `IBusinessParametersProvider`: phần DB (BE-301 phần DB) chỉ cần cài các interface này bằng EF Core + PostgreSQL.
- `Middleware/RuleViolationExtensions`: đổi `RuleViolation` sang `ApiException` (404/403/409) để `ExceptionHandlingMiddleware` trả `ApiError`.

## Test
Có 201 test mới (tổng 290 trong `tests/LIBERO.Api.Tests`). Không cần DB.

- `Domain/LoanRulesTests`, `VietnamCalendarTests`, `FineRulesTests`: biên AC-08 (trả đúng ngày hạn = 0 phạt, trễ 1 ngày lịch = 1 × FineRate), biên nửa đêm giờ Việt Nam, ngày UTC khác ngày lịch Việt Nam, phạt kép (trễ + mất sách), tồn kho khi trả Good/Damaged/Lost.
- `Domain/StateMachineTests`: ma trận đầy đủ trạng thái × sự kiện cho cả ba máy trạng thái (mọi cặp không hợp lệ đều bị từ chối), trạng thái cuối không chuyển tiếp.
- `Domain/BorrowEligibilityTests`, `RenewalRulesTests`: thứ tự D-04, biên hạn mức (4+1 được, 5+1 vượt), mượn cả lô, thứ tự 4 điều kiện BR-03, gia hạn ngay trong ngày hạn vẫn được.
- `Domain/RuleViolationMappingTests`: Kind → 404/403/409, mọi mã 409 thuộc `ApiErrorCodes`.
- `Reservations/ReservationServiceTests`: đặt giữ đủ điều kiện BR-15 (khóa, nợ phạt, đơn trùng AC-10, hết sách, sách vô hiệu hóa), đọc tồn rồi bị người khác lấy mất bản cuối (`CONCURRENCY_CONFLICT` kèm thông báo BR-39), rollback khi lỗi giữa chừng (BR-38), thứ tự khóa, hủy/xác nhận/từ chối/hết hạn kể cả biên đúng thời điểm `ExpiresAt`, tồn kho không âm.
- Một chuỗi 400 thao tác ngẫu nhiên × 4 seed, mỗi bước kiểm bất biến tồn kho (AC-04, BR-09, BR-40).

| Lệnh | Kết quả |
|---|---|
| `dotnet test tests/LIBERO.Api.Tests` | 290 pass / 0 fail |
| `dotnet build` Contracts, Api, WPF, `LIBERO.sln` | 0 warning, 0 error |
| `dotnet run --project tests/LogicHarness` | 441 đạt, 0 lỗi |

Đã thử phá có chủ đích 5 chỗ, cả 5 lần test đều đỏ, sau đó đã khôi phục code: ngày tính theo UTC thay vì UTC+7 (10 test đỏ), biên hết hạn dùng `>=` (1), khóa đầu sách trước bản sao (1), hủy đơn không +1 tồn (12), gia hạn cộng 7 ngày từ hôm nay thay vì từ hạn cũ (2).

Trong lúc viết test, repository giả từng làm mất thay đổi của "giao dịch khác" khi rollback. Đã sửa bằng `ExternalCommit` trong repository giả, code chính không đổi.

## Chưa kiểm chứng / chưa làm
- CI: theo xác nhận của chủ repo, CI đã chạy trên GitHub ở các PR trước. Nhánh này chưa có kết quả CI riêng vì chưa push lúc viết. Kết quả của PR này là lần chạy đầu tiên cho phần domain.
- Chưa có test đồng thời trên PostgreSQL thật (BE-311). Repository giả chỉ chứng minh logic và thứ tự khóa, không chứng minh `SELECT … FOR UPDATE`.
- Chưa có endpoint, controller hay DB, nên `CONTRACT_MAPPING.md` giữ "Chưa triển khai" cho các endpoint đặt giữ.
- Chưa gửi email hoặc thông báo khi đặt giữ, từ chối (BE-008, BE-009).
- BE-302 và BE-303: các phép tính đã có (`BorrowEligibility`, `SettleReturn`) nhưng chưa có service mượn/trả.
- Chưa kiểm tra giao diện WPF, chỉ build.

## Lưu ý cho review
Cần xác nhận sáu quyết định tôi tự chọn khi tài liệu chưa nêu:
1. **Biên hết hạn:** đơn hết hạn khi `now > ExpiresAt`, tức đúng thời điểm 72 giờ vẫn còn hiệu lực ("tối đa 72 giờ").
2. **Thứ tự kiểm tra đặt giữ:** đơn trùng được báo trước "hết sách". BR-15 liệt kê "còn bản" trước "đơn trùng", nhưng nếu độc giả đang giữ bản cuối thì `DUPLICATE_RESERVATION` mới là lý do đúng. Mock client cũng làm vậy.
3. **`ACCOUNT_LOCKED`:** `CONTRACT_MAPPING` ghi 403 ở #21 nhưng 409 ở #32/#33 và D-04. Code giữ đúng cả hai. Mâu thuẫn này nên được ghi vào `CONTRACT_CHANGELOG.md`.
4. **Gia hạn (BR-03):** chỉ chặn khi chính phiếu đó quá hạn, đúng chữ SRS. Mock client (`BlockRenewalWhenAccountHasOverdue = true`) chặn cả khi tài khoản có sách quá hạn khác, nên hai bên đang lệch nhau.
5. **Không thao tác sau hạn:** hủy, xác nhận hoặc từ chối đơn đã quá hạn (dù job chưa chạy) đều trả `RESERVATION_NOT_ACTIONABLE`.
6. **Hủy đơn của người khác:** trả 403 theo mapping #23, không giấu bằng 404.

Contracts, DB và `CONTRACT_MAPPING.md` không đổi. `tests/LIBERO.Api.Tests/Reservations/InMemoryReservationRepository` dùng lại được cho BE-302/303.

🤖 Generated with [Claude Code](https://claude.com/claude-code)
