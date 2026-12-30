| ĐẠI HỌC QUỐC GIA THÀNH PHỐ HỒ CHÍ MINH TRƯỜNG ĐẠI HỌC CÔNG NGHỆ THÔNG TIN MÔN: KIỂM CHỨNG PHẦN MỀM TEST SPECIFICATION *Project: LIBERO – Online Library Management System (LMS)*  GVHD: NGUYỄN THỊ THANH TRÚC Nhóm sinh viên thực hiện: 24520085 – Bùi Hồ Trúc Anh 24520638 – Bùi Thị Thu Hương 24520812 – Đỗ Đăng Khoa 24520675 – Nguyễn Gia Huy Tp. Hồ Chí Minh, Tháng 12/2026 |
| --- |

**Mục Lục**

**1. Tổng quan**	**3**

**2. Đối tượng kiểm thử**	**3**

**3. Chức năng cần kiểm thử**	**3**

**4. Điều kiện và cách tiếp cận theo khu vực**	**4**

**5. Kỹ thuật thiết kế và lý do áp dụng**	**11**

5.1. Lớp tương đương và biên (chọn lọc)	11

**6. Bảng quyết định và mô hình trạng thái**	**12**

6.1. Điều kiện mượn tại quầy (BR-07, BR-12) – DT-BORROW	12

6.2. Ma trận RBAC (BR-32) – DT-RBAC	12

6.3. Gia hạn (BR-03) – DT-RENEW	13

6.4. Chuyển trạng thái đơn đặt giữ – STT-RES	13

**7. Độ phủ kiểm thử**	**14**

**8. Yêu cầu môi trường**	**14**

**9. Yêu cầu dữ liệu test**	**15**

**10. Cách thực thi**	**15**

**11. Bằng chứng kỳ vọng**	**16**

**12. Phụ thuộc và hạn chế**	**17**

# 1. Tổng quan

Tài liệu xác định **kiểm thử cái gì** và **tiếp cận từng khu vực ra sao**. Bước chi tiết và kết quả mong đợi nằm ở TEST_CASE_WORKBOOK.md. Thuật ngữ và mã theo SRS (FR/DR/NFR/AC), Business Rules (BR-xx), Use Case (UC-xx).

# 2. Đối tượng kiểm thử

Đối tượng kiểm thử bao gồm 20 Use Case (UC-01 đến UC-20), các yêu cầu chức năng, yêu cầu dữ liệu, yêu cầu phi chức năng, tiêu chí chấp nhận và quy tắc nghiệp vụ có liên quan.

Phạm vi được chia thành 19 module kiểm thử. Mỗi module có một mã tiền tố riêng để phân loại và truy vết test case, ví dụ AUTH, CAT, RES, DESK và SEC.

Ngoài kiểm thử chức năng theo từng Use Case, các module SEC, DATA, UI và NFR thực hiện kiểm thử xuyên suốt nhằm đánh giá bảo mật, phân quyền, toàn vẹn dữ liệu, tính nhất quán giao diện và các thuộc tính chất lượng của hệ thống.

# 3. Chức năng cần kiểm thử

| **Module** | **Đối tượng** | **Yêu cầu (FR/DR/NFR/AC)** | **Use case** | **Business rule** | **Số TC** |
| --- | --- | --- | --- | --- | --- |
| AUTH | Xác thực & Đăng ký | AC-09, FR-AUTH-01, FR-AUTH-02, FR-AUTH-03, FR-AUTH-04, FR-AUTH-05, FR-AUTH-06, FR-AUTH-07, FR-AUTH-08 | UC-01, UC-02, UC-03 | BR-11, BR-26, BR-27, BR-29, BR-31, BR-32, BR-35, BR-37, BR-41 | 20 |
| ACC | Hồ sơ & Mật khẩu cá nhân | FR-ACC-01, FR-ACC-02 | UC-18 | BR-27 | 4 |
| USER | Quản lý người dùng | AC-03, FR-USER-01, FR-USER-02, FR-USER-03, FR-USER-04 | UC-04 | BR-26, BR-27, BR-29, BR-30, BR-33, BR-34 | 6 |
| CAT | Danh mục & Chi tiết sách | FR-CAT-01, FR-CAT-02, FR-CAT-03, FR-CAT-04, FR-CAT-05, FR-CAT-06 | UC-05, UC-06 | BR-08 | 5 |
| RES | Đặt giữ sách | AC-04, AC-10, FR-RES-01, FR-RES-02, FR-RES-03, FR-RES-04, FR-RES-05, FR-RES-06 | UC-06, UC-07, UC-16 | BR-04, BR-09, BR-11, BR-14, BR-15, BR-39 | 13 |
| WISH | Yêu thích | FR-WISH-01, FR-WISH-02 | UC-08 | BR-40 | 1 |
| REV | Đánh giá sách | FR-REV-01, FR-REV-02 | UC-09 | BR-10, BR-24, BR-40, BR-45 | 3 |
| LOAN | Theo dõi mượn của Độc giả | AC-12, FR-LOAN-01, FR-LOAN-02, FR-LOAN-03, FR-LOAN-04, FR-LOAN-05 | UC-19 | BR-16, BR-17 | 5 |
| REN | Gia hạn | AC-03, FR-REN-01 | UC-12 | BR-03 | 3 |
| DESK | Mượn/Trả tại quầy | AC-03, AC-04, AC-06, AC-08, FR-DESK-01, FR-DESK-02, FR-DESK-03 (không gồm in phiếu), FR-DESK-04, FR-DESK-05, FR-DESK-06, FR-DESK-07 (không gồm in biên nhận), FR-JOB-01 | UC-10, UC-11 | BR-01, BR-02, BR-05, BR-06, BR-07, BR-12, BR-13, BR-16, BR-17, BR-18, BR-29, BR-38 | 18 |
| BOOK | Quản lý sách & Kho | FR-BOOK-01, FR-BOOK-02, FR-BOOK-03, FR-BOOK-04, FR-BOOK-05, FR-BOOK-07 (chỉ xuất CSV), FR-BOOK-08 | UC-13 | BR-08, BR-19, BR-20, BR-22, BR-45 | 8 |
| RPT | Báo cáo & Dashboard | FR-LOAN-04, FR-RPT-01, FR-RPT-02, FR-RPT-03, FR-RPT-04, FR-RPT-05 (chỉ xuất CSV) | UC-14 | BR-32 | 2 |
| CFG | Cấu hình hệ thống & Audit Log | AC-03, AC-07, FR-CFG-01, FR-CFG-02, FR-CFG-03 | UC-15 | BR-01, BR-11, BR-35, BR-36 | 4 |
| NTF | Thông báo | FR-AUTH-07, FR-NTF-01, FR-NTF-02, FR-NTF-03 | UC-17 | BR-11, BR-25, BR-40 | 5 |
| JOB | Tác vụ nền theo lịch | AC-04, FR-JOB-01, FR-RES-06 | UC-20 | BR-04, BR-09, BR-11 | 1 |
| SEC | Bảo mật & Phân quyền (RBAC) | AC-02, FR-AUTH-05, FR-USER-03, NFR-05, NFR-06 | UC-01 / xuyên suốt | BR-29, BR-32, BR-34, BR-41, BR-42 | 5 |
| DATA | Toàn vẹn dữ liệu & Giao dịch | DR-01, DR-02, DR-03, DR-04, DR-05, DR-06, DR-07, DR-08, DR-09, DR-10, DR-11 | xuyên suốt | BR-25, BR-35, BR-38, BR-39, BR-40 | 5 |
| UI | Giao diện chung | FR-UI-01, FR-UI-02, FR-UI-03, FR-UI-04, NFR-01 | UC-01 / xuyên suốt | BR-32 | 4 |
| NFR | Phi chức năng | NFR-01…NFR-06, NFR-08, NFR-11…NFR-14 (NFR-07, NFR-09, NFR-10 ngoài phạm vi) | xuyên suốt | – | 0 (không có TC trong workbook; xem mục 7.2) |

