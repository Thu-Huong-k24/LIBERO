using LIBERO.Api.Data.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace LIBERO.Api.Data.Configurations;

internal sealed class ReservationConfiguration : IEntityTypeConfiguration<Reservation>
{
    public void Configure(EntityTypeBuilder<Reservation> b)
    {
        b.ToTable("reservations", t =>
        {
            t.HasCheckConstraint("reservations_status_check",
                "status IN ('Pending','Confirmed','Completed','Cancelled','Rejected','Expired')");
            t.HasCheckConstraint("ck_reservation_code_not_blank", "length(btrim(reservation_code)) > 0");
            t.HasCheckConstraint("ck_reservation_expiration", "expiration_date > reserved_at");
            // BR-04: đặt giữ online giữ ngay một bản sao vật lý.
            t.HasCheckConstraint("ck_reservation_active_copy",
                "status NOT IN ('Pending','Confirmed') OR book_copy_id IS NOT NULL");
            t.HasCheckConstraint("ck_reservation_confirmed_fields", "status <> 'Confirmed' OR confirmed_at IS NOT NULL");
            // Đơn đang mở (Pending/Confirmed) chưa có closed_at; mọi trạng thái cuối đều có.
            t.HasCheckConstraint("ck_reservation_closed_fields",
                "(status IN ('Pending','Confirmed')) = (closed_at IS NULL)");
        });

        b.HasKey(x => x.ReservationId).HasName("reservations_pkey");
        b.Property(x => x.ReservationCode).HasMaxLength(30)
            .HasDefaultValueSql($"('RS-' || nextval('{SequenceNames.ReservationCode}')::text)");
        b.Property(x => x.ReservedAt).DefaultNow();
        b.Property(x => x.Status).HasConversion<string>().HasMaxLength(20).DefaultSql("'Pending'");
        b.Property(x => x.RejectionReason).HasMaxLength(500);
        b.Property(x => x.CreatedAt).DefaultNow();

        b.HasOne(x => x.User).WithMany().HasForeignKey(x => x.UserId)
            .HasConstraintName("reservations_user_id_fkey").OnDelete(DeleteBehavior.Restrict);
        b.HasOne(x => x.Book).WithMany().HasForeignKey(x => x.BookId)
            .HasConstraintName("reservations_book_id_fkey").OnDelete(DeleteBehavior.Restrict);
        b.HasOne<User>().WithMany().HasForeignKey(x => x.ConfirmedBy)
            .HasConstraintName("reservations_confirmed_by_fkey").OnDelete(DeleteBehavior.SetNull);
        // Khóa ngoại composite: bản sao được giữ phải là bản sao CỦA đầu sách được đặt (bỏ qua khi book_copy_id NULL).
        b.HasOne(x => x.BookCopy).WithMany().HasForeignKey(x => new { x.BookCopyId, x.BookId })
            .HasPrincipalKey(c => new { c.BookCopyId, c.BookId })
            .HasConstraintName("fk_reservations_copy_book").OnDelete(DeleteBehavior.Restrict);

        b.HasIndex(x => x.ReservationCode).IsUnique().HasDatabaseName("uq_reservations_code");
        // Đích khóa ngoại composite của loans (BR-13). Cột book_copy_id nullable nên EF không cho làm khóa phụ;
        // ràng buộc fk_loans_reservation_match được tạo bằng SQL trong migration.
        b.HasIndex(x => new { x.ReservationId, x.UserId, x.BookCopyId }).IsUnique()
            .HasDatabaseName("uq_reservations_id_user_copy");
        b.HasIndex(x => new { x.UserId, x.Status }).HasDatabaseName("ix_reservations_user_status");
        b.HasIndex(x => new { x.BookId, x.Status }).HasDatabaseName("ix_reservations_book_status");
        b.HasIndex(x => x.ExpirationDate).HasDatabaseName("ix_reservations_expiration")
            .HasFilter("status IN ('Pending','Confirmed')");
        // BR-04/BR-38/BR-39: một bản sao vật lý chỉ thuộc tối đa một đơn đang mở.
        b.HasIndex(x => x.BookCopyId).IsUnique().HasDatabaseName("uq_reservations_copy_active")
            .HasFilter("status IN ('Pending','Confirmed')");
        // BR-15: mỗi độc giả tối đa một đơn đang mở cho mỗi đầu sách.
        b.HasIndex(x => new { x.UserId, x.BookId }).IsUnique().HasDatabaseName("uq_reservations_user_book_active")
            .HasFilter("status IN ('Pending','Confirmed')");
    }
}

