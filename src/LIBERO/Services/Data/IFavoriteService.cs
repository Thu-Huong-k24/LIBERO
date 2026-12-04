using LIBERO.Models;

namespace LIBERO.Services.Data;

/// <summary>Sách yêu thích của độc giả (UC-08). Màn hình danh sách yêu thích làm ở Giai đoạn 6.</summary>
public interface IFavoriteService
{
    Task<ServiceResult<bool>> IsFavoriteAsync(string userId, string bookId, CancellationToken cancellationToken = default);

    /// <summary>Thêm nếu chưa có, bỏ nếu đã có; trả về trạng thái yêu thích sau khi đổi.</summary>
    Task<bool> ToggleFavoriteAsync(string userId, string bookId, CancellationToken cancellationToken = default);

    Task<ServiceResult<IReadOnlyList<string>>> GetFavoriteBookIdsAsync(string userId, CancellationToken cancellationToken = default);
}