Cột yêu cầu và business rule lấy từ TEST_CASE_WORKBOOK.md, bổ sung FR theo Test Plan 2.3 mục 4.1. Một yêu cầu trong bảng có thể được kiểm bằng test tự động thay vì test case của chính module đó (xem RTM). Không xuất hiện trong bảng vì RTM chỉ gắn với test tự động: BR-21, BR-28, BR-43, BR-44.

**Tổng phạm vi: 19 module, 112 test case (80 thủ công và 32 bổ sung), bao phủ 20 Use Case. Số test case theo module được nêu trong bảng trên và được quản lý trong TEST_CASE_WORKBOOK.md.**

# 4. Điều kiện và cách tiếp cận theo khu vực

Trạng thái thực thi được ghi riêng cho từng module theo TEST_CASE_WORKBOOK.md. Tại thời điểm lập tài liệu, 112 test case trong workbook đều ở trạng thái Passed (80 ca thủ công chạy 18–21/12/2026, 32 ca bổ sung theo đợt TR-20261221-03). Module NFR không có test case trong workbook (xem mục 7.2). Dữ liệu dùng bộ seed `database/dev-seed/0001_dev_seed.sql`: Độc giả 22520001, 22520002, tài khoản bị khóa 22520003, Thủ thư NV0007, Admin AD0001.

**AUTH – Xác thực ****&**** Đăng ký**

| **Nội dung** | **Mô tả** |
| --- | --- |
| Mục tiêu | Kiểm tra đăng nhập, khóa tài khoản, giờ mở cửa, đăng ký, khôi phục OTP. |
| Điều kiện kiểm thử | Thông tin đúng/sai, sai 4 và 5 lần, tuổi OTP 4:59/5:00, mật khẩu 7/8, trùng dữ liệu, ô trống. |
| Kỹ thuật | EP, BVA, chuyển trạng thái (bộ đếm), use case |
| Dữ liệu | 22520001, 22520003 (bị khóa), AD0001; đồng hồ; SMTP thử nghiệm |
| Kết quả mong đợi | Thông báo đúng UC-01..03; trạng thái theo BR-28/29/31. |
| Phụ thuộc | API; CSDL (bộ đếm); SMTP (OTP) |
| Tình trạng sẵn sàng thực thi | Passed 20/20 (TEST_CASE_WORKBOOK.md), không có Blocked. |

**ACC – Hồ sơ ****&**** Mật khẩu cá nhân**

| **Nội dung** | **Mô tả** |
| --- | --- |
| Mục tiêu | Kiểm tra cập nhật hồ sơ, đổi mật khẩu. |
| Điều kiện kiểm thử | Số điện thoại hợp lệ/không, mật khẩu hiện tại đúng/sai, độ dài 7/8. Email không đổi được trên giao diện. |
| Kỹ thuật | EP, BVA |
| Dữ liệu | 22520001, NV0007 |
| Kết quả mong đợi | 'Đã cập nhật hồ sơ' / 'Đã lưu hồ sơ' (nhân viên), 'Đã đổi mật khẩu'; lỗi nếu sai. |
| Phụ thuộc | API; CSDL |
| Tình trạng sẵn sàng thực thi | Passed 4/4 (TEST_CASE_WORKBOOK.md), không có Blocked. |

**USER – Quản lý người dùng**

| **Nội dung** | **Mô tả** |
| --- | --- |
| Mục tiêu | Kiểm tra quản lý tài khoản của Admin. |
| Điều kiện kiểm thử | Lọc, tạo theo vai trò, trùng, mật khẩu tạm 7/8, khóa/mở khóa, tự khóa. |
| Kỹ thuật | EP, BVA, chuyển trạng thái Active↔Locked |
| Dữ liệu | AD0001 và các tài khoản dev-seed |
| Kết quả mong đợi | Tiền tố 22/NV/AD; thông báo theo UC-04. |
| Phụ thuộc | API; CSDL; SMTP (tùy chọn) |
| Tình trạng sẵn sàng thực thi | Passed 6/6 (TEST_CASE_WORKBOOK.md), không có Blocked. |

