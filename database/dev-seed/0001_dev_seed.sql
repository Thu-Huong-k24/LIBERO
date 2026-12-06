-- LIBERO dev-seed (BE-007): dữ liệu DEMO cho máy phát triển. KHÔNG BAO GIỜ chạy trên production.
--
-- Nội dung: 30 thể loại, 12 đầu sách (kèm tác giả và bản sao), 5 người dùng demo (Admin, Thủ thư, 3 độc giả, trong đó 1 bị khóa).
-- Tất cả tài khoản demo dùng chung mật khẩu "12345678" (xem database/dev-seed/README.md). Đây là mật khẩu công khai của bản demo,
-- khác với Admin thật của D-A5 (tạo bằng biến môi trường LIBERO_BOOTSTRAP_ADMIN_EMAIL/PASSWORD, không nằm trong script).
--
-- Rào chắn: script từ chối chạy nếu phiên chưa đặt  libero.allow_dev_seed = 'on'  (xem lệnh trong README). Toàn bộ script nằm trong
-- một transaction, nên khi rào chắn báo lỗi thì mọi câu lệnh sau đó cũng lỗi và bị hoàn tác, kể cả khi psql không đặt ON_ERROR_STOP.
--
-- Chạy lại nhiều lần an toàn: mọi INSERT dùng ON CONFLICT DO NOTHING / NOT EXISTS, không ghi đè dữ liệu đã có.
-- Chạy với mã hóa UTF-8:  PGCLIENTENCODING=UTF8
SET client_encoding = 'UTF8';
BEGIN;

DO $guard$
BEGIN
    IF coalesce(current_setting('libero.allow_dev_seed', true), '') <> 'on' THEN
        RAISE EXCEPTION 'dev-seed bị chặn: đây là dữ liệu demo chỉ dành cho máy phát triển. Đặt SET libero.allow_dev_seed = ''on'' trong cùng phiên nếu chắc chắn (xem database/dev-seed/README.md).';
    END IF;
END
$guard$;

-- ---------------------------------------------------------------------------------------------------------------------
-- Thể loại: 30 (5 thể loại đầu trùng với database/seed/0002_seed_reference_data.sql, nên không thêm lần hai)
-- ---------------------------------------------------------------------------------------------------------------------
INSERT INTO categories(category_name, description) VALUES
 ('Văn học', 'Văn học Việt Nam và thế giới'),
 ('Khoa học', 'Khoa học tự nhiên và ứng dụng'),
 ('Công nghệ thông tin', 'Lập trình, phần mềm, dữ liệu và hệ thống'),
 ('Kinh tế', 'Kinh tế, quản trị và tài chính'),
 ('Ngoại ngữ', 'Ngôn ngữ và tài liệu học ngoại ngữ'),
 ('Khoa học máy tính', 'Thuật toán, hệ điều hành, lý thuyết tính toán'),
 ('Công nghệ phần mềm', 'Kiến trúc, mẫu thiết kế, quy trình phát triển phần mềm'),
 ('Trí tuệ nhân tạo', 'Học máy, suy diễn, xử lý ngôn ngữ tự nhiên'),
 ('Cơ sở dữ liệu', 'Hệ quản trị cơ sở dữ liệu, thiết kế và truy vấn'),
 ('Mạng máy tính', 'Giao thức, kiến trúc mạng và an toàn thông tin'),
 ('Nhân văn', 'Văn hóa, xã hội học và nhân học'),
 ('Toán học', 'Giải tích, đại số, xác suất thống kê'),
 ('Vật lý', 'Cơ học, điện từ, vật lý hiện đại'),
 ('Hóa học', 'Hóa đại cương, hữu cơ, vô cơ'),
 ('Sinh học', 'Sinh học phân tử, tế bào, sinh thái'),
 ('Lịch sử', 'Lịch sử Việt Nam và thế giới'),
 ('Địa lý', 'Địa lý tự nhiên và kinh tế'),
 ('Triết học', 'Triết học phương Đông và phương Tây'),
 ('Tâm lý học', 'Tâm lý học đại cương và ứng dụng'),
 ('Giáo dục', 'Phương pháp giảng dạy và quản lý giáo dục'),
 ('Luật', 'Pháp luật và quy định hiện hành'),
 ('Y học', 'Y học cơ sở và chăm sóc sức khỏe'),
 ('Nghệ thuật', 'Hội họa, kiến trúc, điện ảnh'),
 ('Âm nhạc', 'Lý thuyết âm nhạc và lịch sử âm nhạc'),
 ('Thể thao', 'Rèn luyện thể chất và các môn thể thao'),
 ('Du lịch', 'Cẩm nang du lịch và khám phá'),
 ('Nấu ăn', 'Ẩm thực và dinh dưỡng'),
 ('Kỹ năng sống', 'Kỹ năng mềm và phát triển bản thân'),
 ('Thiếu nhi', 'Sách dành cho thiếu nhi'),
 ('Tôn giáo', 'Tôn giáo và tín ngưỡng')
ON CONFLICT DO NOTHING;

