# PR-7 — [BE-302 phần logic] Kiểm tra điều kiện mượn và lập phiếu mượn trên repository giả

Nhánh: `feat/BE-302-loan-logic` → `master`

Phụ thuộc: BE-310 và BE-301 phần logic (PR-4), BE-002 (PR-5), BE-003/BE-005 (PR-6). Nhánh rẽ ra từ `master` (`afda271`, đã gồm PR-6), diff chỉ có 11 file của PR này. Lúc viết log chưa có commit nào trên nhánh; các file đã được stage.

Căn cứ: FR-DESK-01…03; BR-01, BR-02, BR-07, BR-09, BR-12, BR-13, BR-17, BR-21, BR-35, BR-38, BR-39; D-03, D-04, D-05; UC-10; AC-03, AC-04.

Phạm vi theo backlog (dòng 73): BE-310 hoàn thành, BE-301 phần logic tiếp tục, BE-302 phần logic. Rà lại thì BE-310 và BE-301 phần logic đã đủ từ PR-4 (domain thuần, đặt giữ, hủy, xác nhận, từ chối, hết hạn), nên PR này chỉ thêm BE-302. Phần BE-301 còn lại là gửi email (BE-008) và phần DB.

## Đã làm

### Logic mượn sách (`src/LIBERO.Api/Loans/`)
- `LoanService.CheckEligibilityAsync` ("Kiểm tra thẻ", BR-12): tra theo mã thẻ, kiểm theo thứ tự cố định của D-04 (khóa → nợ phạt → quá hạn → hạn mức). Không đủ điều kiện thì trả 409 kèm mã, kể cả tài khoản khóa (khác đặt giữ, nơi đó là 403). Chỉ đọc nên không mở transaction và không khóa; kết quả chỉ để hiển thị. Mã thẻ không có thì 404.
- `LoanService.CreateAsync` (lập phiếu, UC-10): cả giỏ trong **một** transaction, hoặc tạo hết hoặc không tạo phiếu nào (UC-10 [E6]). Mọi kiểm tra chạy trước khi sửa bản ghi. Trả danh sách phiếu theo đúng thứ tự giỏ.
  - Hạn mức và điều kiện độc giả (BR-07, BR-01) tính cho cả giỏ, dưới khóa độc giả, nên phiếu khác của cùng độc giả vừa commit đã được tính.
  - Bản `Available` (tình trạng Good hoặc MinorDamage, D-05) mượn tại quầy: bản sao → `Borrowed`, tồn −1 (BR-09).
  - Bản `Reserved` chỉ mượn được khi đơn đang mở của bản đó là `Confirmed`, đúng độc giả, và `now <= ExpiresAt` (đúng `ExpiresAt` vẫn được, cùng biên với `ReservationService`). Khi đó đơn → `Completed`, bản sao `Reserved → Borrowed`, **không** trừ tồn lần hai, phiếu ghi `ReservationId` (BR-13, D-03). Mọi trường hợp khác là 409 `COPY_NOT_AVAILABLE`.
  - `DueDate = nay + LoanDays` theo tham số lúc mượn, phiếu cũ không đổi khi tham số đổi (BR-02, BR-35). Mã `TX-xxxx` lấy từ `NextLoanNumberAsync`.
  - Đầu sách bị vô hiệu hóa thì 404 (BR-21); bản sao không tồn tại thì 404.
  - Phiếu `Borrowed` đã quá `DueDate` theo ngày lịch Việt Nam được tính là quá hạn dù job chưa đánh dấu (BR-17, D-05), nên không mượn tiếp được chỉ vì job chạy trễ. Đúng ngày hạn thì chưa quá hạn (BR-05).
- `ILoanRepository`: phần DB (BE-302 phần DB) chỉ cần cài interface này bằng EF Core. Dùng chung `ReaderRecord`, `BookRecord`, `CopyRecord`, `ReservationRecord` với đặt giữ.
- `LoanModels`: `LoanRecord`, `BorrowerEligibility` (kèm `MaximumAdditionalBooks`, BR-12).

