# LIBERO PostgreSQL ERD (v1.1)

Generated from `database/scripts/0001_init_schema.sql` (the authoritative schema). `database/tests/static_consistency_check.py`
verifies that every table and column below exists in the SQL, so this diagram cannot silently drift.

```mermaid
erDiagram
    CATEGORIES ||--o{ BOOKS : "classifies"
    BOOKS ||--o{ BOOK_AUTHORS : "has"
    AUTHORS ||--o{ BOOK_AUTHORS : "writes"
    BOOKS ||--o{ BOOK_COPIES : "has physical copies"
    USERS ||--o{ RESERVATIONS : "places"
    BOOKS ||--o{ RESERVATIONS : "is reserved"
    BOOK_COPIES o|--o{ RESERVATIONS : "allocated to"
    USERS o|--o{ RESERVATIONS : "confirms"
    USERS ||--o{ LOANS : "borrows"
    USERS o|--o{ LOANS : "processes as librarian"
    BOOK_COPIES ||--o{ LOANS : "is loaned"
    RESERVATIONS o|--o| LOANS : "becomes"
    LOANS ||--o{ FINES : "incurs"
    USERS o|--o{ FINES : "collects"
    USERS ||--o{ REVIEWS : "writes"
    BOOKS ||--o{ REVIEWS : "is reviewed"
    USERS ||--o{ WISHLISTS : "saves"
    BOOKS ||--o{ WISHLISTS : "is saved"
    USERS ||--o{ NOTIFICATIONS : "receives"
    USERS ||--o{ PASSWORD_RESET_OTPS : "requests"
    USERS o|--o{ AUDIT_LOGS : "acts"
    USERS o|--o{ SYSTEM_CONFIGS : "updates"
    USERS {
        bigint user_id PK
        varchar user_code UK
        varchar full_name
        varchar email UK
        varchar phone
        varchar identity_number UK
        varchar password_hash
        varchar role
        varchar status
        int failed_login_count
        varchar lock_reason
        timestamptz locked_at
        timestamptz last_login_at
        timestamptz created_at
        timestamptz updated_at
    }
    CATEGORIES {
        bigint category_id PK
        varchar category_name
        varchar description
        boolean is_active
        timestamptz created_at
    }
    AUTHORS {
        bigint author_id PK
        varchar author_name
        text biography
        timestamptz created_at
    }
    BOOKS {
        bigint book_id PK
        varchar title
        varchar isbn UK
        bigint category_id FK
        varchar publisher
        smallint publication_year
        numeric price
        varchar call_number
        varchar shelf_location
        text summary
        varchar cover_image_url
        int total_copies
        int available_copies
        numeric rating_average
        int rating_count
        boolean is_active
        varchar search_text
        timestamptz created_at
        timestamptz updated_at
    }
    BOOK_AUTHORS {
        bigint book_id PK, FK
        bigint author_id PK, FK
        smallint author_order
    }
    BOOK_COPIES {
        bigint book_copy_id PK
        bigint book_id FK
        varchar barcode UK
        varchar condition_status
        varchar status
        varchar floor_label
        varchar shelf_label
        date acquired_at
        varchar notes
        timestamptz created_at
    }
    RESERVATIONS {
        bigint reservation_id PK
        varchar reservation_code UK
        bigint user_id FK
        bigint book_id FK
        bigint book_copy_id FK
        timestamptz reserved_at
        timestamptz expiration_date
        varchar status
        bigint confirmed_by FK
        timestamptz confirmed_at
        timestamptz closed_at
        varchar rejection_reason
        timestamptz created_at
    }
    LOANS {
        bigint loan_id PK
        varchar loan_code UK
        bigint user_id FK
        bigint book_copy_id FK
        bigint librarian_id FK
        bigint reservation_id FK, UK
        timestamptz borrow_date
        timestamptz due_date
        timestamptz return_date
        varchar return_condition
        smallint renew_count
        varchar status
        varchar notes
        timestamptz created_at
    }
    FINES {
        bigint fine_id PK
        bigint loan_id FK
        varchar fine_type
        int overdue_days
        numeric amount
        varchar reason
        varchar status
        timestamptz assessed_at
        timestamptz paid_at
        bigint collected_by FK
        varchar payment_method
    }
    REVIEWS {
        bigint review_id PK
        bigint user_id FK
        bigint book_id FK
        smallint rating
        varchar comment
        timestamptz created_at
        timestamptz updated_at
    }
    WISHLISTS {
        bigint user_id PK, FK
        bigint book_id PK, FK
        timestamptz created_at
    }
    NOTIFICATIONS {
        bigint notification_id PK
        bigint user_id FK
        varchar notification_type
        varchar title
        varchar message
        varchar target_screen
        varchar target_tab
        varchar target_ref_id
        boolean is_important
        boolean is_read
        timestamptz read_at
        timestamptz created_at
    }
    SYSTEM_CONFIGS {
        varchar config_key PK
        jsonb config_value
        varchar description
        boolean is_secret
        bigint updated_by FK
        timestamptz updated_at
    }
    PASSWORD_RESET_OTPS {
        bigint otp_id PK
        bigint user_id FK
        varchar otp_hash
        timestamptz expires_at
        int attempts
        timestamptz consumed_at
        timestamptz created_at
        inet requested_ip
    }
    AUDIT_LOGS {
        bigint audit_log_id PK
        bigint user_id FK
        varchar action
        varchar entity_type
        varchar entity_id
        jsonb details
        inet ip_address
        varchar user_agent
        timestamptz created_at
    }
```

## Rules the diagram cannot show (all enforced in SQL unless marked "service")

| Rule | Where | Requirement |
|---|---|---|
| One active loan per physical copy: unique partial index on `loans(book_copy_id)` where status is Borrowed/Overdue | SQL | BR-38, BR-39 |
| One active reservation per copy: unique partial index on `reservations(book_copy_id)` where Pending/Confirmed | SQL | BR-04, BR-39 |
| One active reservation per reader and title: unique partial index on `reservations(user_id, book_id)` where Pending/Confirmed | SQL | BR-15 |
| A reservation's copy belongs to the reserved title: composite FK `(book_copy_id, book_id)` -> `book_copies` | SQL | BR-04 |
| A loan made from a reservation uses the same reader and copy: composite FK `(reservation_id, user_id, book_copy_id)` -> `reservations`; `loans.reservation_id` unique | SQL | BR-13 |
| One fine per loan and fine type; Paid fines have `paid_at` and a cash payment method | SQL | BR-05, BR-06, BR-16 |
| At most one outstanding OTP per user (unique partial index where `consumed_at IS NULL`) | SQL | BR-31 |
| `audit_logs` is append-only (trigger) | SQL | BR-36 |
| `email` is stored lower-case; category names are unique ignoring case | SQL | BR-26, D-06 |
| Maximum 5 active loans per reader (`system_configs.MaxBooks`) | **service** (lock the reader row) | BR-01 |
| Loan period, renewal window, fine amount, reservation hours | **service** (read `system_configs`) | BR-02, BR-03, BR-05, BR-04 |
| `books.total_copies` / `available_copies` equal the physical copies | **service** in the same transaction; verified by `9001` C1, repaired by `9002` | DR-04, BR-09 |
| Every book has one primary author (`book_authors.author_order = 1`) | **service**; verified by `9001` C7 | provisional design D-DB-01 |
