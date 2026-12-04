using System.Net;
using LIBERO.Contracts.Users;

namespace LIBERO.Api.Data.Entities;

// Entity EF khớp từng cột của database/scripts/0001_init_schema.sql (schema chuẩn, CLAUDE.md §4).
// Quy ước: tên thuộc tính PascalCase ↔ cột snake_case (xem LiberoDbContext); khóa BIGINT ↔ long
// (Contracts dùng int, adapter đổi kiểu có kiểm tràn); mọi thời gian là DateTimeOffset UTC (timestamptz).

/// <summary>Bảng <c>users</c> (độc giả, thủ thư, admin).</summary>
public class User
{
    public long UserId { get; set; }

    public required string UserCode { get; set; }
    public required string FullName { get; set; }

    /// <summary>BR-26: luôn chữ thường (CHECK <c>ck_users_email_lower</c>).</summary>
    public required string Email { get; set; }

    public string? Phone { get; set; }

    /// <summary>Null với tài khoản do Admin tạo (BR-33) và Admin khởi tạo.</summary>
    public string? IdentityNumber { get; set; }

    /// <summary>Băm BCrypt, không bao giờ trả ra response.</summary>
    public required string PasswordHash { get; set; }

    public UserRole Role { get; set; } = UserRole.Reader;
    public UserStatus Status { get; set; } = UserStatus.Active;
    public int FailedLoginCount { get; set; }
    public string? LockReason { get; set; }
    public DateTimeOffset? LockedAt { get; set; }
    public DateTimeOffset? LastLoginAt { get; set; }

    /// <summary>Để trống = DB gán <c>CURRENT_TIMESTAMP</c>.</summary>
    public DateTimeOffset CreatedAt { get; set; }

    public DateTimeOffset UpdatedAt { get; set; }
}

/// <summary>Bảng <c>password_reset_otps</c>. OTP chỉ lưu dạng băm (BR-31).</summary>
public class PasswordResetOtp
{
    public long OtpId { get; set; }
    public long UserId { get; set; }
    public required string OtpHash { get; set; }
    public DateTimeOffset ExpiresAt { get; set; }
    public int Attempts { get; set; }
    public DateTimeOffset? ConsumedAt { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public IPAddress? RequestedIp { get; set; }

    public User? User { get; set; }
}

/// <summary>Bảng <c>audit_logs</c>: chỉ thêm, DB chặn UPDATE/DELETE bằng trigger (BR-36).</summary>
public class AuditLog
{
    public long AuditLogId { get; set; }
    public long? UserId { get; set; }
    public required string Action { get; set; }
    public string? EntityType { get; set; }
    public string? EntityId { get; set; }

    /// <summary>JSON thô (cột <c>jsonb</c>). Không bao giờ ghi mật khẩu, OTP, token hay secret SMTP vào đây.</summary>
    public string Details { get; set; } = "{}";

    public IPAddress? IpAddress { get; set; }
    public string? UserAgent { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
}

/// <summary>Bảng <c>system_configs</c> (khóa → giá trị JSON, BR-35).</summary>
public class SystemConfig
{
    public required string ConfigKey { get; set; }

    /// <summary>JSON thô (cột <c>jsonb</c>), ví dụ <c>30</c>, <c>true</c>, <c>"smtp.example.com"</c>.</summary>
    public required string ConfigValue { get; set; }

    public string? Description { get; set; }

    /// <summary>True: không trả giá trị ra response (App Password SMTP…).</summary>
    public bool IsSecret { get; set; }

    public long? UpdatedBy { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }
}
