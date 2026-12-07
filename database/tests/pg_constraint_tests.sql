-- LIBERO PostgreSQL constraint tests (v1.1).
-- STATUS: written but NOT YET EXECUTED against a real PostgreSQL server (the authoring environment had none).
--         Run it once and record the result in docs/database/TEST_RESULTS.md.
--
-- How to run (against a DEV/TEST database that already has 0001_init_schema.sql and 0002_seed_reference_data.sql applied):
--   psql -v ON_ERROR_STOP=1 -f database/tests/pg_constraint_tests.sql "host=localhost dbname=libero_dev user=libero_app"
-- The script runs inside ONE transaction and ends with ROLLBACK, so it leaves no rows behind (sequence values are consumed).
-- It refuses to run unless the database name contains "dev" or "test". It uses fixed ids 900001+ and expects those ids to be free.
-- Output: one NOTICE per test ("PASS ..."); the first failure aborts with "FAIL ...".
-- Requires PostgreSQL 16 database created with a UTF-8 locale that lower-cases Vietnamese letters (for example en_US.utf8).

BEGIN;

DO $$
BEGIN
    IF current_database() !~* '(dev|test)' THEN
        RAISE EXCEPTION 'Refusing to run: database name must contain "dev" or "test" (current: %)', current_database();
    END IF;
END
$$;

CREATE FUNCTION pg_temp.expect_error(p_label text, p_sql text, p_sqlstate text)
RETURNS void
LANGUAGE plpgsql
AS $$
BEGIN
    BEGIN
        EXECUTE p_sql;
    EXCEPTION WHEN OTHERS THEN
        IF SQLSTATE = p_sqlstate THEN
            RAISE NOTICE 'PASS  %', p_label;
            RETURN;
        END IF;
        RAISE EXCEPTION 'FAIL  % (expected SQLSTATE %, got % : %)', p_label, p_sqlstate, SQLSTATE, SQLERRM;
    END;
    RAISE EXCEPTION 'FAIL  % (statement succeeded but must be rejected)', p_label;
END;
$$;

CREATE FUNCTION pg_temp.expect_ok(p_label text, p_sql text)
RETURNS void
LANGUAGE plpgsql
AS $$
BEGIN
    BEGIN
        EXECUTE p_sql;
    EXCEPTION WHEN OTHERS THEN
        RAISE EXCEPTION 'FAIL  % (unexpected error % : %)', p_label, SQLSTATE, SQLERRM;
    END;
    RAISE NOTICE 'PASS  %', p_label;
END;
$$;

CREATE FUNCTION pg_temp.assert_true(p_label text, p_condition boolean)
RETURNS void
LANGUAGE plpgsql
AS $$
BEGIN
    IF p_condition IS TRUE THEN
        RAISE NOTICE 'PASS  %', p_label;
    ELSE
        RAISE EXCEPTION 'FAIL  % (condition is not true)', p_label;
    END IF;
END;
$$;

-- ---------------------------------------------------------------- fixtures (ids 900001+)
INSERT INTO users(user_id, user_code, full_name, email, password_hash) VALUES
    (900001, 'T-R1', 'Reader 1', 't-r1@test.local', 'x'),
    (900002, 'T-R2', 'Reader 2', 't-r2@test.local', 'x');
INSERT INTO users(user_id, user_code, full_name, email, password_hash, role) VALUES
    (900003, 'T-NV1', 'Librarian 1', 't-nv1@test.local', 'x', 'Librarian');
INSERT INTO categories(category_id, category_name) VALUES (900001, 'Test Category');
INSERT INTO books(book_id, title, isbn, category_id, total_copies, available_copies) VALUES
    (900001, 'Test Book 1', 'T-ISBN-1', 900001, 3, 3),
    (900002, 'Test Book 2', 'T-ISBN-2', 900001, 1, 1);
INSERT INTO book_copies(book_copy_id, book_id, barcode) VALUES
    (900001, 900001, 'T-LB-1'),
    (900002, 900001, 'T-LB-2'),
    (900003, 900001, 'T-LB-3'),
    (900004, 900002, 'T-LB-4');

-- ---------------------------------------------------------------- users
SELECT pg_temp.expect_ok('users: identity_number may be NULL (Admin-created accounts)',
    $$INSERT INTO users(user_code, full_name, email, password_hash) VALUES ('T-U1','x','t-u1@test.local','x')$$);
