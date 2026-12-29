-- Dữ liệu chỉ dùng cho đo tải (NFR-03, NFR-04). Chạy trên DB tạm do run-loadtest.sh tạo, KHÔNG chạy trên DB đang dùng.
-- Cần chạy sau 0001_init_schema.sql, 0002_seed_reference_data.sql và database/dev-seed/.
SET client_encoding = 'UTF8';

-- 700 độc giả LT000001..LT000700, mật khẩu demo giống dev-seed.
INSERT INTO users(user_code, full_name, email, phone, identity_number, password_hash, role, status)
SELECT 'LT' || lpad(n::text, 6, '0'),
       'Độc giả đo tải ' || n,
       'lt' || n || '@libero.local',
       '09' || lpad(n::text, 8, '0'),
       '08' || lpad(n::text, 10, '0'),
       (SELECT password_hash FROM users WHERE user_code = '22520001'),
       'Reader', 'Active'
FROM generate_series(1, 700) n
ON CONFLICT DO NOTHING;

-- Mỗi độc giả 10 phiếu đã trả để tra cứu lịch sử mượn có dữ liệu thật.
WITH copies AS (
    SELECT book_copy_id, row_number() OVER (ORDER BY book_copy_id) - 1 AS rn, count(*) OVER () AS cnt
    FROM book_copies
)
INSERT INTO loans(loan_code, user_id, book_copy_id, borrow_date, due_date, return_date, return_condition, renew_count, status)
SELECT 'TX-LT-' || u.user_id || '-' || k,
       u.user_id,
       c.book_copy_id,
       TIMESTAMPTZ '2024-01-01' + (k * 20) * INTERVAL '1 day',
       TIMESTAMPTZ '2024-01-01' + (k * 20 + 14) * INTERVAL '1 day',
       TIMESTAMPTZ '2024-01-01' + (k * 20 + 10) * INTERVAL '1 day',
       'Good', 0, 'Returned'
FROM users u
CROSS JOIN generate_series(1, 10) k
JOIN copies c ON c.rn = (u.user_id * 13 + k) % c.cnt
WHERE u.user_code LIKE 'LT%'
ON CONFLICT (loan_code) DO NOTHING;

ANALYZE;
