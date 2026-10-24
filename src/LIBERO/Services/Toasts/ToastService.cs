using System.Windows.Threading;
using LIBERO.Models;
using LIBERO.ViewModels.Base;
using LIBERO.ViewModels.Shell;

namespace LIBERO.Services.Toasts;

public sealed class ToastService : ViewModelBase, IToastService
{
    private readonly DispatcherTimer _timer;
    private ToastViewModel? _currentToast;

    public ToastService()
    {
        _timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(3600) };
        _timer.Tick += (_, _) => Dismiss();
    }

    public ToastViewModel? CurrentToast
    {
        get => _currentToast;
        private set => SetProperty(ref _currentToast, value);
    }

    public void Show(string message, ToastKind kind = ToastKind.Success, string? title = null)
    {
        _timer.Stop();
        CurrentToast = new ToastViewModel(kind, title ?? DefaultTitle(kind), message, Dismiss);
        _timer.Start();
    }

    public void Dismiss()
    {
        _timer.Stop();
        CurrentToast = null;
    }

    private static string DefaultTitle(ToastKind kind) => kind switch
    {
        ToastKind.Success => "Thành công",
        ToastKind.Danger => "Có lỗi",
        ToastKind.Warning => "Cảnh báo",
        _ => "Thông báo"
    };
}
