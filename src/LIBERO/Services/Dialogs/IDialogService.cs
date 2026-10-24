using LIBERO.ViewModels.Dialogs;

namespace LIBERO.Services.Dialogs;

/// <summary>
/// Hộp thoại dùng chung (hiện ở lớp phủ của khung ứng dụng). Mỗi lúc chỉ có một hộp thoại;
/// mở hộp thoại mới sẽ hủy hộp thoại cũ (kết quả false).
/// </summary>
public interface IDialogService
{
    DialogViewModelBase? ActiveDialog { get; }

    /// <summary>Hiện hộp thoại bất kỳ; trả về true nếu người dùng xác nhận, false nếu hủy/quay lại.</summary>
    Task<bool> ShowAsync(DialogViewModelBase dialog);

    Task<bool> ConfirmAsync(string title, string message, string confirmText = "Xác nhận", string cancelText = "Hủy", bool isDanger = false);

    Task ShowMessageAsync(string title, string message, string closeText = "Đóng");

    /// <summary>Đóng hộp thoại đang mở (kết quả false), vd. khi nhấn Esc.</summary>
    void CancelActive();
}