**CAT – Danh mục ****&**** Chi tiết sách**

| **Nội dung** | **Mô tả** |
| --- | --- |
| Mục tiêu | Kiểm tra tìm kiếm, lọc, phân trang, nhãn trạng thái, chi tiết. |
| Điều kiện kiểm thử | Từ khóa (hoa/thường, dấu, gạch ISBN), 4/8/24 dòng, N = 4/3/1/0. |
| Kỹ thuật | EP, BVA, use case |
| Dữ liệu | Đầu sách dev-seed (12 cuốn; thêm 0002_extra_books.sql khi cần dữ liệu lớn) |
| Kết quả mong đợi | Nhãn theo BR-08; số kết quả đúng. |
| Phụ thuộc | UI/API; CSDL khi tính lại |
| Tình trạng sẵn sàng thực thi | Passed 5/5 (TEST_CASE_WORKBOOK.md), không có Blocked. |

**RES – Đặt giữ sách**

| **Nội dung** | **Mô tả** |
| --- | --- |
| Mục tiêu | Kiểm tra vòng đời đặt giữ và tranh chấp đồng thời. |
| Điều kiện kiểm thử | Điều kiện BR-15, bản cuối, hết hạn, đổi trạng thái. |
| Kỹ thuật | Bảng quyết định (BR-15), chuyển trạng thái (STT-RES), BVA (72 giờ), đoán lỗi |
| Dữ liệu | 22520001, 22520002, 22520003; đầu sách dev-seed |
| Kết quả mong đợi | Pending→Confirmed/Rejected/Cancelled/Expired; N nhất quán; 409 khi xung đột. |
| Phụ thuộc | API; CSDL (khóa); SMTP |
| Tình trạng sẵn sàng thực thi | Passed 13/13 (TEST_CASE_WORKBOOK.md), không có Blocked. |

**WISH – Yêu thích**

| **Nội dung** | **Mô tả** |
| --- | --- |
| Mục tiêu | Kiểm tra thêm/bỏ/xem yêu thích. |
| Điều kiện kiểm thử | Mới, trùng, rỗng. |
| Kỹ thuật | EP, use case |
| Dữ liệu | 22520001 |
| Kết quả mong đợi | Một dòng (UserId, BookId). |
| Phụ thuộc | API; CSDL |
| Tình trạng sẵn sàng thực thi | Passed 1/1 (TEST_CASE_WORKBOOK.md), không có Blocked. |

**REV – Đánh giá sách**

| **Nội dung** | **Mô tả** |
| --- | --- |
| Mục tiêu | Kiểm tra điều kiện và ràng buộc đánh giá. |
| Điều kiện kiểm thử | Đã trả/chưa, sao 0/1/5/6, nhận xét 0/1000/1001. |
| Kỹ thuật | EP, BVA, bảng quyết định (BR-10) |
| Dữ liệu | 22520001, 22520002 |
| Kết quả mong đợi | Điểm trung bình tính lại. |
| Phụ thuộc | API; CSDL |
| Tình trạng sẵn sàng thực thi | Passed 3/3 (TEST_CASE_WORKBOOK.md), không có Blocked. |

**LOAN – Theo dõi mượn của Độc giả**

| **Nội dung** | **Mô tả** |
| --- | --- |
| Mục tiêu | Kiểm tra trang chủ và các tab mượn của Độc giả. |
| Điều kiện kiểm thử | Đang mượn/quá hạn/lịch sử/phạt/rỗng. |
| Kỹ thuật | Use case, trạng thái |
| Dữ liệu | 22520001, 22520002; phiếu quá hạn tạo bằng SQL hỗ trợ |
| Kết quả mong đợi | Trường theo UC-19. |
| Phụ thuộc | API |
| Tình trạng sẵn sàng thực thi | Passed 5/5 (TEST_CASE_WORKBOOK.md), không có Blocked. |

**REN – Gia hạn**

| **Nội dung** | **Mô tả** |
| --- | --- |
| Mục tiêu | Kiểm tra quy tắc gia hạn. |
| Điều kiện kiểm thử | RenewCount 0/1, hôm nay = hạn / hạn+1, nợ phạt, có người đặt giữ. |
| Kỹ thuật | Bảng quyết định (BR-03), BVA |
| Dữ liệu | Phiếu mượn tạo tại quầy; phiếu quá hạn tạo bằng SQL hỗ trợ |
| Kết quả mong đợi | Nếu đủ điều kiện: ngày đến hạn được cộng thêm 7 ngày và RenewCount tăng lên 1. Nếu không đủ điều kiện: yêu cầu bị từ chối, dữ liệu không thay đổi; mã HTTP và thông báo lỗi được đối chiếu theo đặc tả API tương ứng. |
| Phụ thuộc | API; CSDL |
| Tình trạng sẵn sàng thực thi | Passed 3/3 (TEST_CASE_WORKBOOK.md), không có Blocked. |

**DESK – Mượn/Trả tại quầy**

| **Nội dung** | **Mô tả** |
| --- | --- |
| Mục tiêu | Kiểm tra mượn/trả tại quầy, phạt, đền bù. |
| Điều kiện kiểm thử | Điều kiện thẻ, hạn mức 5, trễ 0/1/3 ngày, Hỏng/Mất, có/không thu tiền. |
| Kỹ thuật | Bảng quyết định (BR-07, tiền trả), BVA, trạng thái, use case, chèn lỗi |
| Dữ liệu | Độc giả và mã vạch bản sao của dev-seed (ví dụ LB-B002-1) |
| Kết quả mong đợi | Thời hạn mượn 14 ngày; tiền phạt 5.000 đồng/ngày quá hạn. Tiền đền bù được tính theo công thức giá sách + 20.000 đồng. Ví dụ: sách có giá 100.000 đồng thì tiền đền bù là 120.000 đồng. Trạng thái bản sao sách được cập nhật theo quy tắc xử lý sách hỏng/mất. |
| Phụ thuộc | API; CSDL |
| Tình trạng sẵn sàng thực thi | Passed 18/18 (TEST_CASE_WORKBOOK.md), không có Blocked. |

