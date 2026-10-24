using System.Windows.Input;
using LIBERO.Config;
using LIBERO.Models;
using LIBERO.Services.Dialogs;
using LIBERO.Services.Navigation;
using LIBERO.Services.Toasts;
using LIBERO.ViewModels.Base;

namespace LIBERO.ViewModels.Pages;

/// <summary>
/// Trang tạm cho route chưa được triển khai: nêu rõ tên màn hình, nội dung sẽ có và giai đoạn thực hiện.
/// Ở bản demo có thêm khối "kiểm tra khung ứng dụng" (toast, hộp thoại, điều hướng + quay lại).
/// </summary>
public sealed class PlaceholderPageViewModel : PageViewModelBase
{
    private readonly IToastService _toasts;
    private readonly IDialogService _dialogs;

    public PlaceholderPageViewModel(
        AppRoute route,
        PageInfo info,
        object? parameter,
        IReadOnlyList<RouteLinkViewModel> links,
        IToastService toasts,
        IDialogService dialogs)
    {
        Route = route;
        Title = info.Title;
        Subtitle = info.Subtitle;
        PhaseText = $"Sẽ được triển khai ở Giai đoạn {info.Phase}";
        Features = info.Features;
        ParameterText = parameter == null ? null : $"Tham số điều hướng: {parameter}";
        Links = links;
        _toasts = toasts;
        _dialogs = dialogs;

        ShowSuccessToastCommand = new RelayCommand(_ =>
            _toasts.Show("Thông báo thành công từ khung ứng dụng.", ToastKind.Success));
        ShowWarningToastCommand = new RelayCommand(_ =>
            _toasts.Show("Đây là thông báo cảnh báo thử nghiệm.", ToastKind.Warning));
        ShowDangerToastCommand = new RelayCommand(_ =>
            _toasts.Show("Đây là thông báo lỗi thử nghiệm.", ToastKind.Danger));
        ConfirmDialogCommand = new AsyncRelayCommand(async _ =>
        {
            var confirmed = await _dialogs.ConfirmAsync(
                "Xác nhận thao tác?",
                "Đây là hộp thoại xác nhận thử nghiệm. Bạn có thể đóng bằng nút Hủy, nút quay lại góc trên bên trái, phím Esc hoặc nhấn ra ngoài.");
            _toasts.Show(
                confirmed ? "Bạn đã chọn Xác nhận." : "Bạn đã chọn Hủy.",
                confirmed ? ToastKind.Success : ToastKind.Info);
        });
        MessageDialogCommand = new AsyncRelayCommand(_ =>
            _dialogs.ShowMessageAsync("Hộp thoại thông tin", "Hộp thoại thông báo đơn giản chỉ có nút Đóng."));
    }

    public AppRoute Route { get; }
    public string Title { get; }
    public string Subtitle { get; }
    public string PhaseText { get; }
    public IReadOnlyList<string> Features { get; }
    public string? ParameterText { get; }
    public IReadOnlyList<RouteLinkViewModel> Links { get; }

    public bool HasLinks => Links.Count > 0;

    public bool HasParameter => ParameterText != null;

    /// <summary>Khối kiểm tra khung ứng dụng chỉ hiện ở bản demo.</summary>
    public bool ShowDemoTools => AppConfig.IsDemoMode;

    public ICommand ShowSuccessToastCommand { get; }
    public ICommand ShowWarningToastCommand { get; }
    public ICommand ShowDangerToastCommand { get; }
    public ICommand ConfirmDialogCommand { get; }
    public ICommand MessageDialogCommand { get; }
}