SELECT pg_temp.expect_ok('users: second NULL identity_number is also accepted',
    $$INSERT INTO users(user_code, full_name, email, password_hash) VALUES ('T-U2','x','t-u2@test.local','x')$$);
SELECT pg_temp.expect_error('users: upper-case email rejected (BR-26)',
    $$INSERT INTO users(user_code, full_name, email, password_hash) VALUES ('T-U3','x','T-U3@TEST.LOCAL','x')$$, '23514');
SELECT pg_temp.expect_error('users: user_code differing only by case rejected (uq_users_user_code_lower)',
    $$INSERT INTO users(user_code, full_name, email, password_hash) VALUES ('t-r1','x','t-r1-case@test.local','x')$$, '23505');
SELECT pg_temp.assert_true('users: lower(user_code) lookup is backed by uq_users_user_code_lower',
    EXISTS (
        SELECT 1 FROM pg_indexes
        WHERE schemaname = 'public' AND tablename = 'users' AND indexname = 'uq_users_user_code_lower'
          AND indexdef ILIKE '%UNIQUE%' AND indexdef ILIKE '%lower(%user_code%'
    ));
SELECT pg_temp.expect_error('users: duplicate email rejected',
    $$INSERT INTO users(user_code, full_name, email, password_hash) VALUES ('T-U4','x','t-r1@test.local','x')$$, '23505');
SELECT pg_temp.expect_error('users: Locked without reason rejected (BR-30)',
    $$INSERT INTO users(user_code, full_name, email, password_hash, status, locked_at) VALUES ('T-U5','x','t-u5@test.local','x','Locked',CURRENT_TIMESTAMP)$$, '23514');
SELECT pg_temp.expect_ok('users: Locked with reason and timestamp accepted',
    $$INSERT INTO users(user_code, full_name, email, password_hash, status, lock_reason, locked_at) VALUES ('T-U6','x','t-u6@test.local','x','Locked','5 failed logins',CURRENT_TIMESTAMP)$$);

-- ---------------------------------------------------------------- catalog
SELECT pg_temp.expect_error('categories: names unique ignoring ASCII case',
    $$INSERT INTO categories(category_name) VALUES ('TEST CATEGORY')$$, '23505');
SELECT pg_temp.expect_ok('categories: Vietnamese category inserted',
    $$INSERT INTO categories(category_name) VALUES ('Văn học thử nghiệm')$$);
SELECT pg_temp.expect_error('categories: unique ignoring Vietnamese case (needs a UTF-8 locale that lower-cases Ă, Ọ)',
    $$INSERT INTO categories(category_name) VALUES ('VĂN HỌC THỬ NGHIỆM')$$, '23505');
SELECT pg_temp.expect_error('books: available_copies > total_copies rejected (DR-04)',
    $$INSERT INTO books(title, isbn, category_id, total_copies, available_copies) VALUES ('t','T-ISBN-9',900001,1,2)$$, '23514');
SELECT pg_temp.expect_error('books: duplicate ISBN rejected (BR-20)',
    $$INSERT INTO books(title, isbn, category_id) VALUES ('t','T-ISBN-1',900001)$$, '23505');
SELECT pg_temp.expect_ok('books: set stock to zero',
    $$UPDATE books SET available_copies = 0 WHERE book_id = 900002$$);
SELECT pg_temp.expect_error('books: decrement below zero rejected by CHECK',
    $$UPDATE books SET available_copies = available_copies - 1 WHERE book_id = 900002$$, '23514');
DO $$
DECLARE
    n integer;
BEGIN
    UPDATE books SET available_copies = available_copies - 1 WHERE book_id = 900002 AND available_copies > 0;
    GET DIAGNOSTICS n = ROW_COUNT;
    IF n <> 0 THEN
        RAISE EXCEPTION 'FAIL  books: guarded decrement updated % rows (expected 0)', n;
    END IF;
    RAISE NOTICE 'PASS  books: guarded decrement updates zero rows when no stock is left (service must answer 409)';
END
$$;
SELECT pg_temp.expect_ok('book_copies: MinorDamage + Available accepted',
    $$INSERT INTO book_copies(book_id, barcode, condition_status, status) VALUES (900001,'T-LB-5','MinorDamage','Available')$$);