-- ---------------------------------------------------------------------------------------------------------------------
-- Người dùng demo. Mật khẩu "12345678" (BCrypt, work factor 12). Email của thủ thư viết đúng như tài khoản demo của bản WPF
-- mock (docs/UI_FIXES_AND_DEMO_ACCOUNTS.md), nên dùng cùng thông tin đăng nhập khi chuyển từ mock sang API thật.
-- AD0001 là mã của Admin khởi tạo (D-A5): nếu API đã tạo Admin từ biến môi trường trước đó thì dòng Admin demo bị bỏ qua.
-- ---------------------------------------------------------------------------------------------------------------------
INSERT INTO users(user_code, full_name, email, phone, identity_number, password_hash, role, status, lock_reason, locked_at) VALUES
 ('AD0001',   'Trần Văn Kiên',   'admin@gmail.com',     '0901000001', NULL,           '$2a$12$WFttumAPk3aHTdAPWEGAS.x0XtoGpfhbvfstxbfsk5N4XVvbyZo7u', 'Admin',     'Active', NULL, NULL),
 ('NV0007',   'Nguyễn Thị Lan',  'libarian@gmail.com',  '0901000002', NULL,           '$2a$12$WFttumAPk3aHTdAPWEGAS.x0XtoGpfhbvfstxbfsk5N4XVvbyZo7u', 'Librarian', 'Active', NULL, NULL),
 ('22520001', 'Lê Minh Anh',     'user@gmail.com',      '0901000003', '079200000001', '$2a$12$WFttumAPk3aHTdAPWEGAS.x0XtoGpfhbvfstxbfsk5N4XVvbyZo7u', 'Reader',    'Active', NULL, NULL),
 ('22520002', 'Phạm Quốc Bảo',   'reader2@gmail.com',   '0901000004', '079200000002', '$2a$12$WFttumAPk3aHTdAPWEGAS.x0XtoGpfhbvfstxbfsk5N4XVvbyZo7u', 'Reader',    'Active', NULL, NULL),
 ('22520003', 'Hoàng Thu Hà',    'locked@gmail.com',    '0901000005', '079200000003', '$2a$12$WFttumAPk3aHTdAPWEGAS.x0XtoGpfhbvfstxbfsk5N4XVvbyZo7u', 'Reader',    'Locked', 'Tài khoản demo để thử luồng bị khóa (BR-29)', CURRENT_TIMESTAMP)
ON CONFLICT DO NOTHING;

-- ---------------------------------------------------------------------------------------------------------------------
-- Sách demo. search_text điền sẵn theo đúng quy tắc của TextNormalizer.BuildBookSearchText (tên sách, tác giả, ISBN có và không
-- gạch nối, ký hiệu; không dấu, chữ thường) để tra cứu chạy được cả khi DB chưa có trigger tự sinh cột này; test
-- DevSeedTests kiểm chứng giá trị khớp với TextNormalizer. ISBN của B008, B011, B012 là mã minh họa, không phải ISBN thật.
-- ---------------------------------------------------------------------------------------------------------------------
CREATE TEMP TABLE seed_books (
    code        VARCHAR(10),
    title       VARCHAR(250),
    author      VARCHAR(150),
    isbn        VARCHAR(20),
    category    VARCHAR(100),
    publisher   VARCHAR(150),
    year        SMALLINT,
    price       NUMERIC(12,2),
    call_number VARCHAR(50),
    floor_label VARCHAR(30),
    shelf_label VARCHAR(50),
    copies      INTEGER,
    search_text VARCHAR(1000)
) ON COMMIT DROP;

