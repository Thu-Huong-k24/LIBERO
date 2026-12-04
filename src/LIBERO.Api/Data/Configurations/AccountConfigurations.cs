using LIBERO.Api.Data.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace LIBERO.Api.Data.Configurations;

// Mỗi cấu hình ở đây tương ứng một khối CREATE TABLE trong database/scripts/0001_init_schema.sql.
// Tên ràng buộc/index giống hệt script (PostgreSQL tự đặt <bảng>_<cột>_check, <bảng>_pkey, <bảng>_<cột>_fkey).

internal sealed class UserConfiguration : IEntityTypeConfiguration<User>
{
    public void Configure(EntityTypeBuilder<User> b)
    {
        b.ToTable("users", t =>
        {
            t.HasCheckConstraint("users_role_check", "role IN ('Reader','Librarian','Admin')");
            t.HasCheckConstraint("users_status_check", "status IN ('Active','Locked')");
            t.HasCheckConstraint("users_failed_login_count_check", "failed_login_count >= 0");
            // BR-26: email duy nhất không phân biệt hoa thường; API lưu chữ thường và DB bắt buộc điều đó.
            t.HasCheckConstraint("ck_users_email_lower", "email = lower(email)");
            // BR-28/BR-30: tài khoản khóa có thời điểm và lý do; tài khoản hoạt động không có thời điểm khóa.
            t.HasCheckConstraint("ck_users_locked_fields", "(status = 'Locked') = (locked_at IS NOT NULL)");
            t.HasCheckConstraint("ck_users_lock_reason",
                "status <> 'Locked' OR (lock_reason IS NOT NULL AND length(btrim(lock_reason)) > 0)");
        });

        b.HasKey(x => x.UserId).HasName("users_pkey");
        b.Property(x => x.UserCode).HasMaxLength(20);
        b.Property(x => x.FullName).HasMaxLength(100);
        b.Property(x => x.Email).HasMaxLength(254);
        b.Property(x => x.Phone).HasMaxLength(20);
        b.Property(x => x.IdentityNumber).HasMaxLength(30);
        b.Property(x => x.PasswordHash).HasMaxLength(255);
        b.Property(x => x.Role).HasConversion<string>().HasMaxLength(20).DefaultSql("'Reader'");
        b.Property(x => x.Status).HasConversion<string>().HasMaxLength(20).DefaultSql("'Active'");
        b.Property(x => x.FailedLoginCount).DefaultSql("0");
        b.Property(x => x.LockReason).HasMaxLength(255);
        b.Property(x => x.CreatedAt).DefaultNow();
        b.Property(x => x.UpdatedAt).DefaultNow();

        b.HasIndex(x => x.UserCode).IsUnique().HasDatabaseName("uq_users_user_code");
        b.HasIndex(x => x.Email).IsUnique().HasDatabaseName("uq_users_email");
        b.HasIndex(x => x.IdentityNumber).IsUnique().HasDatabaseName("uq_users_identity_number");
    }
}

internal sealed class PasswordResetOtpConfiguration : IEntityTypeConfiguration<PasswordResetOtp>
{
    public void Configure(EntityTypeBuilder<PasswordResetOtp> b)
    {
        b.ToTable("password_reset_otps", t =>
        {
            t.HasCheckConstraint("password_reset_otps_attempts_check", "attempts >= 0");
            t.HasCheckConstraint("ck_otp_expiry", "expires_at > created_at");
        });

        b.HasKey(x => x.OtpId).HasName("password_reset_otps_pkey");
        b.Property(x => x.OtpHash).HasMaxLength(255);
        b.Property(x => x.Attempts).DefaultSql("0");
        b.Property(x => x.CreatedAt).DefaultNow();
        b.Property(x => x.RequestedIp).HasColumnType("inet");

        b.HasOne(x => x.User).WithMany().HasForeignKey(x => x.UserId)
            .HasConstraintName("password_reset_otps_user_id_fkey").OnDelete(DeleteBehavior.Cascade);

        // Mỗi độc giả tối đa một OTP chưa dùng: phát OTP mới phải vô hiệu hóa OTP cũ trước.
        b.HasIndex(x => x.UserId).IsUnique().HasDatabaseName("uq_otp_user_outstanding")
            .HasFilter("consumed_at IS NULL");
        b.HasIndex(x => new { x.UserId, x.ExpiresAt }).IsDescending(false, true).HasDatabaseName("ix_otp_user_expiry");
    }
}

