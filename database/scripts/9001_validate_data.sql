-- LIBERO data validation (v1.1 - audited). READ-ONLY: contains only SELECT statements.
-- Run after seed/imports/repairs and periodically during development:
--   psql -v ON_ERROR_STOP=1 -f database/scripts/9001_validate_data.sql
-- Every query returns ZERO rows when the data is healthy, except C10 which is informational.
-- Each row starts with check_name so results from all queries are easy to read together.

-- C1: persisted counters must match physical copies (DR-04, BR-09). total = all copies, available = status 'Available'.
SELECT 'C1_counter_drift' AS check_name, b.book_id, b.title,
       b.total_copies, COUNT(c.book_copy_id)::int AS actual_total_copies,
       b.available_copies, (COUNT(c.book_copy_id) FILTER (WHERE c.status = 'Available'))::int AS actual_available_copies
FROM books b
LEFT JOIN book_copies c ON c.book_id = b.book_id
GROUP BY b.book_id, b.title, b.total_copies, b.available_copies
HAVING b.total_copies <> COUNT(c.book_copy_id)
    OR b.available_copies <> COUNT(c.book_copy_id) FILTER (WHERE c.status = 'Available');

-- C2a: copy is 'Reserved' but no active (Pending/Confirmed) reservation holds it.
SELECT 'C2a_reserved_copy_without_reservation' AS check_name, c.book_copy_id, c.barcode, c.status
FROM book_copies c
WHERE c.status = 'Reserved'
  AND NOT EXISTS (SELECT 1 FROM reservations r
                  WHERE r.book_copy_id = c.book_copy_id AND r.status IN ('Pending','Confirmed'));

-- C2b: active reservation whose copy is not 'Reserved'.
SELECT 'C2b_active_reservation_copy_not_reserved' AS check_name, r.reservation_id, r.reservation_code,
       r.status AS reservation_status, c.barcode, c.status AS copy_status
FROM reservations r
JOIN book_copies c ON c.book_copy_id = r.book_copy_id
WHERE r.status IN ('Pending','Confirmed') AND c.status <> 'Reserved';

-- C3a: active loan whose copy is not 'Borrowed'.
SELECT 'C3a_active_loan_copy_not_borrowed' AS check_name, l.loan_id, l.loan_code, l.status AS loan_status,
       c.barcode, c.status AS copy_status
FROM loans l
JOIN book_copies c ON c.book_copy_id = l.book_copy_id
WHERE l.status IN ('Borrowed','Overdue') AND c.status <> 'Borrowed';

-- C3b: copy is 'Borrowed' but has no active loan.
SELECT 'C3b_borrowed_copy_without_loan' AS check_name, c.book_copy_id, c.barcode
FROM book_copies c
WHERE c.status = 'Borrowed'
  AND NOT EXISTS (SELECT 1 FROM loans l WHERE l.book_copy_id = c.book_copy_id AND l.status IN ('Borrowed','Overdue'));

-- C4: a copy cannot be in an active reservation and an active loan at the same time (not expressible as a DB constraint).
SELECT 'C4_copy_reserved_and_loaned' AS check_name, c.book_copy_id, c.barcode
FROM book_copies c
WHERE EXISTS (SELECT 1 FROM reservations r WHERE r.book_copy_id = c.book_copy_id AND r.status IN ('Pending','Confirmed'))
  AND EXISTS (SELECT 1 FROM loans l WHERE l.book_copy_id = c.book_copy_id AND l.status IN ('Borrowed','Overdue'));

-- C5: expired active reservations that the scheduler (UC-20) has not processed yet.
SELECT 'C5_expired_reservation_not_processed' AS check_name, reservation_id, reservation_code, expiration_date, status
FROM reservations
WHERE status IN ('Pending','Confirmed') AND expiration_date <= CURRENT_TIMESTAMP;

-- C6: a reader has more active loans than the configured limit (BR-01); the limit comes from system_configs.MaxBooks.
SELECT 'C6_loan_limit_exceeded' AS check_name, l.user_id, COUNT(*)::int AS active_loans,
       (SELECT (config_value #>> '{}')::int FROM system_configs WHERE config_key = 'MaxBooks') AS max_books
FROM loans l
WHERE l.status IN ('Borrowed','Overdue')
GROUP BY l.user_id
HAVING COUNT(*) > (SELECT (config_value #>> '{}')::int FROM system_configs WHERE config_key = 'MaxBooks');

-- C7: every book must have exactly one primary author (author_order = 1) - Contracts expose a single author.
SELECT 'C7_book_without_primary_author' AS check_name, b.book_id, b.title
FROM books b
WHERE NOT EXISTS (SELECT 1 FROM book_authors ba WHERE ba.book_id = b.book_id AND ba.author_order = 1);

-- C8: loan from a reservation must match that reservation's reader and copy (also enforced by fk_loans_reservation_match).
SELECT 'C8_loan_reservation_mismatch' AS check_name, l.loan_id, l.loan_code, r.reservation_id
FROM loans l
JOIN reservations r ON r.reservation_id = l.reservation_id
WHERE r.user_id <> l.user_id OR r.book_copy_id IS DISTINCT FROM l.book_copy_id OR r.status <> 'Completed';

-- C9: overdue-looking loans still flagged 'Borrowed' (the UC-20 job should mark them 'Overdue').
SELECT 'C9_overdue_not_flagged' AS check_name, loan_id, loan_code, due_date
FROM loans
WHERE status = 'Borrowed' AND due_date < CURRENT_TIMESTAMP;

-- C10 (informational): readers blocked by unpaid fines (BR-05).
SELECT 'C10_unpaid_fines_by_reader' AS check_name, l.user_id, COUNT(*) AS unpaid_fine_count, SUM(f.amount) AS unpaid_total
FROM fines f
JOIN loans l ON l.loan_id = f.loan_id
WHERE f.status = 'Unpaid'
GROUP BY l.user_id
ORDER BY unpaid_total DESC;