**BOOK – Quản lý sách ****&**** Kho**

| **Nội dung** | **Mô tả** |
| --- | --- |
| Mục tiêu | Kiểm tra kho sách, thêm/sửa, nhập bản sao, tra cứu ISBN, ảnh bìa, xuất CSV, xóa mềm. |
| Điều kiện kiểm thử | ISBN trùng/sai định dạng, trường bắt buộc, barcode liên tiếp và trùng, biên dung lượng ảnh bìa. |
| Kỹ thuật | EP, BVA, bảng quyết định, use case |
| Dữ liệu | Đầu sách dev-seed, tệp ảnh bìa mẫu |
| Kết quả mong đợi | Tổng/khả dụng tính lại; barcode liên tiếp. |
| Phụ thuộc | API; CSDL |
| Tình trạng sẵn sàng thực thi | Passed 8/8 (TEST_CASE_WORKBOOK.md), không có Blocked. |

**RPT – Báo cáo ****&**** Dashboard**

| **Nội dung** | **Mô tả** |
| --- | --- |
| Mục tiêu | Kiểm tra dashboard, kỳ báo cáo, KPI, xuất CSV. |
| Điều kiện kiểm thử | 3 tháng / 6 tháng / năm nay, kỳ rỗng, lỗi ghi tệp. |
| Kỹ thuật | EP, use case |
| Dữ liệu | Lịch sử seed |
| Kết quả mong đợi | Giá trị bằng dữ liệu seed. |
| Phụ thuộc | API; CSDL |
| Tình trạng sẵn sàng thực thi | Passed 2/2 (TEST_CASE_WORKBOOK.md), không có Blocked. |

**CFG – Cấu hình hệ thống ****&**** Audit Log**

| **Nội dung** | **Mô tả** |
| --- | --- |
| Mục tiêu | Kiểm tra tham số, SMTP, audit log. |
| Điều kiện kiểm thử | Giá trị hợp lệ/không, không hồi tố, bất biến. |
| Kỹ thuật | EP, BVA, trạng thái |
| Dữ liệu | AD0001 |
| Kết quả mong đợi | Áp dụng cho giao dịch kế tiếp (AC-07). |
| Phụ thuộc | API; CSDL; SMTP |
| Tình trạng sẵn sàng thực thi | Passed 4/4 (TEST_CASE_WORKBOOK.md), không có Blocked. |

**NTF – Thông báo**

| **Nội dung** | **Mô tả** |
| --- | --- |
| Mục tiêu | Kiểm tra chuông, ngăn thông báo, trạng thái đọc. |
| Điều kiện kiểm thử | Chưa đọc/đã đọc, mức, rỗng. |
| Kỹ thuật | EP, use case |
| Dữ liệu | 3 chưa đọc + 2 đã đọc |
| Kết quả mong đợi | Số lượng và điều hướng theo UC-17. |
| Phụ thuộc | UI/API |
| Tình trạng sẵn sàng thực thi | Passed 5/5 (TEST_CASE_WORKBOOK.md), không có Blocked. |

**JOB – Tác vụ nền theo lịch**

| **Nội dung** | **Mô tả** |
| --- | --- |
| Mục tiêu | Kiểm tra tác vụ nền. |
| Điều kiện kiểm thử | 71:59 và 72:01 giờ, 12 giờ, 2 ngày, ngày đến hạn và hôm sau, lỗi SMTP. |
| Kỹ thuật | BVA, trạng thái, đoán lỗi |
| Dữ liệu | Đồng hồ, SMTP giả |
| Kết quả mong đợi | Theo UC-20. |
| Phụ thuộc | Scheduler; SMTP; CSDL |
| Tình trạng sẵn sàng thực thi | Passed 1/1 (TEST_CASE_WORKBOOK.md), không có Blocked. |

**SEC – Bảo mật ****&**** Phân quyền (RBAC)**

| **Nội dung** | **Mô tả** |
| --- | --- |
| Mục tiêu | Kiểm tra RBAC, 401/403/404/409/400, băm mật khẩu. |
| Điều kiện kiểm thử | Vai trò × chức năng, thiếu/sửa token, IDOR. |
| Kỹ thuật | Bảng quyết định DT-RBAC, đoán lỗi (IDOR, JWT bị sửa – có căn cứ NFR-06) |
| Dữ liệu | 3 JWT |
| Kết quả mong đợi | Theo BR-32/41/42. |
| Phụ thuộc | API; CSDL |
| Tình trạng sẵn sàng thực thi | Passed 5/5 (TEST_CASE_WORKBOOK.md), không có Blocked. |

**DATA – Toàn vẹn dữ liệu ****&**** Giao dịch**

| **Nội dung** | **Mô tả** |
| --- | --- |
| Mục tiêu | Kiểm tra ràng buộc và tính nguyên tử. |
| Điều kiện kiểm thử | Vi phạm DR-01..11 bằng cách bỏ qua API; chèn lỗi. |
| Kỹ thuật | BVA, trạng thái, đoán lỗi |
| Dữ liệu | Truy cập CSDL |
| Kết quả mong đợi | Vi phạm ràng buộc bị từ chối; rollback. |
| Phụ thuộc | CSDL; hook |
| Tình trạng sẵn sàng thực thi | Passed 5/5 (TEST_CASE_WORKBOOK.md), không có Blocked. |

**UI – Giao diện chung**