### Thứ tự khóa (BR-38, BR-39): độc giả → bản sao → đơn → đầu sách
- Thêm bước **khóa độc giả** (mới, không có trong tài liệu): khóa bản sao không chặn được hai phiếu mượn các bản *khác nhau* của cùng một độc giả cùng vượt hạn mức BR-01. Bản DB nên dùng `FOR NO KEY UPDATE` để không chặn các giao dịch khác chèn dòng tham chiếu độc giả (đơn giữ, phiếu). Đây là điểm cần chủ dự án xác nhận, xem "Lưu ý cho review".
- Sắp tăng dần trong từng nhóm (bản sao theo `BookCopyId`, đầu sách theo `BookId`) là hợp đồng của repository; bản DB dùng `RowLockExtensions` (BE-002, đã có test trên PostgreSQL thật ở `RowLockTests`). Service chịu trách nhiệm thứ tự giữa các nhóm.

### Sửa nhỏ ở phần có sẵn
- `Reservations/BookStock` (mới): kiểm `0 ≤ AvailableCopies ≤ TotalCopies` dùng chung cho đặt giữ và mượn, thay hàm riêng trong `ReservationService` (đổi tên gọi, không đổi hành vi; test đặt giữ cũ vẫn pass).
- `ReaderRecord` thêm `UserCode`, `FullName` (có giá trị mặc định nên mã cũ không phải sửa).
- `Violations.CopyNotFound()` (404).
- `src/LIBERO.Api/README.md`: mục "Mượn sách (BE-302 phần logic)".

## Test
Có 55 test mới (tổng 437 trong `tests/LIBERO.Api.Tests`, trước PR: 382). Không cần DB.

- `Loans/LoanServiceTests` (55 ca):
  - Kiểm tra thẻ: thông tin đúng; mã không có → 404; từng lý do (khóa, nợ phạt, quá hạn, hạn mức) → 409 đúng mã; thứ tự D-04; phiếu đã trả không tính; BR-17 (quá hạn nhưng job chưa chạy bị chặn, đến hạn sớm hơn trong ngày hôm nay thì không); tham số `MaxBooks` đổi có hiệu lực ngay (BR-35).
  - Lập phiếu, đường thành công: phiếu `Borrowed`, `DueDate` +14 ngày, tồn −1, mã `TX-xxxx`; `LoanDays` đổi không hồi tố; giỏ ba đầu sách trong một transaction (một commit), giữ thứ tự giỏ, thứ tự khóa độc giả → bản sao → đầu sách; bản `MinorDamage` mượn được.
  - Biên hạn mức: (đang mượn, thêm) = (0,5) được, (0,6) không, (4,1) được, (4,2) không, (5,1) không.
  - Độc giả không đủ điều kiện (4 lý do): 409 đúng mã, không đổi gì, một rollback. Mã thẻ không có → 404.
  - Bản sao: không tồn tại → 404 cả giỏ bị từ chối; Borrowed, Withdrawn, Reserved không có đơn, tình trạng Damaged, Lost → 409 `COPY_NOT_AVAILABLE` và bản hợp lệ cùng giỏ cũng không bị đổi; sách vô hiệu hóa → 404 (BR-21).
  - BR-13: mượn từ đơn Confirmed của chính mình (đơn Completed, tồn không trừ lần hai, thứ tự khóa bản sao → đơn → đầu sách); đơn Pending, đơn Confirmed của người khác, đơn quá hạn mà job chưa chạy đều bị chặn; biên `ExpiresAt` và `ExpiresAt` + 1 giây; giỏ lẫn bản đã giữ và bản Available chỉ trừ tồn một lần; bản đã giữ vẫn tính vào hạn mức; sau khi đơn bị hủy, bản được mượn như bản Available.
  - Giao dịch khác xen vào (mô phỏng): người khác mượn bản trước khi ta khóa → 409, giao dịch kia còn nguyên; phiếu thứ 5 của cùng độc giả commit trước khi ta khóa độc giả → bị chặn bởi hạn mức; đơn bị hủy trước khi khóa bản sao → mượn như bản Available; lỗi hệ thống sau khi ghi phiếu đầu → rollback cả giỏ rồi ném lại.
  - Dữ liệu vào sai: giỏ rỗng, bản sao trùng, mã thẻ trống đều ném `ArgumentException`.
  - Mô phỏng ngẫu nhiên (4 seed × 300 thao tác: đặt giữ, xác nhận, hủy, từ chối, mượn, trả, hết hạn): sau mỗi bước kiểm tồn kho khớp số bản `Available`, mỗi bản `Borrowed` có đúng một phiếu mở và ngược lại, không độc giả nào quá 5 phiếu mở, mỗi đơn `Completed` có đúng một phiếu cùng độc giả và bản sao.
