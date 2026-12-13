-- LIBERO dev-seed bổ sung: 20 độc giả phụ (22520010..22520029), lịch sử mượn-trả Returned và 88 đánh giá mẫu trên 29 đầu sách tiêu biểu.
-- Không đụng user@gmail.com (22520001) và reader2@gmail.com (22520002) để giữ nguyên luồng test tay BR-10/BR-24.
--
-- Rào chắn: từ chối chạy nếu phiên chưa đặt  SET libero.allow_dev_seed = 'on'
-- Chạy lại nhiều lần an toàn: ON CONFLICT DO NOTHING, không ghi đè dữ liệu đã có.
SET client_encoding = 'UTF8';
BEGIN;

DO $guard$
BEGIN
    IF coalesce(current_setting('libero.allow_dev_seed', true), '') <> 'on' THEN
        RAISE EXCEPTION 'dev-seed bị chặn: đây là dữ liệu demo chỉ dành cho máy phát triển. Đặt SET libero.allow_dev_seed = ''on'' trong cùng phiên nếu chắc chắn.';
    END IF;
END
$guard$;

-- ---------------------------------------------------------------------------------------------------------------------
-- 1. 20 tài khoản Độc giả phụ (mật khẩu demo giống 0001_dev_seed.sql)
-- ---------------------------------------------------------------------------------------------------------------------
INSERT INTO users(user_code, full_name, email, phone, identity_number, password_hash, role, status) VALUES
 ('22520010', 'Nguyễn Minh Tuấn', 'reader.22520010@libero.local', '0902000010', '079200000010', '$2a$12$WFttumAPk3aHTdAPWEGAS.x0XtoGpfhbvfstxbfsk5N4XVvbyZo7u', 'Reader', 'Active'),
 ('22520011', 'Trần Thảo Vy', 'reader.22520011@libero.local', '0902000011', '079200000011', '$2a$12$WFttumAPk3aHTdAPWEGAS.x0XtoGpfhbvfstxbfsk5N4XVvbyZo7u', 'Reader', 'Active'),
 ('22520012', 'Lê Hoàng Nam', 'reader.22520012@libero.local', '0902000012', '079200000012', '$2a$12$WFttumAPk3aHTdAPWEGAS.x0XtoGpfhbvfstxbfsk5N4XVvbyZo7u', 'Reader', 'Active'),
 ('22520013', 'Phạm Ngọc Hân', 'reader.22520013@libero.local', '0902000013', '079200000013', '$2a$12$WFttumAPk3aHTdAPWEGAS.x0XtoGpfhbvfstxbfsk5N4XVvbyZo7u', 'Reader', 'Active'),
 ('22520014', 'Vũ Đức Thịnh', 'reader.22520014@libero.local', '0902000014', '079200000014', '$2a$12$WFttumAPk3aHTdAPWEGAS.x0XtoGpfhbvfstxbfsk5N4XVvbyZo7u', 'Reader', 'Active'),
 ('22520015', 'Hoàng Bảo Trâm', 'reader.22520015@libero.local', '0902000015', '079200000015', '$2a$12$WFttumAPk3aHTdAPWEGAS.x0XtoGpfhbvfstxbfsk5N4XVvbyZo7u', 'Reader', 'Active'),
 ('22520016', 'Đặng Quốc Huy', 'reader.22520016@libero.local', '0902000016', '079200000016', '$2a$12$WFttumAPk3aHTdAPWEGAS.x0XtoGpfhbvfstxbfsk5N4XVvbyZo7u', 'Reader', 'Active'),
 ('22520017', 'Bùi Khánh Linh', 'reader.22520017@libero.local', '0902000017', '079200000017', '$2a$12$WFttumAPk3aHTdAPWEGAS.x0XtoGpfhbvfstxbfsk5N4XVvbyZo7u', 'Reader', 'Active'),
 ('22520018', 'Đỗ Quang Khải', 'reader.22520018@libero.local', '0902000018', '079200000018', '$2a$12$WFttumAPk3aHTdAPWEGAS.x0XtoGpfhbvfstxbfsk5N4XVvbyZo7u', 'Reader', 'Active'),
 ('22520019', 'Ngô Phương Anh', 'reader.22520019@libero.local', '0902000019', '079200000019', '$2a$12$WFttumAPk3aHTdAPWEGAS.x0XtoGpfhbvfstxbfsk5N4XVvbyZo7u', 'Reader', 'Active'),
 ('22520020', 'Dương Thanh Tùng', 'reader.22520020@libero.local', '0902000020', '079200000020', '$2a$12$WFttumAPk3aHTdAPWEGAS.x0XtoGpfhbvfstxbfsk5N4XVvbyZo7u', 'Reader', 'Active'),
 ('22520021', 'Lý Mai Chi', 'reader.22520021@libero.local', '0902000021', '079200000021', '$2a$12$WFttumAPk3aHTdAPWEGAS.x0XtoGpfhbvfstxbfsk5N4XVvbyZo7u', 'Reader', 'Active'),
 ('22520022', 'Phan Trọng Nhân', 'reader.22520022@libero.local', '0902000022', '079200000022', '$2a$12$WFttumAPk3aHTdAPWEGAS.x0XtoGpfhbvfstxbfsk5N4XVvbyZo7u', 'Reader', 'Active'),
 ('22520023', 'Trương Hồng Ngọc', 'reader.22520023@libero.local', '0902000023', '079200000023', '$2a$12$WFttumAPk3aHTdAPWEGAS.x0XtoGpfhbvfstxbfsk5N4XVvbyZo7u', 'Reader', 'Active'),
 ('22520024', 'Võ Tấn Phát', 'reader.22520024@libero.local', '0902000024', '079200000024', '$2a$12$WFttumAPk3aHTdAPWEGAS.x0XtoGpfhbvfstxbfsk5N4XVvbyZo7u', 'Reader', 'Active'),
 ('22520025', 'Huỳnh Lan Phương', 'reader.22520025@libero.local', '0902000025', '079200000025', '$2a$12$WFttumAPk3aHTdAPWEGAS.x0XtoGpfhbvfstxbfsk5N4XVvbyZo7u', 'Reader', 'Active'),
 ('22520026', 'Mai Xuân Bách', 'reader.22520026@libero.local', '0902000026', '079200000026', '$2a$12$WFttumAPk3aHTdAPWEGAS.x0XtoGpfhbvfstxbfsk5N4XVvbyZo7u', 'Reader', 'Active'),
 ('22520027', 'Đinh Thùy Dương', 'reader.22520027@libero.local', '0902000027', '079200000027', '$2a$12$WFttumAPk3aHTdAPWEGAS.x0XtoGpfhbvfstxbfsk5N4XVvbyZo7u', 'Reader', 'Active'),
 ('22520028', 'Cao Gia Bảo', 'reader.22520028@libero.local', '0902000028', '079200000028', '$2a$12$WFttumAPk3aHTdAPWEGAS.x0XtoGpfhbvfstxbfsk5N4XVvbyZo7u', 'Reader', 'Active'),
 ('22520029', 'Tạ Yến Nhi', 'reader.22520029@libero.local', '0902000029', '079200000029', '$2a$12$WFttumAPk3aHTdAPWEGAS.x0XtoGpfhbvfstxbfsk5N4XVvbyZo7u', 'Reader', 'Active')
