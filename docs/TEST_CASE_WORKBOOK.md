# LIBERO — Workbook test case

> Phiên bản 1.2 · 30/12/2026. Danh mục test case chính thức theo §4.1 và §17 của
> `LIBERO_Test_Plan.md` (bản 2.4). Kết quả từng đợt chạy ghi ở `TEST_REPORT.md`.

## Quy ước trạng thái

- `Passed`: chỉ dùng khi có kết quả chạy, log hoặc ảnh kèm theo.
- `Not Executed`: đã thiết kế nhưng chưa có bằng chứng chạy.
- `Blocked`: không thể chạy; phải ghi môi trường và nguyên nhân trong Test Report.

## Case nghiệm thu WPF/API hiện có

Nguồn thao tác, dữ liệu seed và kết quả mong đợi đầy đủ nằm ở
[`MANUAL_TEST_M1_M5.md`](MANUAL_TEST_M1_M5.md). Các ID dưới đây là ID test case
chính thức của workbook; mỗi ID giữ nguyên bước và expected result trong nguồn.

| Nhóm | Test ID | Loại | Môi trường | Trạng thái ghi nhận | Nguồn |
| --- | --- | --- | --- | --- | --- |
| M1 | M1-01…M1-16 | Manual, tích hợp WPF/API | ENV-3M | Passed (16/16) | § M1 |
| M2 | M2-01…M2-09 | Manual, tích hợp WPF/API | ENV-3M | Passed (9/9) | § M2 |
| M3 | M3-01…M3-13 | Manual, tích hợp WPF/API | ENV-3M | Passed (13/13) | § M3 |
| M4 | M4-01…M4-12 | Manual, tích hợp WPF/API | ENV-3M | Passed (12/12) | § M4 |
| M5 | M5-01…M5-08 | Manual, tích hợp WPF/API/Mailpit | ENV-3M | Passed (8/8) | § M5 |
| Mở rộng | E104-01…E104-03 | Manual, OTP | ENV-3M | Passed (3/3) | § BE-104 |
| Mở rộng | E210-01…E210-02 | Manual, ảnh bìa | ENV-3M | Passed (2/2) | § BE-210 |
| Mở rộng | E307-01…E307-02 | Manual, dashboard/báo cáo | ENV-3M | Passed (2/2) | § BE-307 |
| Mở rộng | E111-01…E111-02 | Manual, thông báo | ENV-3M | Passed (2/2) | § BE-111 |
| Mở rộng | E110-01…E110-02 | Manual, giờ mở cửa | ENV-3M | Passed (2/2) | § BE-110 |
| Mở rộng | E208-01…E208-03 | Manual, đánh giá | ENV-3M | Passed (3/3) | § BE-208 |
| Chung | X-01…X-03 | Manual, lỗi kết nối/fallback | ENV-3M/ENV-4 | Passed (3/3) | § X |
| Chung | X-04…X-07 | Manual, FR chỉ có trên WPF | ENV-3M | Passed (4/4) | § X bổ sung |
| Chung | X-08 | Manual, ghi nhớ đăng nhập (sau khi sửa DEF-02) | ENV-3M | Passed (1/1) | § X bổ sung |

Tổng: **80 Passed, 0 Failed, 0 Blocked, 0 Not Executed**. 75 ca gốc do Trúc Anh
chạy tay trên WPF với API thật ngày 18/12/2026 (ghi trong `MANUAL_TEST_M1_M5.md`)
và nhóm xác nhận lại tất cả đạt ngày 21/12/2026; X-04…X-08 nhóm chạy tay và đạt ngày 21/12/2026. Kịch bản nguồn chưa ghi commit
và máy chạy (xem `TEST_REPORT.md`, đợt TR-20261221-03).

## Danh mục dòng-một của case manual

Cột `Evidence` ghi mục nguồn trong `MANUAL_TEST_M1_M5.md`, người chạy và ngày.