| **Nội dung** | **Mô tả** |
| --- | --- |
| Mục tiêu | Kiểm tra khung ứng dụng, giao diện sáng/tối, toast, trạng thái rỗng, ngôn ngữ. |
| Điều kiện kiểm thử | Mọi vai trò. |
| Kỹ thuật | Use case, rà soát |
| Dữ liệu | Mọi màn hình |
| Kết quả mong đợi | Theo mục giao diện SRS. |
| Phụ thuộc | Client |
| Tình trạng sẵn sàng thực thi | Passed 4/4 (TEST_CASE_WORKBOOK.md), không có Blocked. |

**NFR – Phi chức năng**

| **Nội dung** | **Mô tả** |
| --- | --- |
| Mục tiêu | Kiểm tra hiệu năng, mở rộng, độ tin cậy, kiến trúc. |
| Điều kiện kiểm thử | Thời gian, 50–100 người dùng, 700 tài khoản. |
| Kỹ thuật | Đo tải, rà soát |
| Dữ liệu | Dữ liệu lớn |
| Kết quả mong đợi | Theo các NFR trong phạm vi (NFR-01..06, 08, 11..14). |
| Phụ thuộc | Môi trường tải; repo |
| Tình trạng sẵn sàng thực thi | Không có test case trong workbook. NFR-02, 03, 04 đã đo bằng k6 (PERFORMANCE_REPORT.md); NFR-01 gắn với ca X-01 nhưng chưa đo thời gian chuyển màn hình. |

# 5. Kỹ thuật thiết kế và lý do áp dụng

| **Kỹ thuật** | **Áp dụng ở** | **Lý do** |
| --- | --- | --- |
| Phân vùng tương đương (EP) | Định dạng email, loại định danh, thể loại, loại file, vai trò | Lớp đầu vào cho kết quả khác nhau |
| Giá trị biên (BVA) | Mật khẩu 7/8, khóa 4/5, OTP 4:59/5:01, N = 4/3/1/0, hạn mức 5, trễ 0/1 ngày, gia hạn đúng hạn, dung lượng ảnh, sao/nhận xét, giờ mở cửa, 72 giờ | Ngưỡng số trong BR |
| Bảng quyết định | BR-07 điều kiện mượn, BR-03 gia hạn, BR-15 đặt giữ, tiền trả sách, RBAC | Nhiều điều kiện tác động lẫn nhau |
| Chuyển trạng thái | Đặt giữ, phiếu mượn, người dùng, bộ đếm đăng nhập | Tập trạng thái DR-08 |
| Use case | Luồng chính/phụ/ngoại lệ UC-01..20 | Nguồn thông báo mong đợi |
| Đoán lỗi (Error Guessing) | Dữ liệu cũ (stale data), truy cập trái phép qua IDOR, JWT bị sửa đổi, gửi yêu cầu trùng lặp | Bổ trợ kiểm thử dựa trên rủi ro bảo mật và tính nhất quán dữ liệu có liên quan đến NFR-06, BR-38 và BR-39. Các tình huống không được quy định trực tiếp trong SRS cần được ghi nhận là kiểm thử bổ sung, không tự xem là tiêu chí chấp nhận chính thức. |

**Kỹ thuật không áp dụng trong phạm vi hiện tại:**

- Pairwise Testing: chưa xác định được nhóm tham số có không gian tổ hợp đủ lớn để việc áp dụng mang lại lợi ích rõ rệt.

- Model-Based Testing: chưa có mô hình hành vi hoặc mô hình trạng thái được phê duyệt làm cơ sở sinh test case. Các bảng trạng thái trong tài liệu này chỉ phục vụ thiết kế một số trường hợp kiểm thử cụ thể.

## 5.1. Lớp tương đương và biên (chọn lọc)

| **Đầu vào** | **Lớp hợp lệ** | **Lớp không hợp lệ** | **Giá trị biên** |
| --- | --- | --- | --- |
| Độ dài mật khẩu (BR-27) | ≥ 8 ký tự | ≤ 7, trống, null, không khớp | 7 / 8 |
| Số lần đăng nhập sai liên tiếp (BR-28) | 0–4 | ≥ 5 → Locked | 4 / 5 |
| Tuổi OTP (BR-31) | < 5 phút, chưa dùng, 6 số | ≥ 5 phút, đã dùng, sai, ≠ 6 số | 4:59 / 5:00 (đúng 5:00 là hết hạn) |
| Số bản khả dụng N (BR-08) | N>3 / 1..3 / 0 | N<0 | 4/3, 1/0 |
| Số sách mỗi độc giả (BR-01/12) | 1..5 tính cả đang mượn | > 5 | 5 / 6 |
| Ngày trễ (BR-05) | 0 → 0 ₫; n → n×5.000 | âm (không xảy ra) | 0 / 1 |
| Ảnh bìa (BR-22) | JPG/PNG/WEBP ≤ 5 MB (5.242.880 byte) | khác định dạng, > 5 MB | 5.242.880 / 5.242.881 byte |
| Số sao (DR-05) | 1–5 | 0, 6 | 0/1, 5/6 |
| Nhận xét (BR-24) | 1–1.000 ký tự | trống, 1.001 | 1.000 / 1.001 |
| Tuổi đơn giữ (BR-04) | ≤ 72 giờ (đúng 72:00 còn hiệu lực) | > 72 giờ → Expired | 72:00 / 72:01 |

# 6. Bảng quyết định và mô hình trạng thái

## 6.1. Điều kiện mượn tại quầy (BR-07, BR-12) – DT-BORROW

| **Luật** | **Active** | **Không nợ phạt** | **Không quá hạn** | **Đang mượn + phiếu ****<**** 5** | **Bản còn/đang giữ cho độc giả** | **Kết quả** |
| --- | --- | --- | --- | --- | --- | --- |
| R1 | Y | Y | Y | Y | Y | Cho phép |
| R2 | N | – | – | – | – | Từ chối (khóa) |
| R3 | Y | N | – | – | – | Từ chối (nợ phạt) |
| R4 | Y | Y | N | – | – | Từ chối (quá hạn) |
| R5 | Y | Y | Y | N | – | Từ chối (hạn mức) |
| R6 | Y | Y | Y | Y | N | Từ chối (hết/đang giữ) |

