using System;
using System.Net;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace LIBERO.Api.Data.Migrations
{
    /// <inheritdoc />
    public partial class InitialSchema : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateSequence(
                name: "loan_code_seq",
                startValue: 2401L);

            migrationBuilder.CreateSequence(
                name: "reservation_code_seq",
                startValue: 1001L);

            migrationBuilder.CreateTable(
                name: "authors",
                columns: table => new
                {
                    author_id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    author_name = table.Column<string>(type: "character varying(150)", maxLength: 150, nullable: false),
                    biography = table.Column<string>(type: "text", nullable: true),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, defaultValueSql: "CURRENT_TIMESTAMP")
                },
                constraints: table =>
                {
                    table.PrimaryKey("authors_pkey", x => x.author_id);
                });

            migrationBuilder.CreateTable(
                name: "categories",
                columns: table => new
                {
                    category_id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    category_name = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    description = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    is_active = table.Column<bool>(type: "boolean", nullable: false, defaultValueSql: "TRUE"),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, defaultValueSql: "CURRENT_TIMESTAMP")
                },
                constraints: table =>
                {
                    table.PrimaryKey("categories_pkey", x => x.category_id);
                });

            migrationBuilder.CreateTable(
                name: "users",
                columns: table => new
                {
                    user_id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    user_code = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    full_name = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    email = table.Column<string>(type: "character varying(254)", maxLength: 254, nullable: false),
                    phone = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: true),
                    identity_number = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: true),
                    password_hash = table.Column<string>(type: "character varying(255)", maxLength: 255, nullable: false),
                    role = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false, defaultValueSql: "'Reader'"),
                    status = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false, defaultValueSql: "'Active'"),
                    failed_login_count = table.Column<int>(type: "integer", nullable: false, defaultValueSql: "0"),
                    lock_reason = table.Column<string>(type: "character varying(255)", maxLength: 255, nullable: true),
                    locked_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    last_login_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, defaultValueSql: "CURRENT_TIMESTAMP"),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, defaultValueSql: "CURRENT_TIMESTAMP")
                },
                constraints: table =>
                {
                    table.PrimaryKey("users_pkey", x => x.user_id);
                    table.CheckConstraint("ck_users_email_lower", "email = lower(email)");
                    table.CheckConstraint("ck_users_lock_reason", "status <> 'Locked' OR (lock_reason IS NOT NULL AND length(btrim(lock_reason)) > 0)");
                    table.CheckConstraint("ck_users_locked_fields", "(status = 'Locked') = (locked_at IS NOT NULL)");
                    table.CheckConstraint("users_failed_login_count_check", "failed_login_count >= 0");
                    table.CheckConstraint("users_role_check", "role IN ('Reader','Librarian','Admin')");
                    table.CheckConstraint("users_status_check", "status IN ('Active','Locked')");
                });

            migrationBuilder.CreateTable(
                name: "books",
                columns: table => new
                {
                    book_id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    title = table.Column<string>(type: "character varying(250)", maxLength: 250, nullable: false),
                    isbn = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    category_id = table.Column<long>(type: "bigint", nullable: false),
                    publisher = table.Column<string>(type: "character varying(150)", maxLength: 150, nullable: true),
                    publication_year = table.Column<short>(type: "smallint", nullable: true),
                    price = table.Column<decimal>(type: "numeric(12,2)", precision: 12, scale: 2, nullable: false, defaultValueSql: "0"),
                    call_number = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true),
                    shelf_location = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    summary = table.Column<string>(type: "text", nullable: true),
                    cover_image_url = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                    total_copies = table.Column<int>(type: "integer", nullable: false, defaultValueSql: "0"),
                    available_copies = table.Column<int>(type: "integer", nullable: false, defaultValueSql: "0"),
                    rating_average = table.Column<decimal>(type: "numeric(3,2)", precision: 3, scale: 2, nullable: false, defaultValueSql: "0"),
                    rating_count = table.Column<int>(type: "integer", nullable: false, defaultValueSql: "0"),
                    is_active = table.Column<bool>(type: "boolean", nullable: false, defaultValueSql: "TRUE"),
                    search_text = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: false, defaultValueSql: "''"),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, defaultValueSql: "CURRENT_TIMESTAMP"),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, defaultValueSql: "CURRENT_TIMESTAMP")
                },
                constraints: table =>
                {
                    table.PrimaryKey("books_pkey", x => x.book_id);
                    table.CheckConstraint("books_available_copies_check", "available_copies >= 0");
                    table.CheckConstraint("books_price_check", "price >= 0");
                    table.CheckConstraint("books_publication_year_check", "publication_year IS NULL OR publication_year BETWEEN 1000 AND 2200");
                    table.CheckConstraint("books_rating_average_check", "rating_average BETWEEN 0 AND 5");
                    table.CheckConstraint("books_rating_count_check", "rating_count >= 0");
                    table.CheckConstraint("books_total_copies_check", "total_copies >= 0");
                    table.CheckConstraint("ck_books_available_le_total", "available_copies <= total_copies");
                    table.ForeignKey(
                        name: "books_category_id_fkey",
                        column: x => x.category_id,
                        principalTable: "categories",
                        principalColumn: "category_id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "audit_logs",
                columns: table => new
                {
                    audit_log_id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    user_id = table.Column<long>(type: "bigint", nullable: true),
                    action = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    entity_type = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    entity_id = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    details = table.Column<string>(type: "jsonb", nullable: false, defaultValueSql: "'{}'::jsonb"),
                    ip_address = table.Column<IPAddress>(type: "inet", nullable: true),
                    user_agent = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, defaultValueSql: "CURRENT_TIMESTAMP")
                },
                constraints: table =>
                {
                    table.PrimaryKey("audit_logs_pkey", x => x.audit_log_id);
                    table.ForeignKey(
                        name: "audit_logs_user_id_fkey",
                        column: x => x.user_id,
                        principalTable: "users",
                        principalColumn: "user_id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "notifications",
                columns: table => new
                {
                    notification_id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    user_id = table.Column<long>(type: "bigint", nullable: false),
                    notification_type = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    title = table.Column<string>(type: "character varying(150)", maxLength: 150, nullable: false),
                    message = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                    target_screen = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: true),
                    target_tab = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: true),
                    target_ref_id = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true),
                    is_important = table.Column<bool>(type: "boolean", nullable: false, defaultValueSql: "FALSE"),
                    is_read = table.Column<bool>(type: "boolean", nullable: false, defaultValueSql: "FALSE"),
                    read_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, defaultValueSql: "CURRENT_TIMESTAMP")
                },
                constraints: table =>
                {
                    table.PrimaryKey("notifications_pkey", x => x.notification_id);
                    table.CheckConstraint("ck_notification_read_fields", "is_read = (read_at IS NOT NULL)");
                    table.CheckConstraint("notifications_notification_type_check", "notification_type IN ('Error','Warning','Success','Info')");
                    table.ForeignKey(
                        name: "notifications_user_id_fkey",
                        column: x => x.user_id,
                        principalTable: "users",
                        principalColumn: "user_id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "password_reset_otps",
                columns: table => new
                {
                    otp_id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    user_id = table.Column<long>(type: "bigint", nullable: false),
                    otp_hash = table.Column<string>(type: "character varying(255)", maxLength: 255, nullable: false),
                    expires_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    attempts = table.Column<int>(type: "integer", nullable: false, defaultValueSql: "0"),
                    consumed_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, defaultValueSql: "CURRENT_TIMESTAMP"),
                    requested_ip = table.Column<IPAddress>(type: "inet", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("password_reset_otps_pkey", x => x.otp_id);
                    table.CheckConstraint("ck_otp_expiry", "expires_at > created_at");
                    table.CheckConstraint("password_reset_otps_attempts_check", "attempts >= 0");
                    table.ForeignKey(
                        name: "password_reset_otps_user_id_fkey",
                        column: x => x.user_id,
                        principalTable: "users",
                        principalColumn: "user_id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "system_configs",
                columns: table => new
                {
                    config_key = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    config_value = table.Column<string>(type: "jsonb", nullable: false),
                    description = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    is_secret = table.Column<bool>(type: "boolean", nullable: false, defaultValueSql: "FALSE"),
                    updated_by = table.Column<long>(type: "bigint", nullable: true),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, defaultValueSql: "CURRENT_TIMESTAMP")
                },
                constraints: table =>
                {
                    table.PrimaryKey("system_configs_pkey", x => x.config_key);
                    table.CheckConstraint("ck_system_configs_boolean", "CASE WHEN config_key = 'SmtpEnableSsl' THEN jsonb_typeof(config_value) = 'boolean' ELSE TRUE END");
                    table.CheckConstraint("ck_system_configs_business_positive", "CASE WHEN config_key IN ('MaxBooks','LoanDays','FineRate','ReserveHours')\n     THEN CASE WHEN jsonb_typeof(config_value) = 'number' THEN (config_value #>> '{}')::numeric > 0 ELSE FALSE END\n     ELSE TRUE END");
                    table.CheckConstraint("ck_system_configs_other_numeric", "CASE WHEN config_key IN ('CompensationRate','CompensationFixedFee','OtpTtlMinutes','OtpMaxAttempts',\n                         'MaxFailedLoginAttempts','ReservationExpiryJobMinutes','ReservationExpiryReminderHours',\n                         'LoanDueReminderDays','SmtpPort')\n     THEN CASE WHEN jsonb_typeof(config_value) = 'number' THEN (config_value #>> '{}')::numeric >= 0 ELSE FALSE END\n     ELSE TRUE END");
                    table.ForeignKey(
                        name: "system_configs_updated_by_fkey",
                        column: x => x.updated_by,
                        principalTable: "users",
                        principalColumn: "user_id",
                        onDelete: ReferentialAction.SetNull);
                });

            migrationBuilder.CreateTable(
                name: "book_authors",
                columns: table => new
                {
                    book_id = table.Column<long>(type: "bigint", nullable: false),
                    author_id = table.Column<long>(type: "bigint", nullable: false),
                    author_order = table.Column<short>(type: "smallint", nullable: false, defaultValueSql: "1")
                },
                constraints: table =>
                {
                    table.PrimaryKey("book_authors_pkey", x => new { x.book_id, x.author_id });
                    table.CheckConstraint("book_authors_author_order_check", "author_order > 0");
                    table.ForeignKey(
                        name: "book_authors_author_id_fkey",
                        column: x => x.author_id,
                        principalTable: "authors",
                        principalColumn: "author_id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "book_authors_book_id_fkey",
                        column: x => x.book_id,
                        principalTable: "books",
                        principalColumn: "book_id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "book_copies",
                columns: table => new
                {
                    book_copy_id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    book_id = table.Column<long>(type: "bigint", nullable: false),
                    barcode = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    condition_status = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false, defaultValueSql: "'Good'"),
                    status = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false, defaultValueSql: "'Available'"),
                    floor_label = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: true),
                    shelf_label = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true),
                    acquired_at = table.Column<DateOnly>(type: "date", nullable: true),
                    notes = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, defaultValueSql: "CURRENT_TIMESTAMP")
                },
                constraints: table =>
                {
                    table.PrimaryKey("book_copies_pkey", x => x.book_copy_id);
                    table.UniqueConstraint("uq_book_copies_id_book", x => new { x.book_copy_id, x.book_id });
                    table.CheckConstraint("book_copies_condition_status_check", "condition_status IN ('Good','MinorDamage','Damaged','Lost')");
                    table.CheckConstraint("book_copies_status_check", "status IN ('Available','Reserved','Borrowed','Withdrawn')");
                    table.CheckConstraint("ck_book_copies_damaged_withdrawn", "condition_status NOT IN ('Damaged','Lost') OR status = 'Withdrawn'");
                    table.ForeignKey(
                        name: "book_copies_book_id_fkey",
                        column: x => x.book_id,
                        principalTable: "books",
                        principalColumn: "book_id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "reviews",
                columns: table => new
                {
                    review_id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    user_id = table.Column<long>(type: "bigint", nullable: false),
                    book_id = table.Column<long>(type: "bigint", nullable: false),
                    rating = table.Column<short>(type: "smallint", nullable: false),
                    comment = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, defaultValueSql: "CURRENT_TIMESTAMP"),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, defaultValueSql: "CURRENT_TIMESTAMP")
                },
                constraints: table =>
                {
                    table.PrimaryKey("reviews_pkey", x => x.review_id);
                    table.CheckConstraint("reviews_comment_check", "length(btrim(comment)) > 0");
                    table.CheckConstraint("reviews_rating_check", "rating BETWEEN 1 AND 5");
                    table.ForeignKey(
                        name: "reviews_book_id_fkey",
                        column: x => x.book_id,
                        principalTable: "books",
                        principalColumn: "book_id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "reviews_user_id_fkey",
                        column: x => x.user_id,
                        principalTable: "users",
                        principalColumn: "user_id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "wishlists",
                columns: table => new
                {
                    user_id = table.Column<long>(type: "bigint", nullable: false),
                    book_id = table.Column<long>(type: "bigint", nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, defaultValueSql: "CURRENT_TIMESTAMP")
                },
                constraints: table =>
                {
                    table.PrimaryKey("wishlists_pkey", x => new { x.user_id, x.book_id });
                    table.ForeignKey(
                        name: "wishlists_book_id_fkey",
                        column: x => x.book_id,
                        principalTable: "books",
                        principalColumn: "book_id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "wishlists_user_id_fkey",
                        column: x => x.user_id,
                        principalTable: "users",
                        principalColumn: "user_id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "loans",
                columns: table => new
                {
                    loan_id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    loan_code = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false, defaultValueSql: "('TX-' || nextval('loan_code_seq')::text)"),
                    user_id = table.Column<long>(type: "bigint", nullable: false),
                    book_copy_id = table.Column<long>(type: "bigint", nullable: false),
                    librarian_id = table.Column<long>(type: "bigint", nullable: true),
                    reservation_id = table.Column<long>(type: "bigint", nullable: true),
                    borrow_date = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, defaultValueSql: "CURRENT_TIMESTAMP"),
                    due_date = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    return_date = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    return_condition = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: true),
                    renew_count = table.Column<short>(type: "smallint", nullable: false, defaultValueSql: "0"),
                    status = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false, defaultValueSql: "'Borrowed'"),
                    notes = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, defaultValueSql: "CURRENT_TIMESTAMP")
                },
                constraints: table =>
                {
                    table.PrimaryKey("loans_pkey", x => x.loan_id);
                    table.CheckConstraint("ck_loan_code_not_blank", "length(btrim(loan_code)) > 0");
                    table.CheckConstraint("ck_loan_dates", "due_date > borrow_date");
                    table.CheckConstraint("ck_loan_return_after_borrow", "return_date IS NULL OR return_date >= borrow_date");
                    table.CheckConstraint("ck_loan_return_condition", "(status = 'Returned') = (return_condition IS NOT NULL)");
                    table.CheckConstraint("ck_loan_return_fields", "(status = 'Returned') = (return_date IS NOT NULL)");
                    table.CheckConstraint("loans_renew_count_check", "renew_count BETWEEN 0 AND 1");
                    table.CheckConstraint("loans_return_condition_check", "return_condition IS NULL OR return_condition IN ('Good','Damaged','Lost')");
                    table.CheckConstraint("loans_status_check", "status IN ('Borrowed','Returned','Overdue')");
                    table.ForeignKey(
                        name: "loans_book_copy_id_fkey",
                        column: x => x.book_copy_id,
                        principalTable: "book_copies",
                        principalColumn: "book_copy_id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "loans_librarian_id_fkey",
                        column: x => x.librarian_id,
                        principalTable: "users",
                        principalColumn: "user_id",
                        onDelete: ReferentialAction.SetNull);
                    table.ForeignKey(
                        name: "loans_user_id_fkey",
                        column: x => x.user_id,
                        principalTable: "users",
                        principalColumn: "user_id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "reservations",
                columns: table => new
                {
                    reservation_id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    reservation_code = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false, defaultValueSql: "('RS-' || nextval('reservation_code_seq')::text)"),
                    user_id = table.Column<long>(type: "bigint", nullable: false),
                    book_id = table.Column<long>(type: "bigint", nullable: false),
                    book_copy_id = table.Column<long>(type: "bigint", nullable: true),
                    reserved_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, defaultValueSql: "CURRENT_TIMESTAMP"),
                    expiration_date = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    status = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false, defaultValueSql: "'Pending'"),
                    confirmed_by = table.Column<long>(type: "bigint", nullable: true),
                    confirmed_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    closed_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    rejection_reason = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, defaultValueSql: "CURRENT_TIMESTAMP")
                },
                constraints: table =>
                {
                    table.PrimaryKey("reservations_pkey", x => x.reservation_id);
                    table.CheckConstraint("ck_reservation_active_copy", "status NOT IN ('Pending','Confirmed') OR book_copy_id IS NOT NULL");
                    table.CheckConstraint("ck_reservation_closed_fields", "(status IN ('Pending','Confirmed')) = (closed_at IS NULL)");
                    table.CheckConstraint("ck_reservation_code_not_blank", "length(btrim(reservation_code)) > 0");
                    table.CheckConstraint("ck_reservation_confirmed_fields", "status <> 'Confirmed' OR confirmed_at IS NOT NULL");
                    table.CheckConstraint("ck_reservation_expiration", "expiration_date > reserved_at");
                    table.CheckConstraint("reservations_status_check", "status IN ('Pending','Confirmed','Completed','Cancelled','Rejected','Expired')");
                    table.ForeignKey(
                        name: "fk_reservations_copy_book",
                        columns: x => new { x.book_copy_id, x.book_id },
                        principalTable: "book_copies",
                        principalColumns: new[] { "book_copy_id", "book_id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "reservations_book_id_fkey",
                        column: x => x.book_id,
                        principalTable: "books",
                        principalColumn: "book_id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "reservations_confirmed_by_fkey",
                        column: x => x.confirmed_by,
                        principalTable: "users",
                        principalColumn: "user_id",
                        onDelete: ReferentialAction.SetNull);
                    table.ForeignKey(
                        name: "reservations_user_id_fkey",
                        column: x => x.user_id,
                        principalTable: "users",
                        principalColumn: "user_id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "fines",
                columns: table => new
                {
                    fine_id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    loan_id = table.Column<long>(type: "bigint", nullable: false),
                    fine_type = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    overdue_days = table.Column<int>(type: "integer", nullable: false, defaultValueSql: "0"),
                    amount = table.Column<decimal>(type: "numeric(12,2)", precision: 12, scale: 2, nullable: false),
                    reason = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                    status = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false, defaultValueSql: "'Unpaid'"),
                    assessed_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, defaultValueSql: "CURRENT_TIMESTAMP"),
                    paid_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    collected_by = table.Column<long>(type: "bigint", nullable: true),
                    payment_method = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("fines_pkey", x => x.fine_id);
                    table.CheckConstraint("ck_fine_cash_method", "status <> 'Paid' OR payment_method IS NOT NULL");
                    table.CheckConstraint("ck_fine_overdue_days", "(fine_type = 'Overdue' AND overdue_days > 0) OR (fine_type <> 'Overdue' AND overdue_days = 0)");
                    table.CheckConstraint("ck_fine_paid_fields", "(status = 'Paid') = (paid_at IS NOT NULL)");
                    table.CheckConstraint("fines_amount_check", "amount > 0");
                    table.CheckConstraint("fines_fine_type_check", "fine_type IN ('Overdue','Damaged','Lost')");
                    table.CheckConstraint("fines_overdue_days_check", "overdue_days >= 0");
                    table.CheckConstraint("fines_payment_method_check", "payment_method IS NULL OR payment_method IN ('Cash')");
                    table.CheckConstraint("fines_status_check", "status IN ('Unpaid','Paid')");
                    table.ForeignKey(
                        name: "fines_collected_by_fkey",
                        column: x => x.collected_by,
                        principalTable: "users",
                        principalColumn: "user_id",
                        onDelete: ReferentialAction.SetNull);
                    table.ForeignKey(
                        name: "fines_loan_id_fkey",
                        column: x => x.loan_id,
                        principalTable: "loans",
                        principalColumn: "loan_id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "ix_audit_logs_created",
                table: "audit_logs",
                column: "created_at",
                descending: new bool[0]);

            migrationBuilder.CreateIndex(
                name: "ix_audit_logs_entity",
                table: "audit_logs",
                columns: new[] { "entity_type", "entity_id" });

            migrationBuilder.CreateIndex(
                name: "ix_audit_logs_user_created",
                table: "audit_logs",
                columns: new[] { "user_id", "created_at" },
                descending: new[] { false, true });

            migrationBuilder.CreateIndex(
                name: "ix_book_authors_author",
                table: "book_authors",
                columns: new[] { "author_id", "book_id" });

            migrationBuilder.CreateIndex(
                name: "uq_book_authors_order",
                table: "book_authors",
                columns: new[] { "book_id", "author_order" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_book_copies_book_status",
                table: "book_copies",
                columns: new[] { "book_id", "status" });

            migrationBuilder.CreateIndex(
                name: "ix_book_copies_status",
                table: "book_copies",
                column: "status");

            migrationBuilder.CreateIndex(
                name: "uq_book_copies_barcode",
                table: "book_copies",
                column: "barcode",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_books_category_active",
                table: "books",
                columns: new[] { "category_id", "is_active" });

            migrationBuilder.CreateIndex(
                name: "uq_books_isbn",
                table: "books",
                column: "isbn",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_fines_loan_status",
                table: "fines",
                columns: new[] { "loan_id", "status" });

            migrationBuilder.CreateIndex(
                name: "uq_fines_loan_type",
                table: "fines",
                columns: new[] { "loan_id", "fine_type" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_loans_book_copy",
                table: "loans",
                columns: new[] { "book_copy_id", "borrow_date" },
                descending: new[] { false, true });

            migrationBuilder.CreateIndex(
                name: "ix_loans_due_date",
                table: "loans",
                column: "due_date",
                filter: "status IN ('Borrowed','Overdue')");

            migrationBuilder.CreateIndex(
                name: "ix_loans_user_status",
                table: "loans",
                columns: new[] { "user_id", "status" });

            migrationBuilder.CreateIndex(
                name: "uq_loans_active_copy",
                table: "loans",
                column: "book_copy_id",
                unique: true,
                filter: "status IN ('Borrowed','Overdue')");

            migrationBuilder.CreateIndex(
                name: "uq_loans_code",
                table: "loans",
                column: "loan_code",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "uq_loans_reservation",
                table: "loans",
                column: "reservation_id",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_notifications_user_created",
                table: "notifications",
                columns: new[] { "user_id", "created_at" },
                descending: new[] { false, true });

            migrationBuilder.CreateIndex(
                name: "ix_notifications_user_unread",
                table: "notifications",
                columns: new[] { "user_id", "created_at" },
                descending: new[] { false, true },
                filter: "is_read = FALSE");

            migrationBuilder.CreateIndex(
                name: "ix_otp_user_expiry",
                table: "password_reset_otps",
                columns: new[] { "user_id", "expires_at" },
                descending: new[] { false, true });

            migrationBuilder.CreateIndex(
                name: "uq_otp_user_outstanding",
                table: "password_reset_otps",
                column: "user_id",
                unique: true,
                filter: "consumed_at IS NULL");

            migrationBuilder.CreateIndex(
                name: "ix_reservations_book_status",
                table: "reservations",
                columns: new[] { "book_id", "status" });

            migrationBuilder.CreateIndex(
                name: "ix_reservations_expiration",
                table: "reservations",
                column: "expiration_date",
                filter: "status IN ('Pending','Confirmed')");

            migrationBuilder.CreateIndex(
                name: "ix_reservations_user_status",
                table: "reservations",
                columns: new[] { "user_id", "status" });

            migrationBuilder.CreateIndex(
                name: "uq_reservations_code",
                table: "reservations",
                column: "reservation_code",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "uq_reservations_copy_active",
                table: "reservations",
                column: "book_copy_id",
                unique: true,
                filter: "status IN ('Pending','Confirmed')");

            migrationBuilder.CreateIndex(
                name: "uq_reservations_id_user_copy",
                table: "reservations",
                columns: new[] { "reservation_id", "user_id", "book_copy_id" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "uq_reservations_user_book_active",
                table: "reservations",
                columns: new[] { "user_id", "book_id" },
                unique: true,
                filter: "status IN ('Pending','Confirmed')");

            migrationBuilder.CreateIndex(
                name: "ix_reviews_book_created",
                table: "reviews",
                columns: new[] { "book_id", "created_at" },
                descending: new[] { false, true });

            migrationBuilder.CreateIndex(
                name: "uq_reviews_user_book",
                table: "reviews",
                columns: new[] { "user_id", "book_id" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "uq_users_email",
                table: "users",
                column: "email",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "uq_users_identity_number",
                table: "users",
                column: "identity_number",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "uq_users_user_code",
                table: "users",
                column: "user_code",
                unique: true);

            // ---------------------------------------------------------------------------------------------
            // Phần dưới đây EF không mô hình hóa được nhưng database/scripts/0001_init_schema.sql có. Mô hình/snapshot
            // không biết về chúng nên các migration sau không đụng tới; SchemaParityTests bảo vệ để không lệch script.
            // ---------------------------------------------------------------------------------------------

            // Index biểu thức (EF chưa hỗ trợ).
            // D-06: thể loại tìm-hoặc-tạo theo tên không phân biệt hoa thường.
            migrationBuilder.Sql(
                "CREATE UNIQUE INDEX uq_categories_name_lower ON categories (lower(category_name));");
            migrationBuilder.Sql(
                "CREATE INDEX ix_books_title_lower ON books (lower(title));");

            // BR-13: phiếu tạo từ đơn đặt giữ phải cùng độc giả và cùng bản sao với đơn (bỏ qua khi reservation_id NULL).
            // EF không mô hình hóa được khóa ngoại tham chiếu cột nullable (book_copy_id của reservations).
            migrationBuilder.Sql(
                """
                ALTER TABLE loans ADD CONSTRAINT fk_loans_reservation_match
                    FOREIGN KEY (reservation_id, user_id, book_copy_id)
                    REFERENCES reservations (reservation_id, user_id, book_copy_id) ON DELETE RESTRICT;
                """);

            // BR-36: audit_logs chỉ thêm, kể cả với tài khoản của ứng dụng.
            migrationBuilder.Sql(
                """
                CREATE OR REPLACE FUNCTION fn_audit_logs_append_only()
                RETURNS trigger
                LANGUAGE plpgsql
                AS $$
                BEGIN
                    RAISE EXCEPTION 'audit_logs is append-only (BR-36): % is not allowed', TG_OP
                        USING ERRCODE = 'restrict_violation';
                END;
                $$;
                """);
            migrationBuilder.Sql(
                """
                CREATE OR REPLACE TRIGGER trg_audit_logs_append_only
                    BEFORE UPDATE OR DELETE ON audit_logs
                    FOR EACH ROW EXECUTE FUNCTION fn_audit_logs_append_only();
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // Ngược với phần SQL thô ở cuối Up. Phải bỏ khóa ngoại của loans trước khi bỏ bảng reservations.
            migrationBuilder.Sql("ALTER TABLE loans DROP CONSTRAINT fk_loans_reservation_match;");
            migrationBuilder.Sql("DROP TRIGGER trg_audit_logs_append_only ON audit_logs;");
            migrationBuilder.Sql("DROP FUNCTION fn_audit_logs_append_only();");
            migrationBuilder.Sql("DROP INDEX uq_categories_name_lower;");
            migrationBuilder.Sql("DROP INDEX ix_books_title_lower;");

            migrationBuilder.DropTable(
                name: "audit_logs");

            migrationBuilder.DropTable(
                name: "book_authors");

            migrationBuilder.DropTable(
                name: "fines");

            migrationBuilder.DropTable(
                name: "notifications");

            migrationBuilder.DropTable(
                name: "password_reset_otps");

            migrationBuilder.DropTable(
                name: "reservations");

            migrationBuilder.DropTable(
                name: "reviews");

            migrationBuilder.DropTable(
                name: "system_configs");

            migrationBuilder.DropTable(
                name: "wishlists");

            migrationBuilder.DropTable(
                name: "authors");

            migrationBuilder.DropTable(
                name: "loans");

            migrationBuilder.DropTable(
                name: "book_copies");

            migrationBuilder.DropTable(
                name: "users");

            migrationBuilder.DropTable(
                name: "books");

            migrationBuilder.DropTable(
                name: "categories");

            migrationBuilder.DropSequence(
                name: "loan_code_seq");

            migrationBuilder.DropSequence(
                name: "reservation_code_seq");
        }
    }
}