internal sealed class LoanConfiguration : IEntityTypeConfiguration<Loan>
{
    public void Configure(EntityTypeBuilder<Loan> b)
    {
        b.ToTable("loans", t =>
        {
            t.HasCheckConstraint("loans_return_condition_check",
                "return_condition IS NULL OR return_condition IN ('Good','Damaged','Lost')");
            t.HasCheckConstraint("loans_renew_count_check", "renew_count BETWEEN 0 AND 1");
            t.HasCheckConstraint("loans_status_check", "status IN ('Borrowed','Returned','Overdue')");
            t.HasCheckConstraint("ck_loan_code_not_blank", "length(btrim(loan_code)) > 0");
            t.HasCheckConstraint("ck_loan_dates", "due_date > borrow_date");
            // UC-11: phiếu đã trả có thời điểm trả và tình trạng; phiếu đang mở thì không.
            t.HasCheckConstraint("ck_loan_return_fields", "(status = 'Returned') = (return_date IS NOT NULL)");
            t.HasCheckConstraint("ck_loan_return_condition", "(status = 'Returned') = (return_condition IS NOT NULL)");
            t.HasCheckConstraint("ck_loan_return_after_borrow", "return_date IS NULL OR return_date >= borrow_date");
        });

        b.HasKey(x => x.LoanId).HasName("loans_pkey");
        b.Property(x => x.LoanCode).HasMaxLength(30)
            .HasDefaultValueSql($"('TX-' || nextval('{SequenceNames.LoanCode}')::text)");
        b.Property(x => x.BorrowDate).DefaultNow();
        b.Property(x => x.ReturnCondition).HasConversion<string>().HasMaxLength(20);
        b.Property(x => x.RenewCount).DefaultSql("0");
        b.Property(x => x.Status).HasConversion<string>().HasMaxLength(20).DefaultSql("'Borrowed'");
        b.Property(x => x.Notes).HasMaxLength(500);
        b.Property(x => x.CreatedAt).DefaultNow();

        b.HasOne(x => x.User).WithMany().HasForeignKey(x => x.UserId)
            .HasConstraintName("loans_user_id_fkey").OnDelete(DeleteBehavior.Restrict);
        b.HasOne(x => x.BookCopy).WithMany().HasForeignKey(x => x.BookCopyId)
            .HasConstraintName("loans_book_copy_id_fkey").OnDelete(DeleteBehavior.Restrict);
        b.HasOne<User>().WithMany().HasForeignKey(x => x.LibrarianId)
            .HasConstraintName("loans_librarian_id_fkey").OnDelete(DeleteBehavior.SetNull);

        b.HasIndex(x => x.LoanCode).IsUnique().HasDatabaseName("uq_loans_code");
        b.HasIndex(x => x.ReservationId).IsUnique().HasDatabaseName("uq_loans_reservation");
        // BR-38/BR-39: tối đa một phiếu đang mở cho mỗi bản sao vật lý.
        b.HasIndex(x => x.BookCopyId).IsUnique().HasDatabaseName("uq_loans_active_copy")
            .HasFilter("status IN ('Borrowed','Overdue')");
        b.HasIndex(x => new { x.UserId, x.Status }).HasDatabaseName("ix_loans_user_status");
        b.HasIndex(x => new { x.BookCopyId, x.BorrowDate }).IsDescending(false, true).HasDatabaseName("ix_loans_book_copy");
        b.HasIndex(x => x.DueDate).HasDatabaseName("ix_loans_due_date").HasFilter("status IN ('Borrowed','Overdue')");
    }
}