SELECT pg_temp.expect_error('book_copies: Damaged copy cannot be Available (BR-18)',
    $$INSERT INTO book_copies(book_id, barcode, condition_status, status) VALUES (900001,'T-LB-6','Damaged','Available')$$, '23514');
SELECT pg_temp.expect_error('book_copies: duplicate barcode rejected (BR-19)',
    $$INSERT INTO book_copies(book_id, barcode) VALUES (900001,'T-LB-1')$$, '23505');

-- ---------------------------------------------------------------- reservations
SELECT pg_temp.expect_error('reservations: active reservation must hold a copy (BR-04)',
    $$INSERT INTO reservations(user_id, book_id, expiration_date) VALUES (900001,900001,CURRENT_TIMESTAMP + interval '72 hours')$$, '23514');
SELECT pg_temp.expect_error('reservations: copy of a DIFFERENT title rejected (composite FK)',
    $$INSERT INTO reservations(user_id, book_id, book_copy_id, expiration_date) VALUES (900001,900001,900004,CURRENT_TIMESTAMP + interval '72 hours')$$, '23503');
INSERT INTO reservations(reservation_id, user_id, book_id, book_copy_id, expiration_date)
VALUES (900001, 900001, 900001, 900001, CURRENT_TIMESTAMP + interval '72 hours');
SELECT pg_temp.assert_true('reservations: code is generated by the database default (RS-<number>)',
    (SELECT reservation_code ~ '^RS-[0-9]+$' FROM reservations WHERE reservation_id = 900001));
SELECT pg_temp.expect_error('reservations: one copy cannot be held by two active reservations (BR-04/39)',
    $$INSERT INTO reservations(user_id, book_id, book_copy_id, expiration_date) VALUES (900002,900001,900001,CURRENT_TIMESTAMP + interval '72 hours')$$, '23505');
SELECT pg_temp.expect_error('reservations: same reader, same title, two active reservations rejected (BR-15)',
    $$INSERT INTO reservations(user_id, book_id, book_copy_id, expiration_date) VALUES (900001,900001,900002,CURRENT_TIMESTAMP + interval '72 hours')$$, '23505');
SELECT pg_temp.expect_ok('reservations: another reader may hold another copy of the same title',
    $$INSERT INTO reservations(user_id, book_id, book_copy_id, expiration_date) VALUES (900002,900001,900002,CURRENT_TIMESTAMP + interval '72 hours')$$);
SELECT pg_temp.expect_error('reservations: terminal status without closed_at rejected',
    $$INSERT INTO reservations(user_id, book_id, book_copy_id, expiration_date, status) VALUES (900001,900002,900004,CURRENT_TIMESTAMP + interval '72 hours','Cancelled')$$, '23514');
SELECT pg_temp.expect_ok('reservations: after cancel the copy and title are free again',
    $$UPDATE reservations SET status = 'Cancelled', closed_at = CURRENT_TIMESTAMP WHERE reservation_id = 900001$$);
SELECT pg_temp.expect_ok('reservations: reader can reserve the same title again after cancelling',
    $$INSERT INTO reservations(reservation_id, user_id, book_id, book_copy_id, expiration_date) VALUES (900003,900001,900001,900001,CURRENT_TIMESTAMP + interval '72 hours')$$);

-- ---------------------------------------------------------------- loans (BR-13 from a confirmed reservation)
SELECT pg_temp.expect_ok('reservations: reader 2 holds copy 900004 of title 900002 (Confirmed)',
    $$INSERT INTO reservations(reservation_id, user_id, book_id, book_copy_id, expiration_date, status, confirmed_by, confirmed_at)
      VALUES (900004, 900002, 900002, 900004, CURRENT_TIMESTAMP + interval '72 hours', 'Confirmed', 900003, CURRENT_TIMESTAMP)$$);
SELECT pg_temp.expect_error('loans: loan from a reservation for a DIFFERENT reader rejected (BR-13)',
    $$INSERT INTO loans(user_id, book_copy_id, reservation_id, due_date) VALUES (900001,900004,900004,CURRENT_TIMESTAMP + interval '14 days')$$, '23503');
SELECT pg_temp.expect_error('loans: loan from a reservation with a DIFFERENT copy rejected (BR-13)',
    $$INSERT INTO loans(user_id, book_copy_id, reservation_id, due_date) VALUES (900002,900003,900004,CURRENT_TIMESTAMP + interval '14 days')$$, '23503');