internal sealed class AuditLogConfiguration : IEntityTypeConfiguration<AuditLog>
{
    public void Configure(EntityTypeBuilder<AuditLog> b)
    {
        b.ToTable("audit_logs");
        b.HasKey(x => x.AuditLogId).HasName("audit_logs_pkey");
        b.Property(x => x.Action).HasMaxLength(100);
        b.Property(x => x.EntityType).HasMaxLength(100);
        b.Property(x => x.EntityId).HasMaxLength(100);
        b.Property(x => x.Details).HasColumnType("jsonb").HasDefaultValueSql("'{}'::jsonb");
        b.Property(x => x.IpAddress).HasColumnType("inet");
        b.Property(x => x.UserAgent).HasMaxLength(500);
        b.Property(x => x.CreatedAt).DefaultNow();

        // RESTRICT (không SET NULL): audit chỉ thêm, người dùng có lịch sử không bị xóa (ẩn danh thay vì xóa).
        b.HasOne<User>().WithMany().HasForeignKey(x => x.UserId)
            .HasConstraintName("audit_logs_user_id_fkey").OnDelete(DeleteBehavior.Restrict);

        b.HasIndex(x => x.CreatedAt).IsDescending().HasDatabaseName("ix_audit_logs_created");
        b.HasIndex(x => new { x.UserId, x.CreatedAt }).IsDescending(false, true).HasDatabaseName("ix_audit_logs_user_created");
        b.HasIndex(x => new { x.EntityType, x.EntityId }).HasDatabaseName("ix_audit_logs_entity");
    }
}

internal sealed class SystemConfigConfiguration : IEntityTypeConfiguration<SystemConfig>
{
    public void Configure(EntityTypeBuilder<SystemConfig> b)
    {
        b.ToTable("system_configs", t =>
        {
            // BR-35: bốn tham số nghiệp vụ phải là số dương.
            t.HasCheckConstraint("ck_system_configs_business_positive", """
                CASE WHEN config_key IN ('MaxBooks','LoanDays','FineRate','ReserveHours')
                     THEN CASE WHEN jsonb_typeof(config_value) = 'number' THEN (config_value #>> '{}')::numeric > 0 ELSE FALSE END
                     ELSE TRUE END
                """);
            // Các thiết lập số khác phải là số không âm.
            t.HasCheckConstraint("ck_system_configs_other_numeric", """
                CASE WHEN config_key IN ('CompensationRate','CompensationFixedFee','OtpTtlMinutes','OtpMaxAttempts',
                                         'MaxFailedLoginAttempts','ReservationExpiryJobMinutes','ReservationExpiryReminderHours',
                                         'LoanDueReminderDays','SmtpPort')
                     THEN CASE WHEN jsonb_typeof(config_value) = 'number' THEN (config_value #>> '{}')::numeric >= 0 ELSE FALSE END
                     ELSE TRUE END
                """);
            t.HasCheckConstraint("ck_system_configs_boolean",
                "CASE WHEN config_key = 'SmtpEnableSsl' THEN jsonb_typeof(config_value) = 'boolean' ELSE TRUE END");
        });

        b.HasKey(x => x.ConfigKey).HasName("system_configs_pkey");
        b.Property(x => x.ConfigKey).HasMaxLength(100);
        b.Property(x => x.ConfigValue).HasColumnType("jsonb");
        b.Property(x => x.Description).HasMaxLength(500);
        b.Property(x => x.IsSecret).DefaultSql("FALSE");
        b.Property(x => x.UpdatedAt).DefaultNow();

        b.HasOne<User>().WithMany().HasForeignKey(x => x.UpdatedBy)
            .HasConstraintName("system_configs_updated_by_fkey").OnDelete(DeleteBehavior.SetNull);
    }
}