| ID | Module | FR / BR / UC chính | Priority | Môi trường | Loại | Trạng thái | Evidence |
| --- | --- | --- | --- | --- | --- | --- | --- |
| M1-01 | AUTH | FR-AUTH-01, BR-32, UC-01 | High | ENV-3M | Manual | Passed | §M1; Trúc Anh 18/12/2026, nhóm xác nhận lại 21/12/2026 |
| M1-02 | AUTH | FR-AUTH-01, BR-32, UC-01 | High | ENV-3M | Manual | Passed | §M1; Trúc Anh 18/12/2026, nhóm xác nhận lại 21/12/2026 |
| M1-03 | AUTH | FR-AUTH-02, UC-01 | High | ENV-3M | Manual | Passed | §M1; Trúc Anh 18/12/2026, nhóm xác nhận lại 21/12/2026 |
| M1-04 | AUTH | FR-AUTH-02, BR-29, UC-01 | High | ENV-3M | Manual | Passed | §M1; Trúc Anh 18/12/2026, nhóm xác nhận lại 21/12/2026 |
| M1-05 | AUTH | FR-AUTH-06, BR-26, BR-27, UC-02 | High | ENV-3M | Manual | Passed | §M1; Trúc Anh 18/12/2026, nhóm xác nhận lại 21/12/2026 |
| M1-06 | AUTH | FR-AUTH-06, BR-26, UC-02 | High | ENV-3M | Manual | Passed | §M1; Trúc Anh 18/12/2026, nhóm xác nhận lại 21/12/2026 |
| M1-07 | AUTH | FR-AUTH-06, BR-26, UC-02 | High | ENV-3M | Manual | Passed | §M1; Trúc Anh 18/12/2026, nhóm xác nhận lại 21/12/2026 |
| M1-08 | ACC | FR-ACC-01, UC-18 | Medium | ENV-3M | Manual | Passed | §M1; Trúc Anh 18/12/2026, nhóm xác nhận lại 21/12/2026 |
| M1-09 | ACC | FR-ACC-01, UC-18 | Medium | ENV-3M | Manual | Passed | §M1; Trúc Anh 18/12/2026, nhóm xác nhận lại 21/12/2026 |
| M1-10 | ACC | FR-ACC-02, BR-27, UC-18 | Medium | ENV-3M | Manual | Passed | §M1; Trúc Anh 18/12/2026, nhóm xác nhận lại 21/12/2026 |
| M1-11 | ACC | FR-ACC-02, BR-27, UC-18 | Medium | ENV-3M | Manual | Passed | §M1; Trúc Anh 18/12/2026, nhóm xác nhận lại 21/12/2026 |
| M1-12 | CAT | FR-CAT-01, UC-05 | High | ENV-3M | Manual | Passed | §M1; Trúc Anh 18/12/2026, nhóm xác nhận lại 21/12/2026 |
| M1-13 | CAT | FR-CAT-01, UC-05 | High | ENV-3M | Manual | Passed | §M1; Trúc Anh 18/12/2026, nhóm xác nhận lại 21/12/2026 |
| M1-14 | CAT | FR-CAT-02, BR-08, UC-05 | High | ENV-3M | Manual | Passed | §M1; Trúc Anh 18/12/2026, nhóm xác nhận lại 21/12/2026 |
| M1-15 | CAT | FR-CAT-04, UC-06 | High | ENV-3M | Manual | Passed | §M1; Trúc Anh 18/12/2026, nhóm xác nhận lại 21/12/2026 |
| M1-16 | WISH | FR-WISH-01, FR-WISH-02, BR-40, UC-08 | Medium | ENV-3M | Manual | Passed | §M1; Trúc Anh 18/12/2026, nhóm xác nhận lại 21/12/2026 |
| M2-01 | RES | FR-RES-01, BR-04, BR-11, BR-15, UC-06 | High | ENV-3M | Manual | Passed | §M2; Trúc Anh 18/12/2026, nhóm xác nhận lại 21/12/2026 |
| M2-02 | RES | FR-RES-01, BR-15, UC-06 | High | ENV-3M | Manual | Passed | §M2; Trúc Anh 18/12/2026, nhóm xác nhận lại 21/12/2026 |
| M2-03 | RES | FR-RES-02, BR-39, AC-04, UC-06 | High | ENV-3M | Manual | Passed | §M2; Trúc Anh 18/12/2026, nhóm xác nhận lại 21/12/2026 |
| M2-04 | RES | FR-RES-02, BR-39, AC-04, UC-06 | High | ENV-3M | Manual | Passed | §M2; Trúc Anh 18/12/2026, nhóm xác nhận lại 21/12/2026 |
| M2-05 | RES | FR-RES-03, BR-04, UC-07 | High | ENV-3M | Manual | Passed | §M2; Trúc Anh 18/12/2026, nhóm xác nhận lại 21/12/2026 |
| M2-06 | RES | FR-RES-04, BR-04, BR-09, AC-04, UC-07 | High | ENV-3M | Manual | Passed | §M2; Trúc Anh 18/12/2026, nhóm xác nhận lại 21/12/2026 |
| M2-07 | RES | FR-RES-05, BR-14, UC-16 | High | ENV-3M | Manual | Passed | §M2; Trúc Anh 18/12/2026, nhóm xác nhận lại 21/12/2026 |
| M2-08 | RES | FR-RES-05, BR-14, BR-09, AC-04, UC-16 | High | ENV-3M | Manual | Passed | §M2; Trúc Anh 18/12/2026, nhóm xác nhận lại 21/12/2026 |
| M2-09 | RES | FR-RES-05, BR-14, UC-16 | High | ENV-3M | Manual | Passed | §M2; Trúc Anh 18/12/2026, nhóm xác nhận lại 21/12/2026 |
| M3-01 | DESK | FR-DESK-01, BR-07, BR-12, UC-10 | High | ENV-3M | Manual | Passed | §M3; Trúc Anh 18/12/2026, nhóm xác nhận lại 21/12/2026 |
| M3-02 | DESK | FR-DESK-01, BR-07, BR-29, AC-03, UC-10 | High | ENV-3M | Manual | Passed | §M3; Trúc Anh 18/12/2026, nhóm xác nhận lại 21/12/2026 |
| M3-03 | DESK | FR-DESK-03, BR-01, BR-02, BR-38, AC-04, UC-10 | High | ENV-3M | Manual | Passed | §M3; Trúc Anh 18/12/2026, nhóm xác nhận lại 21/12/2026 |
| M3-04 | DESK | FR-DESK-03, BR-13, BR-38, AC-04, UC-10 | High | ENV-3M | Manual | Passed | §M3; Trúc Anh 18/12/2026, nhóm xác nhận lại 21/12/2026 |
| M3-05 | DESK | FR-DESK-02, BR-07, UC-10 | High | ENV-3M | Manual | Passed | §M3; Trúc Anh 18/12/2026, nhóm xác nhận lại 21/12/2026 |
| M3-06 | LOAN | FR-LOAN-01, UC-19 | High | ENV-3M | Manual | Passed | §M3; Trúc Anh 18/12/2026, nhóm xác nhận lại 21/12/2026 |
| M3-07 | REN | FR-REN-01, BR-03, UC-12 | High | ENV-3M | Manual | Passed | §M3; Trúc Anh 18/12/2026, nhóm xác nhận lại 21/12/2026 |
| M3-08 | DESK | FR-DESK-04, BR-17, AC-04, UC-11 | High | ENV-3M | Manual | Passed | §M3; Trúc Anh 18/12/2026, nhóm xác nhận lại 21/12/2026 |
| M3-09 | DESK | FR-DESK-04, FR-DESK-05, BR-05, AC-06, AC-08, UC-11 | High | ENV-3M | Manual | Passed | §M3; Trúc Anh 18/12/2026, nhóm xác nhận lại 21/12/2026 |
| M3-10 | DESK | FR-DESK-06, BR-06, BR-18, AC-06, UC-11 | High | ENV-3M | Manual | Passed | §M3; Trúc Anh 18/12/2026, nhóm xác nhận lại 21/12/2026 |
| M3-11 | LOAN | FR-LOAN-03, BR-16, UC-19 | Medium | ENV-3M | Manual | Passed | §M3; Trúc Anh 18/12/2026, nhóm xác nhận lại 21/12/2026 |
| M3-12 | REN | FR-REN-01, BR-03, AC-03, UC-12 | High | ENV-3M | Manual | Passed | §M3; Trúc Anh 18/12/2026, nhóm xác nhận lại 21/12/2026 |
| M3-13 | DESK | FR-DESK-01, BR-05, BR-07, AC-03, UC-10 | High | ENV-3M | Manual | Passed | §M3; Trúc Anh 18/12/2026, nhóm xác nhận lại 21/12/2026 |
| M4-01 | BOOK | FR-BOOK-01, BR-08, UC-13 | High | ENV-3M | Manual | Passed | §M4; Trúc Anh 18/12/2026, nhóm xác nhận lại 21/12/2026 |
| M4-02 | BOOK | FR-BOOK-02, BR-20, UC-13 | High | ENV-3M | Manual | Passed | §M4; Trúc Anh 18/12/2026, nhóm xác nhận lại 21/12/2026 |
| M4-03 | BOOK | FR-BOOK-02, BR-20, UC-13 | High | ENV-3M | Manual | Passed | §M4; Trúc Anh 18/12/2026, nhóm xác nhận lại 21/12/2026 |
| M4-04 | BOOK | FR-BOOK-03, BR-19, UC-13 | High | ENV-3M | Manual | Passed | §M4; Trúc Anh 18/12/2026, nhóm xác nhận lại 21/12/2026 |
| M4-05 | BOOK | FR-BOOK-03, BR-19, UC-13 | High | ENV-3M | Manual | Passed | §M4; Trúc Anh 18/12/2026, nhóm xác nhận lại 21/12/2026 |
| M4-06 | BOOK | FR-BOOK-02, BR-20, UC-13 | High | ENV-3M | Manual | Passed | §M4; Trúc Anh 18/12/2026, nhóm xác nhận lại 21/12/2026 |
| M4-07 | USER | FR-USER-01, UC-04 | High | ENV-3M | Manual | Passed | §M4; Trúc Anh 18/12/2026, nhóm xác nhận lại 21/12/2026 |
| M4-08 | USER | FR-USER-02, BR-26, BR-27, BR-33, UC-04 | Medium | ENV-3M | Manual | Passed | §M4; Trúc Anh 18/12/2026, nhóm xác nhận lại 21/12/2026 |
| M4-09 | USER | FR-USER-04, BR-29, BR-30, UC-04 | High | ENV-3M | Manual | Passed | §M4; Trúc Anh 18/12/2026, nhóm xác nhận lại 21/12/2026 |
| M4-10 | USER | FR-USER-04, BR-29, BR-30, UC-04 | High | ENV-3M | Manual | Passed | §M4; Trúc Anh 18/12/2026, nhóm xác nhận lại 21/12/2026 |
| M4-11 | USER | FR-USER-04, BR-30, UC-04 | High | ENV-3M | Manual | Passed | §M4; Trúc Anh 18/12/2026, nhóm xác nhận lại 21/12/2026 |
| M4-12 | USER | FR-USER-03, BR-34, AC-03, UC-04 | Medium | ENV-3M | Manual | Passed | §M4; Trúc Anh 18/12/2026, nhóm xác nhận lại 21/12/2026 |
| M5-01 | DESK | FR-DESK-07, BR-16, UC-11 | High | ENV-3M | Manual | Passed | §M5; Trúc Anh 18/12/2026, nhóm xác nhận lại 21/12/2026 |
| M5-02 | DESK | FR-DESK-01, BR-16, UC-10 | High | ENV-3M | Manual | Passed | §M5; Trúc Anh 18/12/2026, nhóm xác nhận lại 21/12/2026 |
| M5-03 | REN | FR-REN-01, BR-03, UC-12 | High | ENV-3M | Manual | Passed | §M5; Trúc Anh 18/12/2026, nhóm xác nhận lại 21/12/2026 |
| M5-04 | CFG | FR-CFG-01, BR-01, BR-35, AC-07, UC-15 | High | ENV-3M | Manual | Passed | §M5; Trúc Anh 18/12/2026, nhóm xác nhận lại 21/12/2026 |
| M5-05 | CFG | FR-CFG-01, BR-01, BR-35, AC-03, AC-07, UC-15 | High | ENV-3M | Manual | Passed | §M5; Trúc Anh 18/12/2026, nhóm xác nhận lại 21/12/2026 |
| M5-06 | CFG | FR-CFG-02, BR-11, UC-15 | High | ENV-3M/Mailpit | Manual | Passed | §M5; Trúc Anh 18/12/2026, nhóm xác nhận lại 21/12/2026 |
| M5-07 | JOB | FR-RES-06, FR-JOB-01, BR-04, BR-09, BR-11, AC-04, UC-20 | High | ENV-3M/Mailpit | Manual | Passed | §M5; Trúc Anh 18/12/2026, nhóm xác nhận lại 21/12/2026 |
| M5-08 | CFG | FR-CFG-03, BR-36, UC-15 | Medium | ENV-3M | Manual | Passed | §M5; Trúc Anh 18/12/2026, nhóm xác nhận lại 21/12/2026 |
| E104-01 | AUTH | FR-AUTH-07, BR-11, BR-31, UC-03 | High | ENV-3M/Mailpit | Manual | Passed | §BE-104; Trúc Anh 18/12/2026, nhóm xác nhận lại 21/12/2026 |
| E104-02 | AUTH | FR-AUTH-07, BR-31, AC-09, UC-03 | High | ENV-3M/Mailpit | Manual | Passed | §BE-104; Trúc Anh 18/12/2026, nhóm xác nhận lại 21/12/2026 |
| E104-03 | AUTH | FR-AUTH-07, BR-31, AC-09, UC-03 | High | ENV-3M/Mailpit | Manual | Passed | §BE-104; Trúc Anh 18/12/2026, nhóm xác nhận lại 21/12/2026 |
| E210-01 | BOOK | FR-BOOK-04, BR-22, UC-13 | Medium | ENV-3M | Manual | Passed | §BE-210; Trúc Anh 18/12/2026, nhóm xác nhận lại 21/12/2026 |
| E210-02 | BOOK | FR-BOOK-04, BR-22, BR-45, UC-13 | Medium | ENV-3M | Manual | Passed | §BE-210; Trúc Anh 18/12/2026, nhóm xác nhận lại 21/12/2026 |
| E307-01 | RPT | FR-LOAN-04, FR-RPT-01, FR-RPT-02, BR-32, UC-14 | Medium | ENV-3M | Manual | Passed | §BE-307; Trúc Anh 18/12/2026, nhóm xác nhận lại 21/12/2026 |
| E307-02 | RPT | FR-RPT-03, FR-RPT-04, BR-32, UC-14 | High | ENV-3M | Manual | Passed | §BE-307; Trúc Anh 18/12/2026, nhóm xác nhận lại 21/12/2026 |
| E111-01 | NTF | FR-NTF-01, BR-11, BR-25, UC-17 | Medium | ENV-3M | Manual | Passed | §BE-111; Trúc Anh 18/12/2026, nhóm xác nhận lại 21/12/2026 |
| E111-02 | NTF | FR-NTF-02, BR-25, BR-40, UC-17 | Medium | ENV-3M | Manual | Passed | §BE-111; Trúc Anh 18/12/2026, nhóm xác nhận lại 21/12/2026 |
| E110-01 | AUTH | FR-AUTH-08, BR-37, UC-01 | Low | ENV-3M | Manual | Passed | §BE-110; Trúc Anh 18/12/2026, nhóm xác nhận lại 21/12/2026 |
| E110-02 | AUTH | FR-AUTH-08, BR-35, BR-37, UC-01 | Low | ENV-3M | Manual | Passed | §BE-110; Trúc Anh 18/12/2026, nhóm xác nhận lại 21/12/2026 |
| E208-01 | REV | FR-REV-02, BR-10, UC-09 | Medium | ENV-3M | Manual | Passed | §BE-208; Trúc Anh 18/12/2026, nhóm xác nhận lại 21/12/2026 |
| E208-02 | REV | FR-REV-01, FR-REV-02, BR-10, BR-24, UC-09 | Medium | ENV-3M | Manual | Passed | §BE-208; Trúc Anh 18/12/2026, nhóm xác nhận lại 21/12/2026 |
| E208-03 | REV | FR-REV-02, BR-24, BR-40, BR-45, UC-09 | Medium | ENV-3M | Manual | Passed | §BE-208; Trúc Anh 18/12/2026, nhóm xác nhận lại 21/12/2026 |
| X-01 | UI | FR-UI-03, NFR-01 | Medium | ENV-3M/ENV-4 | Manual | Passed | §X; Trúc Anh 18/12/2026, nhóm xác nhận lại 21/12/2026 |
| X-02 | SEC | FR-AUTH-05, FR-USER-03, BR-32, BR-34 | High | ENV-3M | Manual | Passed | §X; Trúc Anh 18/12/2026, nhóm xác nhận lại 21/12/2026 |
| X-03 | UI | FR-UI-01 | Low | ENV-4 | Manual | Passed | §X; Trúc Anh 18/12/2026, nhóm xác nhận lại 21/12/2026 |
| X-04 | AUTH | FR-AUTH-04 (hiện/ẩn mật khẩu) | Low | ENV-3M | Manual | Passed | §X bổ sung; nhóm chạy tay 21/12/2026 |
| X-05 | CAT | FR-CAT-06 | Low | ENV-3M | Manual | Passed | §X bổ sung; nhóm chạy tay 21/12/2026; logic lọc đã pass trong LogicHarness (`Phase8Tests`, nhóm Yêu thích) |
| X-06 | UI | FR-UI-02, BR-32 | Low | ENV-3M | Manual | Passed | §X bổ sung; nhóm chạy tay 21/12/2026; menu theo vai trò đã pass trong LogicHarness (`Phase7VmTests.Routes`) |
| X-07 | UI | FR-UI-04 | Low | ENV-3M | Manual | Passed | §X bổ sung; nhóm chạy tay 21/12/2026; `IsEmpty`/`IsFilteredEmpty` đã pass trong LogicHarness |
| X-08 | AUTH | FR-AUTH-04 (Ghi nhớ đăng nhập), DEF-02 | Low | ENV-3M | Manual | Passed | §X bổ sung; nhóm chạy tay 21/12/2026; logic cũng pass trong LogicHarness (`RememberLoginTests`, TR-20261221-04) |