SELECT pg_temp.expect_ok('loans: loan from a reservation with the same reader and copy accepted',
    $$INSERT INTO loans(loan_id, user_id, book_copy_id, reservation_id, due_date) VALUES (900001,900002,900004,900004,CURRENT_TIMESTAMP + interval '14 days')$$);
SELECT pg_temp.assert_true('loans: code is generated by the database default (TX-<number>)',
    (SELECT loan_code ~ '^TX-[0-9]+$' FROM loans WHERE loan_id = 900001));
SELECT pg_temp.expect_error('loans: a copy cannot have two active loans (BR-38/39)',
    $$INSERT INTO loans(user_id, book_copy_id, due_date) VALUES (900001,900004,CURRENT_TIMESTAMP + interval '14 days')$$, '23505');
SELECT pg_temp.expect_error('loans: one reservation cannot create two loans',
    $$INSERT INTO loans(user_id, book_copy_id, reservation_id, due_date) VALUES (900002,900004,900004,CURRENT_TIMESTAMP + interval '14 days')$$, '23505');
SELECT pg_temp.expect_error('loans: renew_count 2 rejected (BR-03)',
    $$INSERT INTO loans(user_id, book_copy_id, due_date, renew_count) VALUES (900001,900003,CURRENT_TIMESTAMP + interval '14 days',2)$$, '23514');
SELECT pg_temp.expect_error('loans: due_date must be after borrow_date',
    $$INSERT INTO loans(user_id, book_copy_id, due_date) VALUES (900001,900003,CURRENT_TIMESTAMP)$$, '23514');
SELECT pg_temp.expect_error('loans: Returned without return_date rejected',
    $$INSERT INTO loans(user_id, book_copy_id, due_date, status, return_condition) VALUES (900001,900003,CURRENT_TIMESTAMP + interval '14 days','Returned','Good')$$, '23514');
SELECT pg_temp.expect_error('loans: Returned without return_condition rejected (UC-11)',
    $$INSERT INTO loans(user_id, book_copy_id, due_date, status, return_date) VALUES (900001,900003,CURRENT_TIMESTAMP + interval '14 days','Returned',CURRENT_TIMESTAMP)$$, '23514');
SELECT pg_temp.expect_ok('loans: return the loan (Good)',
    $$UPDATE loans SET status = 'Returned', return_date = CURRENT_TIMESTAMP, return_condition = 'Good' WHERE loan_id = 900001$$);
SELECT pg_temp.expect_ok('loans: after return the copy can be borrowed again',
    $$INSERT INTO loans(loan_id, user_id, book_copy_id, due_date) VALUES (900002,900001,900004,CURRENT_TIMESTAMP + interval '14 days')$$);

-- ---------------------------------------------------------------- fines
SELECT pg_temp.expect_ok('fines: overdue fine',
    $$INSERT INTO fines(loan_id, fine_type, overdue_days, amount, reason) VALUES (900001,'Overdue',3,15000,'3 days late')$$);
SELECT pg_temp.expect_error('fines: second fine of the same type on one loan rejected (no double charge)',
    $$INSERT INTO fines(loan_id, fine_type, overdue_days, amount, reason) VALUES (900001,'Overdue',3,15000,'again')$$, '23505');
SELECT pg_temp.expect_ok('fines: Lost compensation on the same loan allowed (BR-05 + BR-06)',
    $$INSERT INTO fines(loan_id, fine_type, overdue_days, amount, reason) VALUES (900001,'Lost',0,120000,'lost book')$$);
SELECT pg_temp.expect_error('fines: amount 0 rejected',
    $$INSERT INTO fines(loan_id, fine_type, overdue_days, amount, reason) VALUES (900001,'Damaged',0,0,'x')$$, '23514');
SELECT pg_temp.expect_error('fines: Paid without payment method rejected (BR-16)',
    $$UPDATE fines SET status = 'Paid', paid_at = CURRENT_TIMESTAMP WHERE loan_id = 900001 AND fine_type = 'Overdue'$$, '23514');
SELECT pg_temp.expect_ok('fines: Paid by cash accepted',
    $$UPDATE fines SET status = 'Paid', paid_at = CURRENT_TIMESTAMP, payment_method = 'Cash', collected_by = 900003 WHERE loan_id = 900001 AND fine_type = 'Overdue'$$);

