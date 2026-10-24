using System.ComponentModel.DataAnnotations;

namespace LIBERO.Contracts.Admin;

/// <summary>Cập nhật tham số nghiệp vụ. UC-15 [E1]: giá trị phải là số dương. Hiệu lực cho giao dịch tiếp theo, không hồi tố (BR-35).</summary>
public sealed class UpdateBusinessParametersRequest
{
    [Range(1, int.MaxValue)]
    public required int MaxBooks { get; init; }

    [Range(1, int.MaxValue)]
    public required int LoanDays { get; init; }

    [Range(0.01, double.MaxValue)]
    public required decimal FineRate { get; init; }

    [Range(1, int.MaxValue)]
    public required int ReserveHours { get; init; }
}