internal sealed class FineConfiguration : IEntityTypeConfiguration<Fine>
{
    public void Configure(EntityTypeBuilder<Fine> b)
    {
        b.ToTable("fines", t =>
        {
            t.HasCheckConstraint("fines_fine_type_check", "fine_type IN ('Overdue','Damaged','Lost')");
            t.HasCheckConstraint("fines_overdue_days_check", "overdue_days >= 0");
            t.HasCheckConstraint("fines_amount_check", "amount > 0");
            t.HasCheckConstraint("fines_status_check", "status IN ('Unpaid','Paid')");
            t.HasCheckConstraint("fines_payment_method_check", "payment_method IS NULL OR payment_method IN ('Cash')");
            t.HasCheckConstraint("ck_fine_paid_fields", "(status = 'Paid') = (paid_at IS NOT NULL)");
            t.HasCheckConstraint("ck_fine_cash_method", "status <> 'Paid' OR payment_method IS NOT NULL");
            t.HasCheckConstraint("ck_fine_overdue_days",
                "(fine_type = 'Overdue' AND overdue_days > 0) OR (fine_type <> 'Overdue' AND overdue_days = 0)");
        });

        b.HasKey(x => x.FineId).HasName("fines_pkey");
        b.Property(x => x.FineType).HasConversion<string>().HasMaxLength(20);
        b.Property(x => x.OverdueDays).DefaultSql("0");
        b.Property(x => x.Amount).HasPrecision(12, 2);
        b.Property(x => x.Reason).HasMaxLength(500);
        b.Property(x => x.Status).HasConversion<string>().HasMaxLength(20).DefaultSql("'Unpaid'");
        b.Property(x => x.AssessedAt).DefaultNow();
        b.Property(x => x.PaymentMethod).HasMaxLength(20);

        b.HasOne(x => x.Loan).WithMany().HasForeignKey(x => x.LoanId)
            .HasConstraintName("fines_loan_id_fkey").OnDelete(DeleteBehavior.Restrict);
        b.HasOne<User>().WithMany().HasForeignKey(x => x.CollectedBy)
            .HasConstraintName("fines_collected_by_fkey").OnDelete(DeleteBehavior.SetNull);

        // Mỗi phiếu có tối đa một khoản phạt mỗi loại, nên xử lý lặp không thể tính phạt hai lần.
        b.HasIndex(x => new { x.LoanId, x.FineType }).IsUnique().HasDatabaseName("uq_fines_loan_type");
        b.HasIndex(x => new { x.LoanId, x.Status }).HasDatabaseName("ix_fines_loan_status");
    }
}

internal sealed class ReviewConfiguration : IEntityTypeConfiguration<Review>
{
    public void Configure(EntityTypeBuilder<Review> b)
    {
        b.ToTable("reviews", t =>
        {
            t.HasCheckConstraint("reviews_rating_check", "rating BETWEEN 1 AND 5");
            // BR-24: bắt buộc có nhận xét, tối đa 1000 ký tự.
            t.HasCheckConstraint("reviews_comment_check", "length(btrim(comment)) > 0");
        });

        b.HasKey(x => x.ReviewId).HasName("reviews_pkey");
        b.Property(x => x.Comment).HasMaxLength(1000);
        b.Property(x => x.CreatedAt).DefaultNow();
        b.Property(x => x.UpdatedAt).DefaultNow();

        b.HasOne<User>().WithMany().HasForeignKey(x => x.UserId)
            .HasConstraintName("reviews_user_id_fkey").OnDelete(DeleteBehavior.Restrict);
        b.HasOne<Book>().WithMany().HasForeignKey(x => x.BookId)
            .HasConstraintName("reviews_book_id_fkey").OnDelete(DeleteBehavior.Restrict);

        b.HasIndex(x => new { x.UserId, x.BookId }).IsUnique().HasDatabaseName("uq_reviews_user_book");
        b.HasIndex(x => new { x.BookId, x.CreatedAt }).IsDescending(false, true).HasDatabaseName("ix_reviews_book_created");
    }
}