ON CONFLICT DO NOTHING;

-- ---------------------------------------------------------------------------------------------------------------------
-- 2. Danh sách phiếu mượn đã trả (BR-10) và đánh giá (BR-24) cho 29 đầu sách tiêu biểu
-- ---------------------------------------------------------------------------------------------------------------------
CREATE TEMP TABLE demo_reviews (
    loan_code   VARCHAR(30),
    isbn        VARCHAR(20),
    user_code   VARCHAR(20),
    copy_rank   INTEGER,
    rating      SMALLINT,
    comment     VARCHAR(1000),
    borrow_date TIMESTAMPTZ,
    due_date    TIMESTAMPTZ,
    return_date TIMESTAMPTZ,
    review_date TIMESTAMPTZ
) ON COMMIT DROP;

INSERT INTO demo_reviews VALUES
 ('TX-RV-0001', '978-0-262-04630-5', '22520010', 1, 5, 'Sách nền tảng rất chắc về cấu trúc dữ liệu và giải thuật, phần chứng minh quy hoạch động và đồ thị cực kỳ chi tiết.', TIMESTAMPTZ '2026-10-13T02:00:00+00:00', TIMESTAMPTZ '2026-10-27T02:00:00+00:00', TIMESTAMPTZ '2026-10-18T05:00:00+00:00', TIMESTAMPTZ '2026-10-18T07:00:00+00:00'),
 ('TX-RV-0002', '978-0-262-04630-5', '22520015', 2, 5, 'Hơi nặng toán ở mấy chương đầu về ký hiệu tiệm cận nhưng đọc kỹ rất đáng tiền cho sinh viên CNTT.', TIMESTAMPTZ '2026-10-16T03:00:00+00:00', TIMESTAMPTZ '2026-10-30T03:00:00+00:00', TIMESTAMPTZ '2026-10-22T06:00:00+00:00', TIMESTAMPTZ '2026-10-22T08:00:00+00:00'),
 ('TX-RV-0003', '978-0-262-04630-5', '22520020', 1, 4, 'Tài liệu tham khảo chuẩn mực, giải thích thuật toán Dijkstra và cây đỏ-đen rất rõ ràng.', TIMESTAMPTZ '2026-10-19T04:00:00+00:00', TIMESTAMPTZ '2026-11-02T04:00:00+00:00', TIMESTAMPTZ '2026-10-26T07:00:00+00:00', TIMESTAMPTZ '2026-10-26T09:00:00+00:00'),
 ('TX-RV-0004', '978-0-262-04630-5', '22520025', 2, 5, 'Mỗi lần ôn phỏng vấn kỹ thuật mình đều mượn lại cuốn này để xem phần phân tích độ phức tạp.', TIMESTAMPTZ '2026-10-22T05:00:00+00:00', TIMESTAMPTZ '2026-11-05T05:00:00+00:00', TIMESTAMPTZ '2026-10-30T08:00:00+00:00', TIMESTAMPTZ '2026-10-30T10:00:00+00:00'),
 ('TX-RV-0005', '978-0-134-49416-6', '22520013', 1, 5, 'Giải thích rõ ràng ranh giới giữa domain logic và hạ tầng, đọc xong nhìn lại kiến trúc dự án sáng hơn hẳn.', TIMESTAMPTZ '2026-10-25T02:00:00+00:00', TIMESTAMPTZ '2026-11-08T02:00:00+00:00', TIMESTAMPTZ '2026-11-03T05:00:00+00:00', TIMESTAMPTZ '2026-11-03T07:00:00+00:00'),
 ('TX-RV-0006', '978-0-134-49416-6', '22520018', 2, 4, 'Nguyên lý SOLID và Dependency Rule trình bày mạch lạc, nhiều ví dụ thực tế dễ áp dụng.', TIMESTAMPTZ '2026-10-28T03:00:00+00:00', TIMESTAMPTZ '2026-11-11T03:00:00+00:00', TIMESTAMPTZ '2026-11-01T06:00:00+00:00', TIMESTAMPTZ '2026-11-01T08:00:00+00:00'),
 ('TX-RV-0007', '978-0-134-49416-6', '22520023', 1, 5, 'Cuốn gối đầu giường cho ai làm backend muốn tách lớp sạch sẽ và dễ viết unit test.', TIMESTAMPTZ '2026-10-31T04:00:00+00:00', TIMESTAMPTZ '2026-11-14T04:00:00+00:00', TIMESTAMPTZ '2026-11-05T07:00:00+00:00', TIMESTAMPTZ '2026-11-05T09:00:00+00:00'),
 ('TX-RV-0008', '978-0-134-61099-3', '22520016', 1, 5, 'Bao quát từ tìm kiếm heuristic, logic suy diễn đến học máy hiện đại, bố cục rất bài bản.', TIMESTAMPTZ '2026-11-03T02:00:00+00:00', TIMESTAMPTZ '2026-11-17T02:00:00+00:00', TIMESTAMPTZ '2026-11-09T05:00:00+00:00', TIMESTAMPTZ '2026-11-09T07:00:00+00:00'),
 ('TX-RV-0009', '978-0-134-61099-3', '22520021', 2, 4, 'Sách dày nhưng diễn giải trực quan, phù hợp làm giáo trình nhập môn Trí tuệ nhân tạo.', TIMESTAMPTZ '2026-11-06T03:00:00+00:00', TIMESTAMPTZ '2026-11-20T03:00:00+00:00', TIMESTAMPTZ '2026-11-13T06:00:00+00:00', TIMESTAMPTZ '2026-11-13T08:00:00+00:00'),
 ('TX-RV-0010', '978-0-134-61099-3', '22520026', 1, 4, 'Phần bài tập cuối mỗi chương rất hay, giúp hiểu sâu bản chất thay vì chỉ gọi thư viện.', TIMESTAMPTZ '2026-11-09T04:00:00+00:00', TIMESTAMPTZ '2026-11-23T04:00:00+00:00', TIMESTAMPTZ '2026-11-17T07:00:00+00:00', TIMESTAMPTZ '2026-11-17T09:00:00+00:00'),
 ('TX-RV-0011', '978-0-078-02215-9', '22520019', 1, 5, 'Trình bày rất kỹ từ mô hình quan hệ, chuẩn hóa đến cơ chế khóa, transaction và chỉ mục B+ tree.', TIMESTAMPTZ '2026-11-12T02:00:00+00:00', TIMESTAMPTZ '2026-11-26T02:00:00+00:00', TIMESTAMPTZ '2026-11-21T05:00:00+00:00', TIMESTAMPTZ '2026-11-21T07:00:00+00:00'),
 ('TX-RV-0012', '978-0-078-02215-9', '22520024', 2, 4, 'Rất hữu ích khi cần hiểu cơ chế concurrency control và isolation levels trong PostgreSQL.', TIMESTAMPTZ '2026-11-15T03:00:00+00:00', TIMESTAMPTZ '2026-11-29T03:00:00+00:00', TIMESTAMPTZ '2026-11-19T06:00:00+00:00', TIMESTAMPTZ '2026-11-19T08:00:00+00:00'),
 ('TX-RV-0013', '978-0-078-02215-9', '22520029', 1, 5, 'Cuốn sách kinh điển về CSDL, ví dụ SQL và sơ đồ minh họa cực kỳ dễ theo dõi.', TIMESTAMPTZ '2026-11-18T04:00:00+00:00', TIMESTAMPTZ '2026-12-02T04:00:00+00:00', TIMESTAMPTZ '2026-11-23T07:00:00+00:00', TIMESTAMPTZ '2026-11-23T09:00:00+00:00'),
 ('TX-RV-0014', '978-6-041-00011-1', '22520022', 1, 5, 'Tác phẩm gắn liền tuổi thơ, văn phong sinh động và giàu bài học về sự trưởng thành.', TIMESTAMPTZ '2026-11-21T02:00:00+00:00', TIMESTAMPTZ '2026-12-05T02:00:00+00:00', TIMESTAMPTZ '2026-11-27T05:00:00+00:00', TIMESTAMPTZ '2026-11-27T07:00:00+00:00'),
 ('TX-RV-0015', '978-6-041-00011-1', '22520027', 2, 5, 'Đọc lại vẫn thấy cuốn hút, bản in của NXB Kim Đồng sạch đẹp, giấy tốt.', TIMESTAMPTZ '2026-11-24T03:00:00+00:00', TIMESTAMPTZ '2026-12-08T03:00:00+00:00', TIMESTAMPTZ '2026-12-01T06:00:00+00:00', TIMESTAMPTZ '2026-12-01T08:00:00+00:00'),
 ('TX-RV-0016', '978-6-041-00011-1', '22520012', 1, 4, 'Rất hợp để đọc thư giãn cuối tuần hoặc giới thiệu cho các bạn nhỏ.', TIMESTAMPTZ '2026-11-27T04:00:00+00:00', TIMESTAMPTZ '2026-12-11T04:00:00+00:00', TIMESTAMPTZ '2026-12-05T07:00:00+00:00', TIMESTAMPTZ '2026-12-05T09:00:00+00:00'),
 ('TX-RV-0017', '0387310738', '22520025', 1, 5, 'Cách tiếp cận Bayes thống nhất xuyên suốt cả cuốn sách, giúp hiểu rất sâu về phân phối xác suất.', TIMESTAMPTZ '2026-11-30T02:00:00+00:00', TIMESTAMPTZ '2026-12-14T02:00:00+00:00', TIMESTAMPTZ '2026-12-09T05:00:00+00:00', TIMESTAMPTZ '2026-12-09T07:00:00+00:00'),
 ('TX-RV-0018', '0387310738', '22520010', 2, 4, 'Toán khá dày đặc nên cần nền xác suất thống kê vững, nhưng đọc qua rồi thì rất mở mang.', TIMESTAMPTZ '2026-10-12T03:00:00+00:00', TIMESTAMPTZ '2026-10-26T03:00:00+00:00', TIMESTAMPTZ '2026-10-16T06:00:00+00:00', TIMESTAMPTZ '2026-10-16T08:00:00+00:00'),
 ('TX-RV-0019', '0387310738', '22520015', 1, 5, 'Chương về EM algorithm và Graphical Models viết xuất sắc khó có cuốn nào thay thế.', TIMESTAMPTZ '2026-10-15T04:00:00+00:00', TIMESTAMPTZ '2026-10-29T04:00:00+00:00', TIMESTAMPTZ '2026-10-20T07:00:00+00:00', TIMESTAMPTZ '2026-10-20T09:00:00+00:00'),
 ('TX-RV-0020', '0596003064', '22520028', 1, 5, 'Rất thực chiến về tối ưu index, query plan và replication khi vận hành hệ thống lớn.', TIMESTAMPTZ '2026-10-18T02:00:00+00:00', TIMESTAMPTZ '2026-11-01T02:00:00+00:00', TIMESTAMPTZ '2026-10-24T05:00:00+00:00', TIMESTAMPTZ '2026-10-24T07:00:00+00:00'),
 ('TX-RV-0021', '0596003064', '22520013', 2, 4, 'Nhiều mẹo benchmark và tinh chỉnh bộ nhớ hữu ích, dù một số phần viết cho phiên bản cũ.', TIMESTAMPTZ '2026-10-21T03:00:00+00:00', TIMESTAMPTZ '2026-11-04T03:00:00+00:00', TIMESTAMPTZ '2026-10-28T06:00:00+00:00', TIMESTAMPTZ '2026-10-28T08:00:00+00:00'),
 ('TX-RV-0022', '0596003064', '22520018', 1, 4, 'Đọc xong nắm chắc cách tránh lỗi N+1 và thiết kế schema phục vụ truy vấn hiệu quả.', TIMESTAMPTZ '2026-10-24T04:00:00+00:00', TIMESTAMPTZ '2026-11-07T04:00:00+00:00', TIMESTAMPTZ '2026-11-01T07:00:00+00:00', TIMESTAMPTZ '2026-11-01T09:00:00+00:00'),
 ('TX-RV-0023', '0735619670', '22520011', 1, 5, 'Kinh nghiệm viết code sạch, đặt tên biến, chia hàm và phòng ngừa lỗi trình bày quá tâm huyết.', TIMESTAMPTZ '2026-10-27T02:00:00+00:00', TIMESTAMPTZ '2026-11-10T02:00:00+00:00', TIMESTAMPTZ '2026-11-05T05:00:00+00:00', TIMESTAMPTZ '2026-11-05T07:00:00+00:00'),
 ('TX-RV-0024', '0735619670', '22520016', 2, 5, 'Dù xuất bản lâu rồi nhưng tư duy xây dựng phần mềm trong sách vẫn còn nguyên giá trị.', TIMESTAMPTZ '2026-10-30T03:00:00+00:00', TIMESTAMPTZ '2026-11-13T03:00:00+00:00', TIMESTAMPTZ '2026-11-03T06:00:00+00:00', TIMESTAMPTZ '2026-11-03T08:00:00+00:00'),
 ('TX-RV-0025', '0735619670', '22520021', 1, 4, 'Sách hơi dày, nên đọc theo từng chủ đề khi cần nâng cấp chất lượng code của nhóm.', TIMESTAMPTZ '2026-11-02T04:00:00+00:00', TIMESTAMPTZ '2026-11-16T04:00:00+00:00', TIMESTAMPTZ '2026-11-07T07:00:00+00:00', TIMESTAMPTZ '2026-11-07T09:00:00+00:00'),
 ('TX-RV-0026', '0262510871', '22520014', 1, 5, 'Thay đổi hoàn toàn cách suy nghĩ về trừu tượng hóa dữ liệu, hàm bậc cao và trình thông dịch.', TIMESTAMPTZ '2026-11-05T02:00:00+00:00', TIMESTAMPTZ '2026-11-19T02:00:00+00:00', TIMESTAMPTZ '2026-11-11T05:00:00+00:00', TIMESTAMPTZ '2026-11-11T07:00:00+00:00'),
 ('TX-RV-0027', '0262510871', '22520019', 2, 5, 'Một kiệt tác khoa học máy tính, mỗi bài tập đều buộc mình phải tư duy thật sự.', TIMESTAMPTZ '2026-11-08T03:00:00+00:00', TIMESTAMPTZ '2026-11-22T03:00:00+00:00', TIMESTAMPTZ '2026-11-15T06:00:00+00:00', TIMESTAMPTZ '2026-11-15T08:00:00+00:00'),
 ('TX-RV-0028', '0262510871', '22520024', 1, 4, 'Ban đầu hơi lạ vì dùng Scheme, nhưng càng đọc càng thấy sự tinh tế trong thiết kế ngôn ngữ.', TIMESTAMPTZ '2026-11-11T04:00:00+00:00', TIMESTAMPTZ '2026-11-25T04:00:00+00:00', TIMESTAMPTZ '2026-11-19T07:00:00+00:00', TIMESTAMPTZ '2026-11-19T09:00:00+00:00'),
 ('TX-RV-0029', '1578700892', '22520017', 1, 5, 'Giải thích BGP và multicast cực kỳ cặn kẽ, có đầy đủ packet trace để tự lab theo.', TIMESTAMPTZ '2026-11-14T02:00:00+00:00', TIMESTAMPTZ '2026-11-28T02:00:00+00:00', TIMESTAMPTZ '2026-11-23T05:00:00+00:00', TIMESTAMPTZ '2026-11-23T07:00:00+00:00'),
 ('TX-RV-0030', '1578700892', '22520022', 2, 4, 'Tài liệu không thể thiếu cho anh em học mạng nâng cao hoặc ôn chứng chỉ chuyên sâu.', TIMESTAMPTZ '2026-11-17T03:00:00+00:00', TIMESTAMPTZ '2026-12-01T03:00:00+00:00', TIMESTAMPTZ '2026-11-21T06:00:00+00:00', TIMESTAMPTZ '2026-11-21T08:00:00+00:00'),
 ('TX-RV-0031', '1578700892', '22520027', 1, 5, 'Chi tiết và chính xác từng bước cấu hình định tuyến liên miền.', TIMESTAMPTZ '2026-11-20T04:00:00+00:00', TIMESTAMPTZ '2026-12-04T04:00:00+00:00', TIMESTAMPTZ '2026-11-25T07:00:00+00:00', TIMESTAMPTZ '2026-11-25T09:00:00+00:00'),
 ('TX-RV-0032', '0385495323', '22520020', 1, 5, 'Kể chuyện lịch sử mật mã học từ thời cổ đại đến Enigma và mã hóa khóa công khai cực kỳ lôi cuốn.', TIMESTAMPTZ '2026-11-23T02:00:00+00:00', TIMESTAMPTZ '2026-12-07T02:00:00+00:00', TIMESTAMPTZ '2026-11-29T05:00:00+00:00', TIMESTAMPTZ '2026-11-29T07:00:00+00:00'),
 ('TX-RV-0033', '0385495323', '22520025', 2, 5, 'Người không chuyên toán đọc vẫn hiểu được RSA và mật mã lượng tử nhờ cách ví von thông minh.', TIMESTAMPTZ '2026-11-26T03:00:00+00:00', TIMESTAMPTZ '2026-12-10T03:00:00+00:00', TIMESTAMPTZ '2026-12-03T06:00:00+00:00', TIMESTAMPTZ '2026-12-03T08:00:00+00:00'),
 ('TX-RV-0034', '0385495323', '22520010', 1, 4, 'Nhịp kể hấp dẫn như tiểu thuyết trinh thám, đọc một mạch không muốn dừng.', TIMESTAMPTZ '2026-11-29T04:00:00+00:00', TIMESTAMPTZ '2026-12-13T04:00:00+00:00', TIMESTAMPTZ '2026-12-07T07:00:00+00:00', TIMESTAMPTZ '2026-12-07T09:00:00+00:00'),
 ('TX-RV-0035', '0131872486', '22520023', 1, 4, 'Giải thích rất kỹ cơ chế JVM, đa luồng và generics theo kiểu đi từ gốc rễ vấn đề.', TIMESTAMPTZ '2026-10-11T02:00:00+00:00', TIMESTAMPTZ '2026-10-25T02:00:00+00:00', TIMESTAMPTZ '2026-10-20T05:00:00+00:00', TIMESTAMPTZ '2026-10-20T07:00:00+00:00'),
 ('TX-RV-0036', '0131872486', '22520028', 2, 5, 'Giọng văn sắc sảo, giúp phân biệt rõ những điểm dễ hiểu nhầm trong lập trình hướng đối tượng.', TIMESTAMPTZ '2026-10-14T03:00:00+00:00', TIMESTAMPTZ '2026-10-28T03:00:00+00:00', TIMESTAMPTZ '2026-10-18T06:00:00+00:00', TIMESTAMPTZ '2026-10-18T08:00:00+00:00'),
 ('TX-RV-0037', '0131872486', '22520013', 1, 4, 'Hơi dài nhưng đọc kỹ sẽ nắm rất chắc nền tảng Java.', TIMESTAMPTZ '2026-10-17T04:00:00+00:00', TIMESTAMPTZ '2026-10-31T04:00:00+00:00', TIMESTAMPTZ '2026-10-22T07:00:00+00:00', TIMESTAMPTZ '2026-10-22T09:00:00+00:00'),
 ('TX-RV-0038', '0201408252', '22520026', 1, 5, 'Feynman giảng vật lý giản dị mà sâu sắc đến kinh ngạc, đọc để yêu lại khoa học tự nhiên.', TIMESTAMPTZ '2026-10-20T02:00:00+00:00', TIMESTAMPTZ '2026-11-03T02:00:00+00:00', TIMESTAMPTZ '2026-10-26T05:00:00+00:00', TIMESTAMPTZ '2026-10-26T07:00:00+00:00'),
 ('TX-RV-0039', '0201408252', '22520011', 2, 5, 'Sáu bài giảng ngắn gọn về nguyên tử, bảo toàn năng lượng và lượng tử rất dễ tiếp cận.', TIMESTAMPTZ '2026-10-23T03:00:00+00:00', TIMESTAMPTZ '2026-11-06T03:00:00+00:00', TIMESTAMPTZ '2026-10-30T06:00:00+00:00', TIMESTAMPTZ '2026-10-30T08:00:00+00:00'),
 ('TX-RV-0040', '0201408252', '22520016', 1, 4, 'Phù hợp cho cả người học chuyên lẫn độc giả phổ thông muốn hiểu bản chất tự nhiên.', TIMESTAMPTZ '2026-10-26T04:00:00+00:00', TIMESTAMPTZ '2026-11-09T04:00:00+00:00', TIMESTAMPTZ '2026-11-03T07:00:00+00:00', TIMESTAMPTZ '2026-11-03T09:00:00+00:00'),
 ('TX-RV-0041', '0385493622', '22520029', 1, 5, 'Câu chuyện 350 năm đi tìm lời giải cho định lý lớn Fermat đầy cảm hứng và kịch tính.', TIMESTAMPTZ '2026-10-29T02:00:00+00:00', TIMESTAMPTZ '2026-11-12T02:00:00+00:00', TIMESTAMPTZ '2026-11-07T05:00:00+00:00', TIMESTAMPTZ '2026-11-07T07:00:00+00:00'),
 ('TX-RV-0042', '0385493622', '22520014', 2, 5, 'Không cần biết giải tích cao cấp vẫn cảm nhận được vẻ đẹp của toán học thuần túy.', TIMESTAMPTZ '2026-11-01T03:00:00+00:00', TIMESTAMPTZ '2026-11-15T03:00:00+00:00', TIMESTAMPTZ '2026-11-05T06:00:00+00:00', TIMESTAMPTZ '2026-11-05T08:00:00+00:00'),
 ('TX-RV-0043', '0385493622', '22520019', 1, 4, 'Khắc họa rất xúc động hành trình bền bỉ của Andrew Wiles.', TIMESTAMPTZ '2026-11-04T04:00:00+00:00', TIMESTAMPTZ '2026-11-18T04:00:00+00:00', TIMESTAMPTZ '2026-11-09T07:00:00+00:00', TIMESTAMPTZ '2026-11-09T09:00:00+00:00'),
 ('TX-RV-0044', '0199291152', '22520012', 1, 5, 'Góc nhìn chọn lọc tự nhiên ở cấp độ gen cực kỳ sắc bén và thay đổi thế giới quan.', TIMESTAMPTZ '2026-11-07T02:00:00+00:00', TIMESTAMPTZ '2026-11-21T02:00:00+00:00', TIMESTAMPTZ '2026-11-13T05:00:00+00:00', TIMESTAMPTZ '2026-11-13T07:00:00+00:00'),
 ('TX-RV-0045', '0199291152', '22520017', 2, 4, 'Lối viết giàu hình ảnh, giải thích hay về vị tha tiến hóa và khái niệm meme.', TIMESTAMPTZ '2026-11-10T03:00:00+00:00', TIMESTAMPTZ '2026-11-24T03:00:00+00:00', TIMESTAMPTZ '2026-11-17T06:00:00+00:00', TIMESTAMPTZ '2026-11-17T08:00:00+00:00'),
 ('TX-RV-0046', '0199291152', '22520022', 1, 4, 'Một trong những cuốn sách khoa học đại chúng có sức ảnh hưởng lớn nhất từng đọc.', TIMESTAMPTZ '2026-11-13T04:00:00+00:00', TIMESTAMPTZ '2026-11-27T04:00:00+00:00', TIMESTAMPTZ '2026-11-21T07:00:00+00:00', TIMESTAMPTZ '2026-11-21T09:00:00+00:00'),
 ('TX-RV-0047', '0582446953', '22520015', 1, 5, 'Trình bày cơ chế phản ứng hữu cơ ngắn gọn, logic rõ ràng hơn hẳn việc học thuộc lòng.', TIMESTAMPTZ '2026-11-16T02:00:00+00:00', TIMESTAMPTZ '2026-11-30T02:00:00+00:00', TIMESTAMPTZ '2026-11-25T05:00:00+00:00', TIMESTAMPTZ '2026-11-25T07:00:00+00:00'),
 ('TX-RV-0048', '0582446953', '22520020', 2, 4, 'Rất tốt để ôn tập hóa hữu cơ đại học, phần lập thể và thế nhân phân tích sắc nét.', TIMESTAMPTZ '2026-11-19T03:00:00+00:00', TIMESTAMPTZ '2026-12-03T03:00:00+00:00', TIMESTAMPTZ '2026-11-23T06:00:00+00:00', TIMESTAMPTZ '2026-11-23T08:00:00+00:00'),
 ('TX-RV-0049', '0582446953', '22520025', 1, 5, 'Mỏng gọn nhưng hàm lượng kiến thức cực kỳ cô đọng và chuẩn xác.', TIMESTAMPTZ '2026-11-22T04:00:00+00:00', TIMESTAMPTZ '2026-12-06T04:00:00+00:00', TIMESTAMPTZ '2026-11-27T07:00:00+00:00', TIMESTAMPTZ '2026-11-27T09:00:00+00:00'),
 ('TX-RV-0050', '0345409469', '22520018', 1, 5, 'Cuốn sách tuyệt vời về tư duy phản biện và phương pháp khoa học trước tin giả, ngụy khoa học.', TIMESTAMPTZ '2026-11-25T02:00:00+00:00', TIMESTAMPTZ '2026-12-09T02:00:00+00:00', TIMESTAMPTZ '2026-12-01T05:00:00+00:00', TIMESTAMPTZ '2026-12-01T07:00:00+00:00'),
 ('TX-RV-0051', '0345409469', '22520023', 2, 5, 'Bộ công cụ phát hiện ngụy biện của Carl Sagan đến giờ đọc vẫn thấy quá thời sự.', TIMESTAMPTZ '2026-11-28T03:00:00+00:00', TIMESTAMPTZ '2026-12-12T03:00:00+00:00', TIMESTAMPTZ '2026-12-05T06:00:00+00:00', TIMESTAMPTZ '2026-12-05T08:00:00+00:00'),
 ('TX-RV-0052', '0345409469', '22520028', 1, 4, 'Văn phong nhân văn, vừa sắc bén vừa truyền cảm hứng tò mò khám phá.', TIMESTAMPTZ '2026-10-10T04:00:00+00:00', TIMESTAMPTZ '2026-10-24T04:00:00+00:00', TIMESTAMPTZ '2026-10-18T07:00:00+00:00', TIMESTAMPTZ '2026-10-18T09:00:00+00:00'),
 ('TX-RV-0053', '0060931809', '22520021', 1, 4, 'Kể lại cuộc đời đầy thăng trầm của William Smith khi lập bản đồ địa chất đầu tiên nước Anh.', TIMESTAMPTZ '2026-10-13T02:00:00+00:00', TIMESTAMPTZ '2026-10-27T02:00:00+00:00', TIMESTAMPTZ '2026-10-22T05:00:00+00:00', TIMESTAMPTZ '2026-10-22T07:00:00+00:00'),
 ('TX-RV-0054', '0060931809', '22520026', 2, 4, 'Giúp hiểu thêm về địa tầng học và lịch sử hình thành ngành địa chất hiện đại.', TIMESTAMPTZ '2026-10-16T03:00:00+00:00', TIMESTAMPTZ '2026-10-30T03:00:00+00:00', TIMESTAMPTZ '2026-10-20T06:00:00+00:00', TIMESTAMPTZ '2026-10-20T08:00:00+00:00'),
 ('TX-RV-0055', '0060931809', '22520011', 1, 3, 'Nhịp kể hơi chậm ở phần bối cảnh xã hội thế kỷ 19 nhưng đoạn khoa học rất hay.', TIMESTAMPTZ '2026-10-19T04:00:00+00:00', TIMESTAMPTZ '2026-11-02T04:00:00+00:00', TIMESTAMPTZ '2026-10-24T07:00:00+00:00', TIMESTAMPTZ '2026-10-24T09:00:00+00:00'),
 ('TX-RV-0056', '0465081452', '22520024', 1, 5, 'Giải thích kinh tế học qua đời sống thường ngày mà không cần đồ thị hay công thức phức tạp.', TIMESTAMPTZ '2026-10-22T02:00:00+00:00', TIMESTAMPTZ '2026-11-05T02:00:00+00:00', TIMESTAMPTZ '2026-10-28T05:00:00+00:00', TIMESTAMPTZ '2026-10-28T07:00:00+00:00'),
 ('TX-RV-0057', '0465081452', '22520029', 2, 5, 'Phần nói về kiểm soát giá, khan hiếm nguồn lực và động lực thị trường rất dễ hiểu.', TIMESTAMPTZ '2026-10-25T03:00:00+00:00', TIMESTAMPTZ '2026-11-08T03:00:00+00:00', TIMESTAMPTZ '2026-11-01T06:00:00+00:00', TIMESTAMPTZ '2026-11-01T08:00:00+00:00'),
 ('TX-RV-0058', '0465081452', '22520014', 1, 4, 'Rất hợp cho người mới muốn nắm tư duy kinh tế căn bản.', TIMESTAMPTZ '2026-10-28T04:00:00+00:00', TIMESTAMPTZ '2026-11-11T04:00:00+00:00', TIMESTAMPTZ '2026-11-05T07:00:00+00:00', TIMESTAMPTZ '2026-11-05T09:00:00+00:00'),
 ('TX-RV-0059', '0671708635', '22520027', 1, 5, 'Các nguyên lý về chủ động, ưu tiên việc quan trọng và lắng nghe thấu cảm cực kỳ thực tế.', TIMESTAMPTZ '2026-10-31T02:00:00+00:00', TIMESTAMPTZ '2026-11-14T02:00:00+00:00', TIMESTAMPTZ '2026-11-09T05:00:00+00:00', TIMESTAMPTZ '2026-11-09T07:00:00+00:00'),
 ('TX-RV-0060', '0671708635', '22520012', 2, 4, 'Sách kỹ năng kinh điển, đọc chậm và ghi chú lại áp dụng được rất nhiều trong công việc nhóm.', TIMESTAMPTZ '2026-11-03T03:00:00+00:00', TIMESTAMPTZ '2026-11-17T03:00:00+00:00', TIMESTAMPTZ '2026-11-07T06:00:00+00:00', TIMESTAMPTZ '2026-11-07T08:00:00+00:00'),
 ('TX-RV-0061', '0671708635', '22520017', 1, 4, 'Phần ma trận quản lý thời gian rất đáng suy ngẫm cho sinh viên và người đi làm.', TIMESTAMPTZ '2026-11-06T04:00:00+00:00', TIMESTAMPTZ '2026-11-20T04:00:00+00:00', TIMESTAMPTZ '2026-11-11T07:00:00+00:00', TIMESTAMPTZ '2026-11-11T09:00:00+00:00'),
 ('TX-RV-0062', '055380491X', '22520010', 1, 4, 'Tổng hợp nhiều nghiên cứu tâm lý và thần kinh học chứng minh vai trò của trí tuệ cảm xúc.', TIMESTAMPTZ '2026-11-09T02:00:00+00:00', TIMESTAMPTZ '2026-11-23T02:00:00+00:00', TIMESTAMPTZ '2026-11-15T05:00:00+00:00', TIMESTAMPTZ '2026-11-15T07:00:00+00:00'),
 ('TX-RV-0063', '055380491X', '22520015', 2, 5, 'Giúp nhận diện cảm xúc cá nhân và cải thiện cách ứng xử trong môi trường áp lực.', TIMESTAMPTZ '2026-11-12T03:00:00+00:00', TIMESTAMPTZ '2026-11-26T03:00:00+00:00', TIMESTAMPTZ '2026-11-19T06:00:00+00:00', TIMESTAMPTZ '2026-11-19T08:00:00+00:00'),
 ('TX-RV-0064', '055380491X', '22520020', 1, 4, 'Phần đầu lý thuyết hơi dài, nửa sau ứng dụng trong gia đình và công sở rất hữu ích.', TIMESTAMPTZ '2026-11-15T04:00:00+00:00', TIMESTAMPTZ '2026-11-29T04:00:00+00:00', TIMESTAMPTZ '2026-11-23T07:00:00+00:00', TIMESTAMPTZ '2026-11-23T09:00:00+00:00'),
 ('TX-RV-0065', '0671739166', '22520013', 1, 5, 'Giới thiệu các triết gia lớn từ Socrates, Plato đến Nietzsche bằng ngôn ngữ mạch lạc, lôi cuốn.', TIMESTAMPTZ '2026-11-18T02:00:00+00:00', TIMESTAMPTZ '2026-12-02T02:00:00+00:00', TIMESTAMPTZ '2026-11-27T05:00:00+00:00', TIMESTAMPTZ '2026-11-27T07:00:00+00:00'),
 ('TX-RV-0066', '0671739166', '22520018', 2, 5, 'Tuyệt phẩm nhập môn triết học phương Tây, lồng ghép bối cảnh lịch sử rất tài tình.', TIMESTAMPTZ '2026-11-21T03:00:00+00:00', TIMESTAMPTZ '2026-12-05T03:00:00+00:00', TIMESTAMPTZ '2026-11-25T06:00:00+00:00', TIMESTAMPTZ '2026-11-25T08:00:00+00:00'),
 ('TX-RV-0067', '0671739166', '22520023', 1, 4, 'Giúp nối kết tư tưởng giữa các thời kỳ một cách tự nhiên, không bị khô khan.', TIMESTAMPTZ '2026-11-24T04:00:00+00:00', TIMESTAMPTZ '2026-12-08T04:00:00+00:00', TIMESTAMPTZ '2026-11-29T07:00:00+00:00', TIMESTAMPTZ '2026-11-29T09:00:00+00:00'),
 ('TX-RV-0068', '0826412769', '22520016', 1, 5, 'Phê bình sắc sảo mô hình giáo dục nhồi nhét và đề cao đối thoại giải phóng tư duy.', TIMESTAMPTZ '2026-11-27T02:00:00+00:00', TIMESTAMPTZ '2026-12-11T02:00:00+00:00', TIMESTAMPTZ '2026-12-03T05:00:00+00:00', TIMESTAMPTZ '2026-12-03T07:00:00+00:00'),
 ('TX-RV-0069', '0826412769', '22520021', 2, 4, 'Văn phong triết học giáo dục hơi trừu tượng nhưng tư tưởng cốt lõi rất nhân văn.', TIMESTAMPTZ '2026-11-30T03:00:00+00:00', TIMESTAMPTZ '2026-12-14T03:00:00+00:00', TIMESTAMPTZ '2026-12-07T06:00:00+00:00', TIMESTAMPTZ '2026-12-07T08:00:00+00:00'),
 ('TX-RV-0070', '0826412769', '22520026', 1, 4, 'Đáng đọc cho những ai quan tâm đến phương pháp sư phạm hiện đại.', TIMESTAMPTZ '2026-10-12T04:00:00+00:00', TIMESTAMPTZ '2026-10-26T04:00:00+00:00', TIMESTAMPTZ '2026-10-20T07:00:00+00:00', TIMESTAMPTZ '2026-10-20T09:00:00+00:00'),
 ('TX-RV-0071', '0060838655', '22520019', 1, 4, 'Góc nhìn lịch sử từ phía người dân thường và các phong trào xã hội rất khác sách giáo khoa.', TIMESTAMPTZ '2026-10-15T02:00:00+00:00', TIMESTAMPTZ '2026-10-29T02:00:00+00:00', TIMESTAMPTZ '2026-10-24T05:00:00+00:00', TIMESTAMPTZ '2026-10-24T07:00:00+00:00'),
 ('TX-RV-0072', '0060838655', '22520024', 2, 5, 'Tư liệu phong phú, kích thích đọc đối chiếu nhiều nguồn sử liệu khác nhau.', TIMESTAMPTZ '2026-10-18T03:00:00+00:00', TIMESTAMPTZ '2026-11-01T03:00:00+00:00', TIMESTAMPTZ '2026-10-22T06:00:00+00:00', TIMESTAMPTZ '2026-10-22T08:00:00+00:00'),
 ('TX-RV-0073', '0060838655', '22520029', 1, 4, 'Sách dày và nhiều chi tiết, đọc từng giai đoạn sẽ dễ tiếp thu hơn.', TIMESTAMPTZ '2026-10-21T04:00:00+00:00', TIMESTAMPTZ '2026-11-04T04:00:00+00:00', TIMESTAMPTZ '2026-10-26T07:00:00+00:00', TIMESTAMPTZ '2026-10-26T09:00:00+00:00'),
 ('TX-RV-0074', '0312421702', '22520022', 1, 5, 'Góc nhìn chân thực và đầy trăn trở về những giới hạn, sai số trong nghề phẫu thuật.', TIMESTAMPTZ '2026-10-24T02:00:00+00:00', TIMESTAMPTZ '2026-11-07T02:00:00+00:00', TIMESTAMPTZ '2026-10-30T05:00:00+00:00', TIMESTAMPTZ '2026-10-30T07:00:00+00:00'),
 ('TX-RV-0075', '0312421702', '22520027', 2, 5, 'Văn viết của bác sĩ Atul Gawande cuốn hút, nhân hậu và giàu tính tự vấn.', TIMESTAMPTZ '2026-10-27T03:00:00+00:00', TIMESTAMPTZ '2026-11-10T03:00:00+00:00', TIMESTAMPTZ '2026-11-03T06:00:00+00:00', TIMESTAMPTZ '2026-11-03T08:00:00+00:00'),
 ('TX-RV-0076', '0312421702', '22520012', 1, 4, 'Không phải người ngành y đọc vẫn thấy đồng cảm và trân trọng công việc bác sĩ.', TIMESTAMPTZ '2026-10-30T04:00:00+00:00', TIMESTAMPTZ '2026-11-13T04:00:00+00:00', TIMESTAMPTZ '2026-11-07T07:00:00+00:00', TIMESTAMPTZ '2026-11-07T09:00:00+00:00'),
 ('TX-RV-0077', '039458404X', '22520025', 1, 5, 'Giải thích cặn kẽ từng kỹ thuật nấu sốt cà chua, risotto và làm pasta thủ công chuẩn Ý.', TIMESTAMPTZ '2026-11-02T02:00:00+00:00', TIMESTAMPTZ '2026-11-16T02:00:00+00:00', TIMESTAMPTZ '2026-11-11T05:00:00+00:00', TIMESTAMPTZ '2026-11-11T07:00:00+00:00'),
 ('TX-RV-0078', '039458404X', '22520010', 2, 5, 'Không chỉ là công thức mà còn dạy cách cảm nhận nguyên liệu và cân bằng hương vị.', TIMESTAMPTZ '2026-11-05T03:00:00+00:00', TIMESTAMPTZ '2026-11-19T03:00:00+00:00', TIMESTAMPTZ '2026-11-09T06:00:00+00:00', TIMESTAMPTZ '2026-11-09T08:00:00+00:00'),
 ('TX-RV-0079', '039458404X', '22520015', 1, 4, 'Mình làm thử sốt Bolognese theo sách rất thành công ngay lần đầu.', TIMESTAMPTZ '2026-11-08T04:00:00+00:00', TIMESTAMPTZ '2026-11-22T04:00:00+00:00', TIMESTAMPTZ '2026-11-13T07:00:00+00:00', TIMESTAMPTZ '2026-11-13T09:00:00+00:00'),
 ('TX-RV-0080', '0767903862', '22520028', 1, 5, 'Du ký nước Úc hài hước duyên dáng đặc trưng của Bill Bryson, đọc mà bật cười suốt.', TIMESTAMPTZ '2026-11-11T02:00:00+00:00', TIMESTAMPTZ '2026-11-25T02:00:00+00:00', TIMESTAMPTZ '2026-11-17T05:00:00+00:00', TIMESTAMPTZ '2026-11-17T07:00:00+00:00'),
 ('TX-RV-0081', '0767903862', '22520013', 2, 4, 'Vừa là nhật ký đường xa vừa cung cấp nhiều câu chuyện lịch sử, thiên nhiên thú vị.', TIMESTAMPTZ '2026-11-14T03:00:00+00:00', TIMESTAMPTZ '2026-11-28T03:00:00+00:00', TIMESTAMPTZ '2026-11-21T06:00:00+00:00', TIMESTAMPTZ '2026-11-21T08:00:00+00:00'),
 ('TX-RV-0082', '0767903862', '22520018', 1, 5, 'Đọc xong chỉ muốn xách ba lô lên đường khám phá ngay.', TIMESTAMPTZ '2026-11-17T04:00:00+00:00', TIMESTAMPTZ '2026-12-01T04:00:00+00:00', TIMESTAMPTZ '2026-11-25T07:00:00+00:00', TIMESTAMPTZ '2026-11-25T09:00:00+00:00'),
 ('TX-RV-0083', '0007144083', '22520011', 1, 5, 'Thế giới Trung Địa đồ sộ với ngôn ngữ, sử thi và tình bạn vượt qua bóng tối bất hủ.', TIMESTAMPTZ '2026-11-20T02:00:00+00:00', TIMESTAMPTZ '2026-12-04T02:00:00+00:00', TIMESTAMPTZ '2026-11-29T05:00:00+00:00', TIMESTAMPTZ '2026-11-29T07:00:00+00:00'),
 ('TX-RV-0084', '0007144083', '22520016', 2, 5, 'Bản gộp đọc liền mạch từ Hobbit sang Chúa Nhẫn rất đã, sách giấy đẹp và chắc chắn.', TIMESTAMPTZ '2026-11-23T03:00:00+00:00', TIMESTAMPTZ '2026-12-07T03:00:00+00:00', TIMESTAMPTZ '2026-11-27T06:00:00+00:00', TIMESTAMPTZ '2026-11-27T08:00:00+00:00'),
 ('TX-RV-0085', '0007144083', '22520021', 1, 5, 'Đỉnh cao của dòng văn học kỳ ảo, xứng đáng có mặt trên mọi giá sách.', TIMESTAMPTZ '2026-11-26T04:00:00+00:00', TIMESTAMPTZ '2026-12-10T04:00:00+00:00', TIMESTAMPTZ '2026-12-01T07:00:00+00:00', TIMESTAMPTZ '2026-12-01T09:00:00+00:00'),
 ('TX-RV-0086', '043965548X', '22520014', 1, 5, 'Tập truyện có bước ngoặt cốt truyện xuất sắc nhất loạt Harry Potter, đầy bất ngờ và ấm áp.', TIMESTAMPTZ '2026-11-29T02:00:00+00:00', TIMESTAMPTZ '2026-12-13T02:00:00+00:00', TIMESTAMPTZ '2026-12-05T05:00:00+00:00', TIMESTAMPTZ '2026-12-05T07:00:00+00:00'),
 ('TX-RV-0087', '043965548X', '22520019', 2, 5, 'Nhân vật thầy Lupin và Sirius Black được xây dựng quá ấn tượng.', TIMESTAMPTZ '2026-10-11T03:00:00+00:00', TIMESTAMPTZ '2026-10-25T03:00:00+00:00', TIMESTAMPTZ '2026-10-18T06:00:00+00:00', TIMESTAMPTZ '2026-10-18T08:00:00+00:00'),
 ('TX-RV-0088', '043965548X', '22520024', 1, 4, 'Bản in sạch sẽ, gáy chắc, mượn đọc lại cuối tuần cực kỳ thư giãn.', TIMESTAMPTZ '2026-10-14T04:00:00+00:00', TIMESTAMPTZ '2026-10-28T04:00:00+00:00', TIMESTAMPTZ '2026-10-22T07:00:00+00:00', TIMESTAMPTZ '2026-10-22T09:00:00+00:00')