## Case bổ sung theo §4.3 Test Plan

Kết quả gốc ghi nhận ở đợt `TR-20261221-03` (`TestResults/TR-03/api-tests.trx`) và tiếp tục được xác nhận chạy lại trên các đợt mới hơn (`TR-20261229-07`, `TR-20261230-08`) trong `TEST_REPORT.md`. Mỗi case chỉ được ghi
`Passed` khi test trong cột "Bằng chứng" đã chạy và pass trong TRX của đợt chạy,
và assertion của test kiểm đúng kết quả mong đợi của case (đã đối chiếu mã test,
không chỉ dựa vào tên). Cột "Phạm vi" nói rõ tầng đã kiểm: `API` (xUnit trên
PostgreSQL thật qua Testcontainers), `Domain` (unit test), `DB` (ràng buộc SQL),
`WPF` (chạy tay). Phần chưa kiểm ghi ở cột "Còn thiếu".

Sửa mã yêu cầu so với bản 1.0 (đối chiếu SRS §4, §8.5 và `ARCHITECTURE_DECISIONS.md`):
TC-AUTH-004/005 trước ghi BR-27 (chính sách mật khẩu), đúng là BR-41 + D-A3 (JWT 480
phút); TC-DATA-003/004 thuộc DR-09 (ValueType), TC-DATA-005 thuộc DR-10 (khoảng cấu
hình). DR-11 (Reviews) không thuộc nhóm TC-DATA.