internal sealed class WishlistConfiguration : IEntityTypeConfiguration<Wishlist>
{
    public void Configure(EntityTypeBuilder<Wishlist> b)
    {
        b.ToTable("wishlists");
        b.HasKey(x => new { x.UserId, x.BookId }).HasName("wishlists_pkey");
        b.Property(x => x.CreatedAt).DefaultNow();

        b.HasOne<User>().WithMany().HasForeignKey(x => x.UserId)
            .HasConstraintName("wishlists_user_id_fkey").OnDelete(DeleteBehavior.Cascade);
        b.HasOne<Book>().WithMany().HasForeignKey(x => x.BookId)
            .HasConstraintName("wishlists_book_id_fkey").OnDelete(DeleteBehavior.Cascade);
    }
}

internal sealed class NotificationConfiguration : IEntityTypeConfiguration<Notification>
{
    public void Configure(EntityTypeBuilder<Notification> b)
    {
        b.ToTable("notifications", t =>
        {
            t.HasCheckConstraint("notifications_notification_type_check",
                "notification_type IN ('Error','Warning','Success','Info')");
            t.HasCheckConstraint("ck_notification_read_fields", "is_read = (read_at IS NOT NULL)");
        });

        b.HasKey(x => x.NotificationId).HasName("notifications_pkey");
        b.Property(x => x.NotificationType).HasConversion<string>().HasMaxLength(20);
        b.Property(x => x.Title).HasMaxLength(150);
        b.Property(x => x.Message).HasMaxLength(500);
        b.Property(x => x.TargetScreen).HasMaxLength(30);
        b.Property(x => x.TargetTab).HasMaxLength(30);
        b.Property(x => x.TargetRefId).HasMaxLength(50);
        b.Property(x => x.IsImportant).DefaultSql("FALSE");
        b.Property(x => x.IsRead).DefaultSql("FALSE");
        b.Property(x => x.CreatedAt).DefaultNow();

        b.HasOne<User>().WithMany().HasForeignKey(x => x.UserId)
            .HasConstraintName("notifications_user_id_fkey").OnDelete(DeleteBehavior.Cascade);

        // Hai index trên cùng cặp cột nên phải là index có tên (nếu không EF gộp thành một).
        b.HasIndex(x => new { x.UserId, x.CreatedAt }, "ix_notifications_user_created")
            .IsDescending(false, true);
        b.HasIndex(x => new { x.UserId, x.CreatedAt }, "ix_notifications_user_unread")
            .IsDescending(false, true).HasFilter("is_read = FALSE");
    }
}

internal sealed class EmailOutboxConfiguration : IEntityTypeConfiguration<EmailOutbox>
{
    public void Configure(EntityTypeBuilder<EmailOutbox> b)
    {
        b.ToTable("email_outbox", t =>
        {
            t.HasCheckConstraint("email_outbox_status_check", "status IN ('Pending','Sent','Failed')");
            t.HasCheckConstraint("email_outbox_attempts_check", "attempts >= 0");
            t.HasCheckConstraint("ck_email_outbox_sent_fields", "(status = 'Sent') = (sent_at IS NOT NULL)");
            t.HasCheckConstraint("ck_email_outbox_pending_has_body", "status <> 'Pending' OR body IS NOT NULL");
        });

        b.HasKey(x => x.EmailId).HasName("email_outbox_pkey");
        b.Property(x => x.ToAddress).HasMaxLength(255);
        b.Property(x => x.Subject).HasMaxLength(200);
        b.Property(x => x.DedupeKey).HasMaxLength(100);
        b.Property(x => x.Status).HasConversion<string>().HasMaxLength(10).DefaultSql("'Pending'");
        b.Property(x => x.Attempts).DefaultSql("0");
        b.Property(x => x.NextAttemptAt).DefaultNow();
        b.Property(x => x.LastError).HasMaxLength(500);
        b.Property(x => x.CreatedAt).DefaultNow();

        b.HasOne<User>().WithMany().HasForeignKey(x => x.UserId)
            .HasConstraintName("email_outbox_user_id_fkey").OnDelete(DeleteBehavior.SetNull);

        b.HasIndex(x => x.NextAttemptAt, "ix_email_outbox_due").HasFilter("status = 'Pending'");
        b.HasIndex(x => x.DedupeKey, "uq_email_outbox_dedupe").IsUnique().HasFilter("dedupe_key IS NOT NULL");
    }
}