INSERT INTO seed_books VALUES
 ('B001', 'Introduction to Algorithms',   'Thomas H. Cormen',  '978-0-262-04630-5', 'Khoa học máy tính',  'MIT Press',      2022, 520000, '004.15 COR', 'Tầng 3', 'A2', 3, 'introduction to algorithms thomas h. cormen 978-0-262-04630-5 9780262046305 004.15 cor'),
 ('B002', 'Clean Architecture',           'Robert C. Martin',  '978-0-134-49416-6', 'Công nghệ phần mềm', 'Prentice Hall',  2017, 380000, '005.1 MAR',  'Tầng 3', 'B4', 3, 'clean architecture robert c. martin 978-0-134-49416-6 9780134494166 005.1 mar'),
 ('B003', 'AI: A Modern Approach',        'Stuart Russell',    '978-0-134-61099-3', 'Trí tuệ nhân tạo',   'Pearson',        2020, 610000, '006.3 RUS',  'Tầng 3', 'C1', 2, 'ai: a modern approach stuart russell 978-0-134-61099-3 9780134610993 006.3 rus'),
 ('B004', 'Database System Concepts',     'A. Silberschatz',   '978-0-078-02215-9', 'Cơ sở dữ liệu',      'McGraw-Hill',    2019, 450000, '005.74 SIL', 'Tầng 2', 'D3', 3, 'database system concepts a. silberschatz 978-0-078-02215-9 9780078022159 005.74 sil'),
 ('B005', 'Giáo trình Kinh tế vi mô',     'Nguyễn Văn Ngọc',   '978-6-046-50000-1', 'Kinh tế',            'NXB ĐHQG',       2021, 120000, '338.5 NGO',  'Tầng 2', 'F1', 4, 'giao trinh kinh te vi mo nguyen van ngoc 978-6-046-50000-1 9786046500001 338.5 ngo'),
 ('B006', 'Operating System Concepts',    'A. Silberschatz',   '978-1-119-80036-1', 'Khoa học máy tính',  'Wiley',          2021, 480000, '005.43 SIL', 'Tầng 3', 'A5', 2, 'operating system concepts a. silberschatz 978-1-119-80036-1 9781119800361 005.43 sil'),
 ('B007', 'Computer Networking',          'James F. Kurose',   '978-0-136-68155-7', 'Mạng máy tính',      'Pearson',        2021, 430000, '004.6 KUR',  'Tầng 3', 'E2', 3, 'computer networking james f. kurose 978-0-136-68155-7 9780136681557 004.6 kur'),
 ('B008', 'Đại cương văn hóa Việt Nam',   'Trần Ngọc Thêm',    '978-6-045-00000-2', 'Nhân văn',           'NXB Giáo dục',   2018,  90000, '306.09 THE', 'Tầng 1', 'H4', 3, 'dai cuong van hoa viet nam tran ngoc them 978-6-045-00000-2 9786045000002 306.09 the'),
 ('B009', 'Design Patterns',              'Erich Gamma',       '978-0-201-63361-0', 'Công nghệ phần mềm', 'Addison-Wesley', 1994, 420000, '005.12 GAM', 'Tầng 3', 'B5', 2, 'design patterns erich gamma 978-0-201-63361-0 9780201633610 005.12 gam'),
 ('B010', 'Refactoring',                  'Martin Fowler',     '978-0-134-75759-9', 'Công nghệ phần mềm', 'Addison-Wesley', 2018, 420000, '005.1 FOW',  'Tầng 3', 'B6', 2, 'refactoring martin fowler 978-0-134-75759-9 9780134757599 005.1 fow'),
 ('B011', 'Dế Mèn phiêu lưu ký',          'Tô Hoài',           '978-6-041-00011-1', 'Thiếu nhi',          'NXB Kim Đồng',   2020,  55000, '895.92 HOA', 'Tầng 1', 'K1', 3, 'de men phieu luu ky to hoai 978-6-041-00011-1 9786041000111 895.92 hoa'),
 ('B012', 'Nhà giả kim',                  'Paulo Coelho',      '978-6-041-00012-8', 'Văn học',            'NXB Văn học',    2013,  79000, '863 COE',    'Tầng 1', 'L2', 3, 'nha gia kim paulo coelho 978-6-041-00012-8 9786041000128 863 coe');

INSERT INTO authors(author_name)
SELECT DISTINCT s.author FROM seed_books s
WHERE NOT EXISTS (SELECT 1 FROM authors a WHERE a.author_name = s.author);

INSERT INTO books(title, isbn, category_id, publisher, publication_year, price, call_number, shelf_location, summary, search_text)
SELECT s.title, s.isbn, c.category_id, s.publisher, s.year, s.price, s.call_number,
       s.floor_label || ' · ' || s.shelf_label, 'Dữ liệu demo cho môi trường phát triển.', s.search_text
FROM seed_books s
JOIN categories c ON lower(c.category_name) = lower(s.category)
ON CONFLICT (isbn) DO NOTHING;

-- Tác giả chính (author_order = 1), mỗi đầu sách đúng một dòng.
INSERT INTO book_authors(book_id, author_id, author_order)
SELECT b.book_id, a.author_id, 1
FROM seed_books s
JOIN books b ON b.isbn = s.isbn
JOIN authors a ON a.author_name = s.author
ON CONFLICT DO NOTHING;

-- Bản sao vật lý, mã vạch LB-<mã>-<số thứ tự>. Chỉ thêm bản còn thiếu.
INSERT INTO book_copies(book_id, barcode, floor_label, shelf_label, acquired_at)
SELECT b.book_id, 'LB-' || s.code || '-' || n, s.floor_label, s.shelf_label, DATE '2025-09-01'
FROM seed_books s
JOIN books b ON b.isbn = s.isbn
CROSS JOIN LATERAL generate_series(1, s.copies) AS n
ON CONFLICT (barcode) DO NOTHING;

-- Bộ đếm phi chuẩn hóa (DR-04) tính lại từ bản sao thật, cùng quy tắc với database/scripts/9002_repair_book_counters.sql.
UPDATE books b
SET total_copies = x.total_copies,
    available_copies = x.available_copies
FROM (
    SELECT c.book_id,
           COUNT(*)::int AS total_copies,
           (COUNT(*) FILTER (WHERE c.status = 'Available'))::int AS available_copies
    FROM book_copies c
    GROUP BY c.book_id
) x
WHERE b.book_id = x.book_id
  AND b.isbn IN (SELECT isbn FROM seed_books)
  AND (b.total_copies <> x.total_copies OR b.available_copies <> x.available_copies);

COMMIT;