| ID | FR / BR / AC | Tiền điều kiện và bước chính | Kết quả mong đợi | Kỹ thuật | Priority | Trạng thái | Phạm vi | Bằng chứng (test trong `api-tests.trx`, xác nhận từ TR-03 tới hiện hành) | Còn thiếu |
| --- | --- | --- | --- | --- | --- | --- | --- | --- | --- |
| TC-DESK-001 | BR-05, AC-08 | Trả sách đúng ngày `DueDate`. | `OverdueDays=0`, không có phạt. | BVA | High | Passed | API, Domain | `LoanReturnEndpointsTests.BE_303_FR_DESK_05_BR_09_AC_08_ReturnGoodOnDueDate_NoFine_RestoresCopyAndStock`; `LoanRulesTests.FR_DESK_05_BR_05_AC_08_ReturnOnDueDate_ZeroOverdueDays_NoFine` | WPF: nhóm xác nhận đạt khi chạy tay 21/12/2026 |
| TC-DESK-002 | BR-05, AC-08 | Trả sau `DueDate` đúng một ngày lịch. | Phạt = `FineRate × 1` cho mỗi bản. | BVA | High | Passed | Domain, API | `LoanRulesTests.FR_DESK_05_BR_05_AC_08_ReturnOneCalendarDayLate_IsExactlyOneFineRate`; `LoanReturnServiceTests.AC_06_BR_05_D_05_OverdueBoundary_VietnamCalendar_NoFineSameVnDay_OneDayFineNextVnDay` | WPF: nhóm xác nhận đạt khi chạy tay 21/12/2026 |
| TC-DESK-003 | BR-05, D-05 | Trả tại 23:59 giờ Asia/Ho_Chi_Minh. | Số ngày trễ tính theo ngày lịch, không theo 24 giờ tròn. | BVA | High | Passed | API (service + PostgreSQL) | `LoanReturnServiceTests.AC_06_BR_05_D_05_OverdueBoundary_VietnamCalendar_NoFineSameVnDay_OneDayFineNextVnDay` (DueDate 10/12 23:00 VN, trả 23:59 → 0 ngày, 0 đ) | — |
| TC-DESK-004 | BR-05, D-05 | Trả tại 00:01 của ngày kế tiếp. | Kết quả khác TC-DESK-003 đúng theo ngày lịch. | BVA | High | Passed | API (service + PostgreSQL), Domain | Cùng test trên (trả 11/12 00:01 VN → 1 ngày, 5.000 đ); `LoanRulesTests.BR_05_D_05_ReturnAt0030Vietnam_IsPreviousDayInUtc_ButStillNextDayLocal` | — |
| TC-AUTH-001 | BR-31, AC-09 | Nhập sai OTP lần thứ 4. | OTP vẫn còn hiệu lực; trả lỗi OTP không hợp lệ. | BVA | High | Passed | API | `ResetPasswordEndpointsTests.BR_31_FiveWrongAttemptsAcrossVerifyAndReset_InvalidatesOtp` (sau 4 lần sai: `400 INVALID_OTP`, `Attempts=4`, `ConsumedAt=null`) | — |
| TC-AUTH-002 | BR-31, AC-09 | Nhập sai OTP lần thứ 5, rồi thử OTP đúng cũ. | OTP bị vô hiệu; OTP đúng cũ bị từ chối. | State | High | Passed | API | Cùng test trên (lần 5: `ConsumedAt` có giá trị; OTP đúng bị từ chối ở cả verify và reset) | — |
| TC-AUTH-003 | BR-31, AC-09 | Yêu cầu OTP mới sau OTP bị vô hiệu. | OTP mới xác thực được; OTP cũ không dùng được. | State | High | Passed | API | `ResetPasswordEndpointsTests.FR_AUTH_07_BR_31_AC_09_NewOtpAfterFifthWrongAttempt_Verifies_OldOtpStaysRejected` (test mới đợt này) | — |
| TC-AUTH-004 | BR-41, D-A3 | Token còn hiệu lực ở phút 479 (thời hạn 480). | Endpoint cần xác thực vẫn chấp nhận. | BVA | High | Passed | API | `JwtAuthTests.BE_003_BR_41_D_A3_TokenIssued479MinutesAgo_IsStillAccepted` (test mới) | — |
| TC-AUTH-005 | BR-41, D-A3, D-14 | Token quá hạn ở phút 481. | Trả `401`; không được trả `403`. | BVA | High | Passed | API | `JwtAuthTests.BE_003_BR_41_TokenJustExpired_BeyondClockSkew_Returns401` | — |
| TC-AUTH-006 | FR-AUTH-09 ngoại phạm vi, D-A3 | Thử route refresh token. | Không có endpoint refresh; ghi nhận đúng phạm vi. | Negative | Low | Passed | API | `JwtAuthTests.FR_AUTH_09_D_A3_RefreshTokenRoute_DoesNotExist_Returns404` (3 route, có token hợp lệ → `404`; test mới) | — |
| TC-RES-001 | BR-15, AC-10 | Reader tạo đơn thứ hai khi đơn đầu `Pending`. | `409 DUPLICATE_RESERVATION`; tồn kho không đổi. | Decision table | High | Passed | API | `ReservationServiceTests.BR_15_AC_10_Create_DuplicateOpenReservation_DuplicateReservation_409(open: Pending)`; `ReservationEndpointsTests.BE_301_BR_15_DuplicateOpenReservation_Returns409_ClosedReservationAllowsNewOne` | WPF: nhóm xác nhận đạt khi chạy tay 21/12/2026 |
| TC-RES-002 | BR-15, AC-10 | Tạo lại khi đơn cũ `Confirmed`. | `409 DUPLICATE_RESERVATION`; tồn kho không đổi. | Decision table | High | Passed | API | `ReservationServiceTests.BR_15_AC_10_Create_DuplicateOpenReservation_DuplicateReservation_409(open: Confirmed)` | — |
| TC-RES-003 | BR-15 | Tạo lại sau đơn `Expired`. | Cho phép tạo đơn mới nếu còn bản. | Decision table | Medium | Passed | API | `ReservationServiceTests.BR_15_Create_AfterPreviousReservationClosed_IsAllowedAgain(closed: Expired)`; `ReservationEndpointsTests.BE_301_BR_04_BR_15_Create_OverdueReservationOfSameBook_WithoutAnyListCall_ExpiresItAndSucceeds` | — |
| TC-RES-004 | BR-15 | Tạo lại sau đơn `Cancelled` hoặc `Rejected`. | Cho phép tạo đơn mới nếu còn bản. | Decision table | Medium | Passed | API | `ReservationServiceTests.BR_15_Create_AfterPreviousReservationClosed_IsAllowedAgain(closed: Cancelled)` và `(closed: Rejected)` | — |
| TC-LOAN-001 | FR-LOAN-05, BR-17, AC-12 | Độc giả có phiếu quá hạn mở sách đang mượn. | Phạt tạm tính = ngày trễ × FineRate. | EP | High | Passed | API | `MyLoansAndFinesEndpointsTests.BE_304_BR_03_BR_17_D_05_CanRenewAndProvisionalOverdueFollowAllBusinessRules`; `LoanRulesTests.FR_DESK_04_BR_17_ProvisionalFine_IsOverdueDaysUntilNowTimesRate` | WPF: nhóm xác nhận đạt khi chạy tay 21/12/2026 |
| TC-LOAN-002 | FR-LOAN-05, BR-17 | Kiểm tra DB trước khi trả sách quá hạn. | Chưa tạo bản ghi Fine thực thu. | State | High | Passed | API, DB | `LoanReturnServiceTests.FR_DESK_04_BR_17_Preview_OverdueBorrowedLoan_ComputesProvisionalFine_WithoutMutatingStatusOrCreatingFine`; `LoanReturnEndpointsTests.BE_303_FR_DESK_04_BR_17_D_05_D_19_ByBarcode_VietnamCalendarBoundary_ReadOnlyDoesNotCreateFineOrMutateDb` | — |
| TC-LOAN-003 | FR-LOAN-05, BR-17 | Trả sách quá hạn. | Tạo khoản phạt đúng sau thao tác trả. | State | High | Passed | API | `LoanReturnEndpointsTests.BE_303_FR_DESK_05_07_BR_05_BR_16_BR_36_AC_06_ReturnGoodOverdue_CashCollected_CreatesPaidFineAndAudit`; `LoanReturnServiceTests.BR_17_PreviewAndReturn_AlreadyMarkedOverdueLoan_ComputesFineAndReturnsCleanly` | — |
| TC-DESK-005 | BR-07, BR-17 | Reader có phiếu `Overdue` mượn thêm sách. | Bị từ chối với mã lỗi nghiệp vụ đúng. | Decision table | High | Passed | API | `CreateLoansEndpointsTests.FR_DESK_01_BR_07_Create_OverdueLoan_Returns409`; `ReaderEligibilityEndpointsTests.BE_302_BR_07_BR_17_AC_03_ReaderWithOverdueLoan_Returns409Overdue`; `LoanServiceTests.FR_DESK_02_BR_07_D_04_Create_IneligibleReader_Is409_AndChangesNothing(why: OverdueLoan)` | WPF: nhóm xác nhận đạt khi chạy tay 21/12/2026 |
| TC-DESK-006 | BR-17, FR-JOB-01 | Đẩy hạn mượn qua SQL, kích hoạt job. | `Borrowed` chuyển `Overdue`. | State | High | Passed | API (job + PostgreSQL) | `CirculationJobsTests.BE_309_FR_JOB_01_BR_17_D_05_MarkOverdueLoans_VietnamCalendarBoundary_NotifiesReaderAndActiveLibrarians_IsIdempotent`; `CirculationJobsTests.BE_309_BR_38_MarkOverdueConcurrentWithReturn_NoDeadlock_EndsReturned` | — |
| TC-DESK-007 | BR-17, FR-JOB-01 | Sau job, xem reader/dashboard. | Hiện trạng quá hạn và phạt tạm tính nhất quán. | Integration | Medium | Passed | API | `DashboardEndpointsTests.BE_307_LibrarianDashboard_UsesVnDayBoundaries_AndIncludesUnmarkedOverdueAndLowStock`; `DashboardEndpointsTests.BE_307_ReaderDashboard_ReturnsOnlyReaderSection_AndMatchesDbData`; `MyLoansAndFinesEndpointsTests.BE_304_BR_03_BR_17_D_05_CanRenewAndProvisionalOverdueFollowAllBusinessRules` | WPF: nhóm xác nhận đạt khi chạy tay 21/12/2026 |
| TC-SEC-001 | AC-02, BR-41, D-14 | Gọi endpoint bảo vệ không có token. | `401`. | Decision table | High | Passed | API | `EndpointAuthorizationMatrixTests` (mọi endpoint bảo vệ, không token → 401); `JwtAuthTests` nhóm `BE_003_BR_41_*` | — |
| TC-SEC-002 | AC-02, BR-41, D-14 | Gọi endpoint bảo vệ bằng token hết hạn. | `401`. | Decision table | High | Passed | API | `EndpointAuthorizationMatrixTests.BR_41_EveryProtectedEndpoint_ExpiredToken_Returns401` (mọi endpoint); `JwtAuthTests.BE_003_BR_41_ExpiredToken_Returns401` | — |
| TC-SEC-003 | AC-02, BR-32, BR-42 | Reader gọi endpoint Admin/Librarian. | `403`, không làm đổi dữ liệu. | Decision table | High | Passed | API | `AccountStatusIntegrationTests.BE_003_BR_32_ActiveUser_WithWrongRole_Gets403_WithoutAccountLockedCode`; `AdminConfigWriteEndpointTests.FR_CFG_01_BR_32_Put_NonAdmin_Returns403_AndChangesNothing(role: Reader)` | — |
| TC-SEC-004 | AC-02, BR-29, D-27 | Tài khoản Locked dùng token/đăng nhập. | `403 ACCOUNT_LOCKED` theo contract áp dụng. | Decision table | High | Passed | API | `EndpointAuthorizationMatrixTests.BR_29_D_27_EveryProtectedEndpoint_LockedAccountWithAllowedRole_Returns403AccountLocked` (mọi endpoint × vai trò được phép) | — |
| TC-DATA-001 | DR-09, BR-25 | Ghi Notification level hợp lệ từng enum. | Chấp nhận tất cả giá trị hợp lệ. | EP | Medium | Passed | DB | `DataModelTests.DR_09_BR_25_NotificationLevel_EveryEnumValue_IsAccepted` (Info/Success/Warning/Error; test mới) | — |
| TC-DATA-002 | DR-09, BR-25 | Ghi Notification level ngoài enum. | Bị từ chối, không ghi DB. | EP | Medium | Passed | DB | `DataModelTests.DR_09_BR_25_NotificationLevel_OutsideEnum_IsRejected_AndNothingIsWritten` (`Critical`, `info`, chuỗi rỗng → 23514; test mới) | — |
| TC-DATA-003 | DR-09, BR-35 | Ghi cấu hình đúng kiểu giá trị. | Đọc lại đúng kiểu/giá trị. | EP | Medium | Passed | DB | `DataModelTests.DR_09_BR_35_SystemConfig_ValueOfTheRightType_IsStoredAndReadBack` (test mới) | Ghi chú: schema không có cột `ValueType`; kiểu được ép bằng `jsonb_typeof` theo từng khóa (SRS đã sửa theo D-19, ngoại lệ E-02 đã đóng) |
| TC-DATA-004 | DR-09, BR-35 | Ghi cấu hình sai kiểu giá trị. | Bị CHECK constraint chặn. | EP | Medium | Passed | DB | `DataModelTests.DR_09_BR_35_SystemConfig_ValueOfTheWrongType_IsRejectedByCheckConstraint` (test mới) | Như trên |
| TC-DATA-005 | DR-10, BR-35 | Thử giá trị cấu hình tại biên thấp/cao và ngoài biên. | Chỉ khoảng hợp lệ được lưu. | BVA | Medium | Passed | API, DB | `AdminConfigWriteEndpointTests.BR_35_PutBusiness_RangeBoundaries_Accepted`; `BR_35_PutBusiness_AboveSrsRange_Returns400_WithFieldError_AndChangesNothing`; `UC_15_E1_PutBusiness_NotPositive_Returns400_WithFieldErrors` (0/âm → 400); `DataModelTests.BE_002_BR_35_BusinessParametersMustBePositiveNumbers` | — (SRS DR-10 đã sửa thành FineRate > 0 theo D-19, ngoại lệ E-01 đã đóng) |
| TC-NTF-001 | FR-AUTH-07, FR-NTF-03, BR-11 | Yêu cầu OTP khi SMTP/outbox hoạt động. | Có một bản ghi `email_outbox`, nội dung không lộ OTP ngoài email. | Integration | High | Passed | API | `ForgotPasswordEndpointTests.FR_AUTH_07_BR_31_ForgotPassword_ExistingEmail_ReturnsEmpty200_StoresHashedOtpWith5MinTtl_AndQueuesOutboxEmail` | — |
| TC-NTF-002 | FR-NTF-01…03, BR-11 | Tạo thông báo nghiệp vụ rồi chạy dispatcher/Mailpit. | Mailpit nhận đúng người nhận/chủ đề/nội dung cần thiết. | Integration | Medium | Passed | API (2 chặng) | Chặng 1 nghiệp vụ → outbox → SMTP: `CirculationJobsTests.BE_309_FR_RES_06_BR_04_BR_09_ExpireReservations_RestoresStock_CreatesNotificationAndEmail_IsIdempotent`, `EmailOutboxDispatcherTests.FR_NTF_03_D_29_Dispatch_SendsPendingEmail_MarksSent_AndClearsBody` (SMTP giả); chặng 2 SMTP → Mailpit thật: `MailpitDeliveryTests.FR_NTF_03_BE_009_Send_DeliversToMailpit_WithVietnameseSubjectAndBody` | Chuỗi API + Mailpit của `docker compose`: nhóm xác nhận đạt khi chạy tay 21/12/2026 |
| TC-NTF-003 | FR-NTF-03, BR-11, D-29 | SMTP lỗi trong lúc phát thư. | Lỗi được lưu/đánh dấu; transaction nghiệp vụ không rollback sai. | EP | High | Passed | API | `EmailOutboxDispatcherTests.BR_11_D_29_BusinessTransaction_Succeeds_WhileSmtpDown_ThenEmailIsSentLater`; `EmailOutboxDispatcherTests.D_29_Dispatch_SmtpDown_SchedulesRetry_WithBackoff_AndKeepsBody` | — |

Tổng: 32 Passed, 0 Failed, 0 Blocked, 0 Not Executed ở tầng API/Domain/DB.
Phần WPF trong cột "Còn thiếu" (TC-DESK-001/002/005/007, TC-RES-001, TC-LOAN-001)
và chuỗi Mailpit đầu-cuối của TC-NTF-002 được nhóm báo đạt khi chạy tay ngày
21/12/2026; Claude Code không chạy WPF trong đợt này.

## Quy tắc cập nhật

1. Mỗi lần chạy ghi SHA, ngày, môi trường, người chạy và liên kết bằng chứng vào
   `docs/TEST_REPORT.md`.
2. Case API phải ghi rõ HTTP status và `ApiError.Code`; case sở hữu dữ liệu phải
   có kiểm tra truy cập chéo.
3. Case bị chặn không được xóa; chuyển `Blocked` và nêu nguyên nhân có thể tái lập.
