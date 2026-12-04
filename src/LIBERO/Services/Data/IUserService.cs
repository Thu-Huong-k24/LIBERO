using LIBERO.Models;

namespace LIBERO.Services.Data;

/// <summary>Quản lý người dùng (Admin): tạo, sửa, đổi vai trò, khóa/mở khóa (BR-26..BR-34). Mọi thao tác nhạy cảm ghi Audit Log (BR-36).</summary>
public interface IUserService
{
    Task<ServiceResult<PagedResult<LibraryUser>>> GetUsersAsync(UserQuery query, CancellationToken cancellationToken = default);

    Task<ServiceResult<UserSummary>> GetSummaryAsync(CancellationToken cancellationToken = default);

    Task<ServiceResult<LibraryUser?>> GetUserAsync(string id, CancellationToken cancellationToken = default);

    /// <summary>Tạo tài khoản: họ tên, email duy nhất đúng định dạng, mật khẩu tạm ≥ 8 ký tự; mã tự sinh theo tiền tố vai trò (BR-33).</summary>
    Task<ServiceResult<LibraryUser>> CreateAsync(UserDraft draft, CancellationToken cancellationToken = default);

    /// <summary>Sửa thông tin; đổi vai trò (BR-34) bị chặn với chính mình hoặc độc giả còn mượn/đặt giữ/nợ phạt.</summary>
    Task<ServiceResult<LibraryUser>> UpdateAsync(string id, UserDraft draft, CancellationToken cancellationToken = default);

    /// <summary>Khóa tài khoản: bắt buộc có lý do, không tự khóa chính mình (BR-30).</summary>
    Task<ServiceResult<LibraryUser>> LockAsync(string id, string reason, CancellationToken cancellationToken = default);

    Task<ServiceResult<LibraryUser>> UnlockAsync(string id, CancellationToken cancellationToken = default);

    /// <summary>Người dùng tự sửa hồ sơ của mình: chỉ họ tên và số điện thoại (email là định danh duy nhất nên không tự đổi, BR-26).</summary>
    Task<ServiceResult<LibraryUser>> UpdateProfileAsync(string id, string fullName, string phone, CancellationToken cancellationToken = default);

    /// <summary>Đổi mật khẩu: kiểm tra mật khẩu hiện tại, mật khẩu mới ≥ 8 ký tự và khác mật khẩu cũ (BR-27).</summary>
    Task<ServiceResult> ChangePasswordAsync(string id, string currentPassword, string newPassword, CancellationToken cancellationToken = default);
}