## 6.2. Ma trận RBAC (BR-32) – DT-RBAC

| **#** | **Chức năng** | **Độc giả** | **Thủ thư** | **Admin** |
| --- | --- | --- | --- | --- |
| 1 | Đăng nhập, đăng xuất, quên mật khẩu | ✓ | ✓ | ✓ |
| 2 | Đăng ký tài khoản | ✓ | – | – |
| 3 | Hồ sơ, đổi mật khẩu | ✓ | ✓ | ✓ |
| 4 | Thông báo | ✓ | ✓ | ✓ |
| 5 | Tra cứu, lọc, xem sách | ✓ | ✓ | – |
| 6 | Đặt giữ / hủy đặt giữ | ✓ | – | – |
| 7 | Yêu thích | ✓ | – | – |
| 8 | Viết đánh giá | ✓ | – | – |
| 9 | Xem mượn, lịch sử, phạt; gia hạn | ✓ | – | – |
| 10 | Xác nhận / từ chối đơn đặt giữ | – | ✓ | – |
| 11 | Mượn, trả, thu phạt | – | ✓ | – |
| 12 | Quản lý kho (thêm, sửa, bản sao, xuất CSV) | – | ✓ | – |
| 13 | Dashboard, báo cáo, xuất CSV | – | ✓ | ✓ |
| 14 | Quản lý người dùng | – | – | ✓ |
| 15 | Cấu hình, SMTP, audit log | – | – | ✓ |

## 6.3. Gia hạn (BR-03) – DT-RENEW

Điều kiện cho phép gia hạn được mô tả như sau:

RenewCount < 1 AND chưa quá hạn AND không có nợ phạt AND không có độc giả khác đặt giữ sách.

Thiết kế kiểm thử cần bao gồm:

- Trường hợp tất cả điều kiện đều thỏa mãn.

- Từng trường hợp vi phạm riêng lẻ một điều kiện.

- Các trường hợp kiểm tra biên thời gian gia hạn và số lần gia hạn.

- Kiểm tra kết quả xử lý tại API và trạng thái hiển thị trên giao diện.

Gia hạn hiện được kiểm bằng 3 ca thủ công trong TEST_CASE_WORKBOOK.md (module REN); chưa có mã TC-REN-*. Khi API từ chối yêu cầu, mã HTTP và thông báo lỗi phải được đối chiếu với đặc tả API đã thống nhất, không mặc định mọi trường hợp đều trả về 409 nếu chưa có quy định tương ứng.

## 6.4. Chuyển trạng thái đơn đặt giữ – STT-RES

| **Từ** | **Sự kiện / tác nhân** | **Sang** | **Hợp lệ** |
| --- | --- | --- | --- |
| Pending | Thủ thư xác nhận | Confirmed | Có |
| Pending | Thủ thư từ chối | Rejected | Có |
| Pending | Độc giả hủy | Cancelled | Có |
| Pending / Confirmed | Quá 72 giờ (job) | Expired | Có |
| Confirmed | Độc giả hủy | Cancelled | Có (UC-07) |
| Confirmed | Mượn bản đang giữ | Completed | Có |
| Confirmed | Thủ thư từ chối | Rejected | Không: chỉ từ chối được đơn Pending (409 RESERVATION_NOT_ACTIONABLE) |
| Cancelled / Rejected / Expired / Completed | bất kỳ | bất kỳ | Không (trạng thái cuối) |

Phiếu mượn: Borrowed → Overdue (job) → Returned; Borrowed → Returned. Người dùng: Active → Locked (5 lần sai hoặc Admin) → Active (chỉ Admin).

# 7. Độ phủ kiểm thử

Độ phủ được đánh giá theo hai khía cạnh: độ phủ thiết kế và tình trạng thực thi.

7.1. **Độ phủ thiết kế**

Theo ma trận truy vết yêu cầu (RTM), các yêu cầu được đánh giá có liên kết với test case như sau:

- 66/66 Functional Requirements (FR) trong phạm vi có ít nhất một test case liên kết.

- 11/11 Data Requirements (DR) trong phạm vi có ít nhất một test case liên kết.

- Non-functional Requirements (NFR): RTM không có bảng NFR và workbook không có module NFR, nên không tính độ phủ truy vết. Bằng chứng đo được ghi ở mục 7.2.

- 11/11 Acceptance Criteria (AC) trong phạm vi có ít nhất một test case liên kết (AC-11 Kiosk ngoài phạm vi).

- 20/20 Use Case (UC) có ít nhất một test case liên kết, đếm từ cột UC của workbook.

Các số liệu phản ánh độ phủ truy vết ở mức thiết kế (RTM: 44/44 BR trong phạm vi có test case). Không khẳng định tất cả yêu cầu đã được thực thi hoặc đáp ứng.

7.2. **Tình trạng thực thi**

Kết quả thực thi được tổng hợp theo từng cấp độ kiểm thử và từng nguồn bằng chứng:

- API xUnit (toàn bộ, gồm unit Domain): 1.776 Passed, 0 Failed, 0 Skipped.

- Unit Test (Domain, chạy lại riêng): 189 Passed, 0 Failed, 0 Skipped; không có trong TEST_REPORT.md.

- LogicHarness: 1.831 kiểm tra đạt, 0 lỗi. NUnit Lab 3: 72 Passed, 0 Failed, 0 Skipped.

- Hiệu năng (NFR-02, 03, 04): đạt với 50 và 100 client, tỉ lệ lỗi 0%, p95 tra cứu dưới 2 giây (PERFORMANCE_REPORT.md; đo trên một máy, chủ yếu thao tác đọc).

