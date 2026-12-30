# README – Hướng dẫn cho AI viết log PR (LIBERO)

> **Dành cho AI agent.** Sau khi push một nhánh hoặc mở PR, đọc file này rồi viết log PR theo đúng quy trình dưới đây. Mục tiêu: người và agent sau này đọc log là biết PR đã làm gì, ảnh hưởng yêu cầu nào, và truy vết được tới tài liệu.

Dự án: **LIBERO – Online Library Management System** (đồ án môn Kiểm chứng phần mềm, UIT).
Tài liệu yêu cầu: [`docs/`](docs/) · Quy ước mã định danh: [`AGENTS.md`](AGENTS.md) · Ma trận truy vết: [`docs/12-ma-tran-truy-vet.md`](docs/12-ma-tran-truy-vet.md)

---

## 1. Khi nào viết log
Mỗi lần có push hoặc PR mới lên nhánh chính hoặc nhánh tính năng. Mỗi PR một file log.

## 2. Lưu ở đâu
- File log: `pr-log/PR-<số>-<slug-ngắn>.md` (ví dụ `pr-log/PR-002-sua-br-17.md`).
- Thêm một dòng vào bảng **Chỉ mục log PR** ở cuối file này (mới nhất ở trên cùng).
- Chưa biết số PR (chưa mở PR): dùng số tiếp theo trong chỉ mục, ghi trạng thái `Draft`.

## 3. Thu thập thông tin (chỉ dùng dữ kiện có thật)
Chạy các lệnh sau và dựa vào kết quả, không đoán:

```bash
git log --oneline <base>..HEAD          # các commit trong PR
git diff --stat <base>..HEAD            # file nào đổi, đổi bao nhiêu
git diff <base>..HEAD -- docs/          # nội dung thay đổi tài liệu
git diff <base>..HEAD -- <code-path>    # nội dung thay đổi mã nguồn
gh pr view <số> --json title,body,author,createdAt,headRefName,baseRefName   # nếu đã có PR
```

Sau đó:
1. Gom thay đổi theo mục đích (không liệt kê từng dòng diff).
2. Tìm mã định danh bị ảnh hưởng (`FR-*`, `BR-*`, `UC-*`, `DR-*`, `NFR-*`, `AC-*`, `SCR-*`, `ERR_*`, `D-*`) bằng cách tìm trong diff và trong commit message.
3. Với mỗi mã, ghi rõ **loại tác động**: thêm / sửa / xóa / chỉ tham chiếu.
4. Kiểm tra truy vết: mã mới phải có mặt trong `docs/12-ma-tran-truy-vet.md`; nếu thiếu, ghi vào mục "Chưa làm".

## 4. Quy tắc viết
- Viết **tiếng Việt**, thuật ngữ kỹ thuật giữ nguyên tiếng Anh.
- Chỉ ghi điều đã xảy ra trong diff. Không suy diễn, không thêm lợi ích chung chung.
- Ngắn gọn: mục "Đã làm gì" mỗi gạch đầu dòng một ý, bắt đầu bằng động từ (Thêm, Sửa, Xóa, Đổi tên, Chuyển).
- Luôn nêu mã định danh trong ngoặc: `Sửa công thức phạt quá hạn (BR-05)`.
- Việc chưa kiểm tra hoặc chưa làm phải ghi đúng là chưa; không tick ô kiểm tra nếu chưa chạy thật.
- Không dán diff, không dán secret, token, chuỗi kết nối.
- Không sửa log của PR cũ, trừ khi sai sự thật; khi đó thêm mục `Đính chính` ở cuối file đó.

## 5. Mẫu log PR (sao chép và điền)

```markdown
# PR #<số> – <loại>: <tiêu đề ngắn>

| Mục | Nội dung |
| --- | --- |
| Loại | docs / feat / fix / refactor / test / chore |
| Nhánh | <head> → <base> |
| Ngày | dd/mm/yyyy |
| Trạng thái | Draft / Review / Merged |
| Người thực hiện | <tên hoặc tài khoản> |
| Commit | <hash đầu>…<hash cuối> (<n> commit) |

## 1. Mục đích
<1–3 câu: vì sao làm PR này>

## 2. Đã làm gì
- <Động từ> <việc> (<mã>)
- ...

## 3. Tác động tới yêu cầu và thiết kế

| Mã | Tác động | Ghi chú | Vị trí trong docs |
| --- | --- | --- | --- |
| BR-05 | Sửa | Đổi cách tính OverdueDays sang ngày lịch | docs/04-quy-tac-nghiep-vu.md mục 4.4 |

## 4. Quyết định hiệu chỉnh mới (nếu có)
Dùng mã D-xx tiếp theo trong `docs/phu-luc-b-*.md`; thêm cả dòng vào Phụ lục B.

## 5. Kiểm tra đã thực hiện
- [x] <việc đã chạy thật, kèm kết quả>
- [ ] <việc chưa chạy>

## 6. Chưa làm / hạn chế / câu hỏi mở

## 7. File thay đổi

| File | Thay đổi |
| --- | --- |
| docs/04-quy-tac-nghiep-vu.md | Sửa |
```

