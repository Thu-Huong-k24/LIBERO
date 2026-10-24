namespace LIBERO.Contracts.Admin;

/// <summary>Cấu hình hệ thống để đọc (SDD "GET /api/admin/config"). Chỉ Admin.</summary>
public sealed class SystemConfigDto
{
    public required BusinessParametersDto Business { get; init; }

    public required SmtpSettingsDto Smtp { get; init; }
}