- Độ phủ mã nguồn: 87,4% dòng, 73,2% nhánh (API 95,5%; Contracts 81,6%; mã client được LogicHarness biên dịch 80,8%, không gồm XAML).

Các số trên thuộc đợt TR-20261229-07 (29/12/2026). Đợt này không chạy lại bộ 80 ca thủ công; chỉ chạy lại hai ca WPF của bộ System Test Lab 4 bằng UI Automation.

Kết quả xUnit, LogicHarness và NUnit được báo cáo riêng vì chúng không mặc nhiên tương ứng một-một với 112 test case trong workbook.

Tỷ lệ thực thi và tỷ lệ Passed của bộ 112 test case được tính theo TEST_CASE_WORKBOOK.md: 112/112 ghi Passed. Các tỷ lệ này chỉ có ý nghĩa khi từng TC có liên kết rõ ràng với kết quả chạy và bằng chứng.

7.3. **Tiêu chí đo độ phủ**

- Độ phủ yêu cầu: tỷ lệ yêu cầu có ít nhất một test case liên kết.

- Độ phủ Use Case: tỷ lệ Use Case có ít nhất một test case liên kết.

- Độ phủ Business Rule: tỷ lệ quy tắc nghiệp vụ được liên kết với test case; các quy tắc chưa rõ phải được ghi nhận riêng.

- Độ phủ thực thi: tỷ lệ test case trong phạm vi đã được thực thi trên tổng số test case thuộc phạm vi đo.

- Tỷ lệ Passed: số test case Passed trên tổng số test case đã thực thi và có kết quả hợp lệ.

Chi tiết truy vết và kết quả được quản lý trong RTM và TEST_CASE_WORKBOOK.md.

# 8. Yêu cầu môi trường

Môi trường kiểm thử được tham chiếu theo ENV-1 đến ENV-5 (kể cả ENV-3M) trong Test Plan. Các thành phần bổ sung tùy theo module bao gồm:

- **Ứng dụng:** WPF Client và ASP.NET Core Web API đúng phiên bản được xác định trong cấu hình dự án.

- **Cơ sở dữ liệu:** PostgreSQL với schema và dữ liệu kiểm thử đã chuẩn bị.

- **Kiểm thử thời gian:** đồng hồ hoặc cơ chế điều khiển thời gian để kiểm tra OTP, hạn trả sách, thời hạn đặt giữ và tác vụ nền.

- **Kiểm thử tác vụ nền:** scheduler và cơ chế ghi nhận log thực thi.

- **Email:** SMTP thử nghiệm hoặc dịch vụ giả lập để kiểm tra gửi OTP và thông báo.

- **Kiểm thử bảo mật: JWT theo từng vai trò và công cụ gửi HTTP request (HTTPS/TLS thuộc NFR-07, ngoài phạm vi).**

- **Kiểm thử giao diện: không gồm in phiếu và in biên nhận (ngoài phạm vi theo Test Plan mục 4.2).**

- **Kiểm thử dữ liệu:** script seed, reset và truy vấn xác minh dữ liệu.

- **Kiểm thử hiệu năng:** công cụ tạo tải và môi trường đủ tài nguyên để thực hiện các kịch bản tải đã xác định.

Mỗi lần thực thi phải ghi nhận cấu hình môi trường, phiên bản ứng dụng, loại dữ liệu sử dụng và các phụ thuộc liên quan. Không xem kết quả trên Mock Environment là bằng chứng xác nhận hành vi của môi trường tích hợp hoặc môi trường triển khai thực tế.

# 9. Yêu cầu dữ liệu test

Dữ liệu kiểm thử lấy từ bộ seed `database/seed/0002_seed_reference_data.sql` và `database/dev-seed/` (ENV-3). Tài khoản, sách và các bước chuẩn bị của ca thủ công được mô tả trong MANUAL_TEST_M1_M5.md.

Các nhóm dữ liệu chính bao gồm:

- Tài khoản theo vai trò: Độc giả, Thủ thư và Admin.

- Sách, thể loại và bản sao sách (mã vạch dạng LB-…).

- Phiếu mượn, lịch sử trả sách và khoản phạt.

- Đơn đặt giữ và trạng thái xử lý.

- Dữ liệu đánh giá, yêu thích và thông báo.

- Dữ liệu cấu hình, audit log và tài khoản phục vụ kiểm thử bảo mật.

- File ảnh bìa dùng cho kiểm thử ảnh bìa (import/export ngoài phạm vi).

Dữ liệu phải đáp ứng các điều kiện tiền đề của từng test case. Các trường hợp kiểm thử cần dữ liệu đặc biệt như tài khoản bị khóa, sách hết bản khả dụng, đơn đặt giữ hết hạn hoặc phiếu mượn quá hạn phải được chuẩn bị riêng.

Sau mỗi nhóm kiểm thử có khả năng thay đổi dữ liệu, cần xác minh trạng thái dữ liệu hoặc khôi phục dữ liệu ban đầu để tránh ảnh hưởng đến các test case tiếp theo.

Không sử dụng dữ liệu cá nhân hoặc mật khẩu thật của người dùng trong môi trường kiểm thử.

# 10. Cách thực thi

Thực hiện kiểm thử theo trình tự sau:

1. **Smoke Test:** chạy các test case đăng nhập cơ bản M1-01 đến M1-04 để xác nhận ứng dụng và các thành phần liên quan có thể hoạt động.

2. **Unit và API: chạy xUnit và LogicHarness trên ENV-1 và ENV-2 (theo Test Plan mục 5.2).**

3. **UI: kiểm thủ công trên WPF (ENV-4), ghi rõ mock hay API thật.**

4. **Tích hợp: Client, API, CSDL, SMTP (Mailpit) và job nền trên ENV-3M và ENV-5.**

5. **Nghiệm thu và phi chức năng: AC trong phạm vi trên ENV-5; kiểm hiệu năng bằng công cụ tải khi ENV-5 sẵn sàng.**