- `InMemoryReservationRepository` cài thêm `ILoanRepository` trên cùng dữ liệu (file `.Loans.cs`), nên có test luồng đặt giữ → xác nhận → mượn. Thêm `AssertLoansConsistent`, tách khỏi `AssertConsistent` vì test đặt giữ cũ tự đặt bản sao `Borrowed` mà không có phiếu.

| Lệnh | Kết quả |
|---|---|
| `dotnet test tests/LIBERO.Api.Tests -c Release -warnaserror` | 437 pass / 0 fail |
| `dotnet build` `src/LIBERO.Contracts`, `src/LIBERO.Api` (Release, `-warnaserror`) | 0 warning, 0 error |

Đã thử phá có chủ đích 5 chỗ, cả 5 lần test đều đỏ, sau đó đã khôi phục: bỏ kiểm `Confirmed` (1 test đỏ), đổi biên `<=` thành `<` ở hạn đơn (1), đọc phiếu mở trước khi khóa độc giả (1), không hoàn tất đơn (3), cố định `LoanDays` bằng 14 (1).

Lúc viết test đầu tiên tất cả 55 ca đều xanh ngay, nên các phép phá trên là bằng chứng chính rằng test thật sự bắt lỗi chứ không chỉ chạy qua.

## Nối UI
Không có UI. PR này chỉ là lớp logic; chưa có endpoint và chưa có `ApiLoanService` (FE-302). Không đụng WPF, `LogicHarness` và `LIBERO.Contracts`, nên không chạy lại `src/LIBERO`.

## Chưa kiểm chứng / chưa làm
- Chưa có bản repository EF và endpoint `GET /api/readers/{code}/eligibility`, `POST /api/loans` (BE-302 phần DB), nên `CONTRACT_MAPPING.md` giữ "Chưa triển khai" cho #32, #33.
- Chưa có test đồng thời trên PostgreSQL thật (BE-311): repository giả chỉ chứng minh logic, thứ tự giữa các nhóm khóa và việc quyết định sau khi khóa, không chứng minh `SELECT … FOR UPDATE` hay việc hai request thật sự chạy cùng lúc.
- Chưa ghi Audit Log (BR-36) cho mượn; backlog yêu cầu ở phần endpoint.
- CI: nhánh chưa có kết quả CI.
- Chưa có kiểm tra vai trò của người mượn: chưa rõ tài liệu có cho tài khoản Librarian/Admin mượn sách hay không, nên logic chỉ kiểm trạng thái tài khoản (BR-07 điều kiện 2).

## Lưu ý cho review
1. **Khóa độc giả là bổ sung của PR này.** Cần chủ dự án xác nhận. Nếu bỏ, hạn mức BR-01 có thể bị vượt khi hai quầy cùng lập phiếu cho một độc giả. Thứ tự khóa mới ghi ở `ILoanRepository`; các thao tác khác (trả sách, BE-303) không được khóa ngược thứ tự này.
2. **Lỗi dữ liệu vào ném `ArgumentException`** (giỏ rỗng, trùng bản sao, mã thẻ trống). Endpoint phải chặn trước bằng 400 kèm `FieldErrors` (UC-10 [E5]); service không tự trả 400 vì `ViolationKind` chỉ có NotFound/Forbidden/Conflict.
3. **Mã lỗi gộp:** mọi lý do bản sao không mượn được (đã mượn, đã rút, đơn giữ chưa xác nhận, của người khác, quá hạn giữ) đều là 409 `COPY_NOT_AVAILABLE`, vì hợp đồng #33 không có mã riêng. Muốn thông báo riêng thì phải thêm mã vào `ApiErrorCodes` (đổi Contracts, cần changelog và tăng version).
4. **`ReaderRecord` thêm hai trường** dùng chung với đặt giữ. Bản EF của `IReservationRepository` (BE-301 phần DB) cần điền chúng hoặc chấp nhận giá trị rỗng.
5. **Không thuộc PR này:** `.env.example` ở thư mục gốc là của người dùng và đang chưa theo dõi; đừng stage nhầm.

Contracts, `database/scripts/0001_init_schema.sql` và migration không đổi.
