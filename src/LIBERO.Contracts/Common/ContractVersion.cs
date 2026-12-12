namespace LIBERO.Contracts.Common;

/// <summary>
/// Phiên bản hợp đồng FE/BE duy nhất có hiệu lực. Phải khớp <c>&lt;Version&gt;</c> trong LIBERO.Contracts.csproj
/// và mục "Phiên bản" của <c>docs/api-contracts/CONTRACT_MAPPING.md</c>.
/// </summary>
public static class ContractVersion
{
    public const string Current = "2.2.0";
}