Với mỗi lần thực thi, cần:

- Ghi mã test case, môi trường, phiên bản ứng dụng, ngày chạy và người thực hiện.

- Ghi kết quả thực tế và so sánh với kết quả mong đợi.

- Đính kèm bằng chứng tương ứng.

- Ghi nhận Defect ID nếu kết quả không đạt.

- Thực hiện kiểm thử lại sau khi lỗi được sửa và ghi nhận kết quả mới.

Kết quả trên Mock Environment và môi trường tích hợp/thực tế phải được phân biệt rõ. Không dùng kết quả Mock để thay thế bằng chứng kiểm thử tích hợp với API và CSDL thật.

# 11. Bằng chứng kỳ vọng

Bằng chứng kiểm thử được lưu trữ và liên kết với mã test case tương ứng.

| **Loại kiểm thử** | **Bằng chứng** |
| --- | --- |
| Giao diện WPF | Ảnh chụp màn hình, trạng thái hiển thị và thông báo |
| API | HTTP request/response, status code, response body và log liên quan |
| Cơ sở dữ liệu | Kết quả truy vấn xác minh dữ liệu trước và sau khi thực thi |
| Unit Test | Kết quả dotnet test, log và file TRX tương ứng |
| API Test tự động | Kết quả chạy test project, log và file TRX tương ứng |
| Tác vụ nền | Log scheduler, thời điểm thực thi và trạng thái dữ liệu sau tác vụ |
| Email | Ảnh hoặc log hộp thư SMTP thử nghiệm |
| Hiệu năng | Báo cáo tải, thời gian phản hồi và các chỉ số đo được |
| Bảo mật | Request kiểm thử, response và bằng chứng xác minh quyền truy cập |

Các trường kết quả thực tế, ngày thực thi, người thực hiện, trạng thái và đường dẫn bằng chứng phải được cập nhật trong workbook.

Bằng chứng cần đủ thông tin để xác định test case đã chạy, môi trường thực thi và kết quả thu được. Không sử dụng ảnh chụp hoặc log không xác định được nguồn làm bằng chứng duy nhất cho một kết luận Passed.

# 12. Phụ thuộc và hạn chế

12.1. **Phụ thuộc**

Việc thực thi đầy đủ các test case phụ thuộc vào:

- Mã nguồn và phiên bản ứng dụng LIBERO tương ứng.

- Tài liệu SRS, Test Plan, RTM và đặc tả API (CONTRACT_MAPPING.md) được thống nhất.

- Web API và cơ sở dữ liệu PostgreSQL.

- Dữ liệu kiểm thử và script seed/reset.

- SMTP thử nghiệm và scheduler.

- Cơ chế điều khiển thời gian đối với các tình huống liên quan đến hạn và tác vụ nền.

- Công cụ kiểm thử giao diện, API, bảo mật và hiệu năng.

- Docker Desktop cho Testcontainers và Mailpit (ENV-2, ENV-3M).

12.2. **Hạn chế**

- Câu hỏi còn mở ở Phụ lục D của SRS chỉ liên quan Kiosk (ngoài phạm vi) và việc nhúng hình prototype/sơ đồ gốc.

- 80 ca thủ công chạy ngày 18–21/12/2026, chưa chạy lại toàn bộ sau các lần sửa mã sau đó.

- Giao diện WPF giới hạn cấu hình hẹp hơn server và SRS: MaxBooks 1–20 (server 1–50), LoanDays 1–60 (server 1–90).

- Hai khóa cấu hình CompensationRate và CompensationFixedFee có trong seed nhưng công thức đền bù dùng hằng số trong mã (100% giá sách + 20.000 đồng).

- Kết quả kiểm thử trên Mock Environment không thay thế được kết quả kiểm thử tích hợp với API và CSDL thực tế.

- Kết quả xUnit, LogicHarness và NUnit thuộc các nhóm kiểm thử khác nhau; không mặc định ánh xạ một-một với bộ 112 test case trong workbook.

12.3. **Theo dõi trạng thái**

Tại thời điểm lập tài liệu, trong tổng số 112 test case trong TEST_CASE_WORKBOOK.md:

- 112 test case (80 thủ công, 32 bổ sung) có kết quả Passed trong TEST_CASE_WORKBOOK.md.

- 0 test case Blocked và 0 Failed; module NFR không có test case trong workbook.

Lỗi còn mở (System-DefectLog.md) tại thời điểm 29/12/2026:

- SYS-DF06 (High): chưa sửa được tình trạng/vị trí bản sao lẻ khi chạy với API thật. *(Cập nhật 30/12/2026: Đã sửa `#56/#57`, test tự động + test tay WPF đạt, `SYS-DF06` đã chuyển `Closed` — tiêu chí kết thúc §11 đã đạt, xem `TEST_REPORT.md` đợt `TR-20261230-08`.)*

- SYS-DF07 (Medium): chưa có import/export Excel (ngoài phạm vi theo Test Plan mục 4.2).

Test Plan mục 11 yêu cầu không còn lỗi High mở hoặc có chấp thuận ngoại lệ bằng văn bản. (Ở mốc 29/12 do còn `SYS-DF06` nên chưa đạt; từ 30/12 sau khi đóng `SYS-DF06`, tiêu chí kết thúc này đã **đạt**.)

Kết quả thực thi đã có:

- API xUnit (toàn bộ, gồm unit Domain): 1.776 Passed, 0 Failed, 0 Skipped.

- Unit Test (Domain, chạy lại riêng): 189 Passed, 0 Failed, 0 Skipped; không có trong TEST_REPORT.md.

- LogicHarness: 1.831 kiểm tra đạt, 0 lỗi. NUnit Lab 3: 72 Passed, 0 Failed, 0 Skipped.

Trạng thái của từng test case được ghi trong TEST_CASE_WORKBOOK.md. Báo cáo đợt 29/12 không có kết quả kiểm tay qua Swagger.
