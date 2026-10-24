using System.Windows.Input;
using LIBERO.Models;
using LIBERO.ViewModels.Base;

namespace LIBERO.ViewModels.Shell;

/// <summary>Bao một AppNotification để hiển thị và mở thông báo.</summary>
public sealed class NotificationItemViewModel : ViewModelBase
{
    private readonly AppNotification _model;

    public NotificationItemViewModel(AppNotification model, Action<NotificationItemViewModel> open)
    {
        _model = model;
        OpenCommand = new RelayCommand(_ => open(this));
    }

    public AppNotification Model => _model;

    public NotificationKind Kind => _model.Kind;
    public string Title => _model.Title;
    public string Message => _model.Message;
    public string TimeText => $"{_model.RelativeTime} · {_model.Time} · {_model.Date}";
    public bool IsDanger => _model.Kind == NotificationKind.Danger;

    public bool IsRead
    {
        get => _model.IsRead;
        set
        {
            if (_model.IsRead == value)
            {
                return;
            }

            _model.IsRead = value;
            OnPropertyChanged();
            OnPropertyChanged(nameof(IsUnread));
        }
    }

    public bool IsUnread => !_model.IsRead;

    public ICommand OpenCommand { get; }
}