;

-- Chèn phiếu mượn Returned tương ứng để thỏa BR-10 (chỉ độc giả đã mượn và trả thành công mới được đánh giá).
INSERT INTO loans(
    loan_code, user_id, book_copy_id, librarian_id, reservation_id,
    borrow_date, due_date, return_date, return_condition, renew_count, status, notes
)
SELECT
    d.loan_code,
    u.user_id,
    bc.book_copy_id,
    (SELECT l.user_id FROM users l WHERE l.user_code = 'NV0007' ORDER BY l.user_id LIMIT 1),
    NULL,
    d.borrow_date,
    d.due_date,
    d.return_date,
    'Good',
    0,
    'Returned',
    'Dữ liệu mẫu phục vụ đánh giá sách (BR-10).'
FROM demo_reviews d
JOIN users u ON u.user_code = d.user_code
JOIN books b ON b.isbn = d.isbn
JOIN LATERAL (
    SELECT c.book_copy_id
    FROM (
        SELECT c.book_copy_id,
               ROW_NUMBER() OVER (ORDER BY c.book_copy_id) AS rn,
               COUNT(*) OVER () AS cnt
        FROM book_copies c
        WHERE c.book_id = b.book_id
    ) c
    WHERE c.rn = ((d.copy_rank - 1) % c.cnt) + 1
) bc ON TRUE
ON CONFLICT (loan_code) DO NOTHING;