## 6. Danh sách kiểm tra trước khi lưu log
- [ ] Mọi mã nêu trong log tồn tại trong `docs/` (không mã treo).
- [ ] Mỗi thay đổi tài liệu liên quan nghiệp vụ có mã D-xx hoặc nhãn `[HIỆU CHỈNH]` / `[BỔ SUNG]` tương ứng trong văn bản.
- [ ] Số commit, số file khớp `git log` và `git diff --stat`.
- [ ] Đã thêm dòng vào chỉ mục bên dưới.

---

## Chỉ mục log PR

| PR | Loại | Tiêu đề | Ngày | Trạng thái | Log |
| --- | --- | --- | --- | --- | --- |
| #59 | fix | Kiểm tra đầu vào theo BR-20, BR-26, BR-45 (DFID001–004, SYS-DF02, SYS-DF05) và bổ sung test theo Lab 1/Lab 2 | 29/12/2026 | Merged | [PR-59.md](PR-59.md) |
| #60 | fix | Xử lý toàn bộ lỗi High (SYS-DF06) và Low còn mở (CR-36/39/40, ST-06/08, DOC-04/05) | 30/12/2026 | Review | [PR-60.md](PR-60.md) |
| #58 | chore | Thêm bộ Lab 3/Lab 4 LIBERO (72 NUnit, 45 System TC) và đồng bộ tài liệu v2.2.0 / DEF-02 | 21/12/2026 | Review | [PR-58.md](PR-58.md) |
| #57 | fix | Nối "Ghi nhớ đăng nhập" (FR-AUTH-04, DEF-02), đồng bộ SRS với repo (D-20, D-21) và Test Plan 2.3 | 21/12/2026 | Draft | [PR-57.md](PR-57.md) |
| #56 | test | Bằng chứng kiểm thử theo Test Plan 2.2 (đợt TR-20261221-03), sửa race `template1` (DEF-01), cập nhật SRS DR-09/DR-10 (D-19) | 21/12/2026 | Review | [PR-56.md](PR-56.md) |
| #55 | test | Như #56; đóng vì nhánh dựa trên lịch sử `master` cũ (khoảng 175 commit), thay bằng #56 | 21/12/2026 | Closed | [PR-56.md](PR-56.md) |
| #54 | docs | Cập nhật `README.md`, `MANUAL_TEST_M1_M5.md`, `RUN_GUIDE.md`, `BUILD_GUIDE.md` và README module theo PR #47–#53 | 19/12/2026 | Review | [PR-54.md](PR-54.md) |
| #53 | feat | [dev-seed] Bổ sung 1.000 đầu sách (3.483 bản sao) và 2.706 đánh giá độc giả mẫu (`0002_extra_books.sql`, `0003_demo_reviews.sql`) | 13/12/2026 | Review | [PR-53.md](PR-53.md) |
| #52 | feat | [BE-208] Triển khai đánh giá sách (#30, #31) và giao diện đánh giá trên chi tiết sách WPF | 13/12/2026 | Review | [PR-52.md](PR-52.md) |
| #51 | feat | [Ngày 13 Role A, BE-111, BE-110] Triển khai API & WPF cho thông báo (#46–#48) và giờ mở cửa công khai (#49) | 12/12/2026 | Draft | [PR-51.md](PR-51.md) |
| #50 | fix | [Ngày 13 Role C] Sửa 3 test locale ngày, hiện '—' thay 0/5 giả khi nợ phạt 409 và chạy xanh toàn bộ test | 12/12/2026 | Draft | [PR-50.md](PR-50.md) |
| #49 | feat | [BE-104] Hoàn thiện verify-otp (#4), reset-password (#5) và nối Quên mật khẩu WPF | 12/12/2026 | Review | [PR-49.md](PR-49.md) |
| #48 | feat | [BE-210] Triển khai upload ảnh bìa sách (#52 POST /api/books/{id}/cover) và khóa sửa bản sao lẻ khi bật API | 12/12/2026 | Review | [PR-48.md](PR-48.md) |
| #47 | fix | [M1–M5] Sửa các lỗi test tay #38, #39, #40, #41, #42, #43 | 12/12/2026 | Review | [PR-47.md](PR-47.md) |
| #46 | feat | [Role C, BE-307 nối UI] Tăng cường kiểm tra dữ liệu dashboard/báo cáo WPF, mở rộng test LogicHarness và giải quyết conflict sau PR #45 | 12/12/2026 | Review | [PR-46.md](PR-46.md) |
| #45 | feat | [Role C, BE-307 nối UI] Thêm ApiReportService, cờ Api:UseReports và thay fallback mock trên 3 dashboard WPF | 12/12/2026 | Draft | [PR-45.md](PR-45.md) |
| #44 | feat | [BE-104 phần 11/12] Quy tắc OTP và endpoint POST /api/auth/forgot-password | 11/12/2026 | Review | [PR-44.md](PR-44.md) |
| #37 | fix | [FE-105, FE-101] Hiển thị mã người dùng (mã thẻ) và CCCD/thẻ SV trên WPF; báo mã khi đăng ký; kế hoạch phần còn lại | 11/12/2026 | Review | [PR-37.md](PR-37.md) |
| #36 | feat | [Ngày 10 Role C, BE-307] Dashboard theo vai trò (GET /api/dashboard) và báo cáo tóm tắt theo kỳ (GET /api/reports/summary) | 11/12/2026 | Draft | [PR-36.md](PR-36.md) |
| #35 | test | [Ngày 10 Role C] Chạy lại toàn bộ test đồng thời; thêm test job nền × quầy và thu phạt × gia hạn | 11/12/2026 | Review | [PR-35.md](PR-35.md) |
| #34 | test | [Ngày 10 Role B] Rà 401/403 từng endpoint bằng ma trận phân quyền; sửa trạng thái #37 trong CONTRACT_MAPPING | 10/12/2026 | Review | [PR-34.md](PR-34.md) |
| #33 | feat | [BE-108] Xem Audit Log (GET /api/admin/audit-logs) và nối tab Audit log của màn Cấu hình WPF | 10/12/2026 | Review | [PR-33.md](PR-33.md) |
| #32 | refactor | Gỡ coupling (tách Auth thành Security/Accounts, Jobs chỉ lập lịch), tăng cohesion (tách CatalogService) và gom code trùng; quầy trả dùng số liệu phạt của máy chủ | 10/12/2026 | Review | [PR-32.md](PR-32.md) |
| #31 | fix | [FE-501, BE-207 sửa sau review PR #27] Thu phạt bỏ qua khoản đã thu và báo thu một phần; giữ trạng thái yêu thích khi GET lỗi | 10/12/2026 | Review | [PR-31.md](PR-31.md) |
| #27 | feat | [BE-306, FE-501 phần thu phạt, BE-207] Thu phạt tồn đọng, Wishlist và ApiFavoriteService | 09/12/2026 | Draft | [PR-27.md](PR-27.md) |
| #30 | fix | [BE-009 sửa sau review PR #29] Lỗi cấu hình SMTP không tốn lượt thử, không gửi trùng khi API dừng; ghim Microsoft.Bcl.Cryptography | 10/12/2026 | Review | [PR-30.md](PR-30.md) |
| #29 | feat | [BE-107, BE-009 hoàn thành] Ghi cấu hình, gửi email thử, mã hóa App Password và worker gửi email outbox | 10/12/2026 | Review | [PR-29.md](PR-29.md) |
| #26 | feat | [BE-106, BE-009 phần 1] GET /api/admin/config, dịch vụ email MailKit và nối màn Cấu hình WPF | 09/12/2026 | Review | [PR-26.md](PR-26.md) |
| #25 | feat | [BE-305, BE-311 phần 2, FE-302 phần 2] Gia hạn phiếu mượn, test đồng thời và hoàn thiện ApiLoanService | 08/12/2026 | Draft | [PR-25.md](PR-25.md) |
| #24 | feat | [BE-205, FE-203 hoàn thiện, BE-304] Thống kê kho sách, GET /api/loans/mine và GET /api/fines/mine | 08/12/2026 | Open | [PR-24.md](PR-24.md) |
| #23 | feat | [BE-303 phần DB #34–#35] Xem trước trả sách theo barcode và xác nhận trả sách | 08/12/2026 | Open | [PR-23.md](PR-23.md) |
| #17 | feat | [BE-311 phần 1, BE-302 phần DB #32] Test đồng thời đặt giữ trên PostgreSQL và endpoint GET /api/readers/{code}/eligibility | 07/12/2026 | Draft | [PR-17.md](PR-17.md) |
| #20 | feat | [BE-102, BE-105 phần 1, FE-101, FE-105 một phần] Đăng ký, danh sách và tạo người dùng của Admin | 07/12/2026 | Open | [PR-20.md](PR-20.md) |
| #21 | feat | [BE-302 phần DB #33, FE-302 phần 1] Lập phiếu mượn POST /api/loans và ApiLoanService | 08/12/2026 | Open | [PR-21.md](PR-21.md) |
| #22 | feat | [BE-105 phần 2, FE-105] Sửa, đổi vai trò, khóa/mở khóa người dùng của Admin | 08/12/2026 | Open | [PR-22.md](PR-22.md) |
| #1 | docs | Hợp nhất SRS tổng hợp v1.0 (SRS, SDD, UC, BR, Vision & Scope, List of requirements) | 04/12/2026 | Draft | [pr-log/PR-001-srs-tong-hop.md](pr-log/PR-001-srs-tong-hop.md) |