-- ---------------------------------------------------------------- config, OTP, audit, history protection
SELECT pg_temp.expect_error('config: MaxBooks = 0 rejected (BR-35)',
    $$UPDATE system_configs SET config_value = '0'::jsonb WHERE config_key = 'MaxBooks'$$, '23514');
SELECT pg_temp.expect_error('config: LoanDays as a string rejected',
    $$UPDATE system_configs SET config_value = '"abc"'::jsonb WHERE config_key = 'LoanDays'$$, '23514');
SELECT pg_temp.expect_error('config: SmtpEnableSsl must be boolean',
    $$UPDATE system_configs SET config_value = '1'::jsonb WHERE config_key = 'SmtpEnableSsl'$$, '23514');
SELECT pg_temp.expect_ok('config: valid MaxBooks update accepted',
    $$UPDATE system_configs SET config_value = '6'::jsonb WHERE config_key = 'MaxBooks'$$);
SELECT pg_temp.assert_true('config: seed contains the four BR-35 parameters',
    (SELECT count(*) = 4 FROM system_configs WHERE config_key IN ('MaxBooks','LoanDays','FineRate','ReserveHours')));
INSERT INTO password_reset_otps(user_id, otp_hash, expires_at) VALUES (900001, 'hash-1', CURRENT_TIMESTAMP + interval '5 minutes');
SELECT pg_temp.expect_error('otp: a second outstanding OTP for the same user rejected',
    $$INSERT INTO password_reset_otps(user_id, otp_hash, expires_at) VALUES (900001,'hash-2',CURRENT_TIMESTAMP + interval '5 minutes')$$, '23505');
SELECT pg_temp.expect_ok('otp: consume the old OTP',
    $$UPDATE password_reset_otps SET consumed_at = CURRENT_TIMESTAMP WHERE user_id = 900001$$);
SELECT pg_temp.expect_ok('otp: a new OTP can be issued afterwards (inet column accepts an address)',
    $$INSERT INTO password_reset_otps(user_id, otp_hash, expires_at, requested_ip) VALUES (900001,'hash-3',CURRENT_TIMESTAMP + interval '5 minutes','192.0.2.10')$$);
INSERT INTO audit_logs(user_id, action, details, ip_address) VALUES (900001, 'Login', '{"result":"ok"}'::jsonb, '192.0.2.10');
SELECT pg_temp.expect_error('audit_logs: UPDATE rejected (BR-36, trigger)',
    $$UPDATE audit_logs SET action = 'tampered'$$, '23001');
SELECT pg_temp.expect_error('audit_logs: DELETE rejected (BR-36, trigger)',
    $$DELETE FROM audit_logs$$, '23001');
SELECT pg_temp.expect_error('users: a reader with loan/audit history cannot be deleted',
    $$DELETE FROM users WHERE user_id = 900001$$, '23503');
SELECT pg_temp.expect_error('book_copies: a copy with loan history cannot be deleted',
    $$DELETE FROM book_copies WHERE book_copy_id = 900004$$, '23503');

-- ---------------------------------------------------------------- catalog search_text & GIN index (BE-201)
SELECT pg_temp.assert_true('search: pg_trgm and unaccent extensions are installed',
    (SELECT count(*) = 2 FROM pg_extension WHERE extname IN ('pg_trgm', 'unaccent')));
SELECT pg_temp.assert_true('search: ix_books_search_text_gin uses gin_trgm_ops',
    EXISTS (
        SELECT 1 FROM pg_indexes
        WHERE schemaname = 'public' AND tablename = 'books' AND indexname = 'ix_books_search_text_gin'
          AND indexdef ILIKE '%USING gin%' AND indexdef ILIKE '%gin_trgm_ops%'
    ));
INSERT INTO authors(author_id, author_name) VALUES (900002, 'Đồng Tác Giả Đỗ') ON CONFLICT DO NOTHING;
INSERT INTO book_authors(book_id, author_id, author_order) VALUES (900001, 900002, 2) ON CONFLICT DO NOTHING;
SELECT pg_temp.assert_true('search: trigger populates search_text for all co-authors without accents',
    (SELECT search_text LIKE '%dong tac gia do%' FROM books WHERE book_id = 900001));
UPDATE authors SET author_name = 'Tên Đã Đổi' WHERE author_id = 900002;
SELECT pg_temp.assert_true('search: updating author_name refreshes books.search_text',
    (SELECT search_text LIKE '%ten da doi%' FROM books WHERE book_id = 900001));

ROLLBACK;
