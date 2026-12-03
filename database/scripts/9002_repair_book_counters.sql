-- LIBERO manual repair: recompute books.total_copies / available_copies from book_copies (DR-04, BR-09).
-- NOT run automatically. Use only after 9001 check C1 reports drift (for example after a bulk import), preferably in a maintenance window.
-- total_copies = all physical copies of the title (including Withdrawn); available_copies = copies with status 'Available'.
--   psql -v ON_ERROR_STOP=1 -f database/scripts/9002_repair_book_counters.sql
BEGIN;

UPDATE books AS b
SET total_copies = s.total_copies,
    available_copies = s.available_copies,
    updated_at = CURRENT_TIMESTAMP
FROM (
    SELECT bk.book_id,
           COUNT(c.book_copy_id)::int AS total_copies,
           (COUNT(c.book_copy_id) FILTER (WHERE c.status = 'Available'))::int AS available_copies
    FROM books bk
    LEFT JOIN book_copies c ON c.book_id = bk.book_id
    GROUP BY bk.book_id
) AS s
WHERE s.book_id = b.book_id
  AND (b.total_copies <> s.total_copies OR b.available_copies <> s.available_copies);

COMMIT;
