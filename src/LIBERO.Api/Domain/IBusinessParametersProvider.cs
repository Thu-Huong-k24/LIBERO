namespace LIBERO.Api.Domain;

/// <summary>Nguồn tham số nghiệp vụ, đọc tại thời điểm giao dịch (BR-35: có hiệu lực ngay, không hồi tố).</summary>
public interface IBusinessParametersProvider
{
    Task<BusinessParameters> GetAsync(CancellationToken ct = default);
}