-- Chèn đánh giá độc giả (mỗi cặp user_id, book_id tối đa 1 đánh giá theo uq_reviews_user_book).
INSERT INTO reviews(user_id, book_id, rating, comment, created_at, updated_at)
SELECT
    u.user_id,
    b.book_id,
    d.rating,
    d.comment,
    d.review_date,
    d.review_date
FROM demo_reviews d
JOIN users u ON u.user_code = d.user_code
JOIN books b ON b.isbn = d.isbn
ON CONFLICT (user_id, book_id) DO NOTHING;

-- Tính lại rating_average = AVG(reviews.rating) và rating_count cho đúng các đầu sách có đánh giá (BR-24).
UPDATE books b
SET rating_average = r.avg_rating,
    rating_count = r.cnt,
    updated_at = CURRENT_TIMESTAMP
FROM (
    SELECT rv.book_id,
           ROUND(AVG(rv.rating)::numeric, 2) AS avg_rating,
           COUNT(*)::int AS cnt
    FROM reviews rv
    GROUP BY rv.book_id
) r
WHERE b.book_id = r.book_id
  AND b.isbn IN (SELECT DISTINCT isbn FROM demo_reviews)
  AND (b.rating_average IS DISTINCT FROM r.avg_rating OR b.rating_count IS DISTINCT FROM r.cnt);

COMMIT;
