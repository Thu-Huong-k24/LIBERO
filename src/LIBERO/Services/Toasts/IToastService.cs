using LIBERO.Models;
using LIBERO.ViewModels.Shell;

namespace LIBERO.Services.Toasts;

/// <summary>Thông báo nhanh (toast) góc trên bên phải; mỗi lúc hiện một thông báo, tự ẩn sau ~3,6 giây.</summary>
public interface IToastService
{
    ToastViewModel? CurrentToast { get; }

    void Show(string message, ToastKind kind = ToastKind.Success, string? title = null);

    void Dismiss();
}
