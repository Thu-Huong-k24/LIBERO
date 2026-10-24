using System.Collections.ObjectModel;
using System.Windows.Input;
using System.Windows.Threading;
using LIBERO.Helpers;
using LIBERO.Services.Navigation;
using LIBERO.Services.Notifications;
using LIBERO.Services.Session;
using LIBERO.ViewModels.Base;

namespace LIBERO.ViewModels.Shell;

/// <summary>
/// Ngăn thông báo trượt từ bên phải: danh sách theo vai trò, lọc Tất cả / Chưa đọc,
/// đánh dấu đã đọc và mở màn hình liên quan. IsOpen điều khiển animation, IsVisible giữ lớp phủ
/// hiện đến hết animation đóng.
/// </summary>
public sealed class NotificationDrawerViewModel : ViewModelBase
{
    private readonly ISessionContext _session;
    private readonly INotificationService _notifications;
    private readonly INavigationService _navigation;
    private readonly DispatcherTimer _hideTimer;
    private List<NotificationItemViewModel> _all = new();
    private bool _isOpen;
    private bool _isVisible;
    private bool _showUnreadOnly;

    public NotificationDrawerViewModel(ISessionContext session, INotificationService notifications, INavigationService navigation)
    {
        _session = session;
        _notifications = notifications;
        _navigation = navigation;

        _hideTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(320) };
        _hideTimer.Tick += (_, _) =>
        {
            _hideTimer.Stop();
            IsVisible = false;
        };

        OpenCommand = new RelayCommand(_ => Open());
        CloseCommand = new RelayCommand(_ => Close());
        MarkAllReadCommand = new RelayCommand(_ => MarkAllRead(), _ => UnreadCount > 0);
        ShowAllCommand = new RelayCommand(_ => SetFilter(false));
        ShowUnreadCommand = new RelayCommand(_ => SetFilter(true));

        _session.SessionChanged += (_, _) => Load();
        Load();
    }

    public ObservableCollection<NotificationItemViewModel> VisibleItems { get; } = new();

    public bool IsOpen
    {
        get => _isOpen;
        private set => SetProperty(ref _isOpen, value);
    }

    public bool IsVisible
    {
        get => _isVisible;
        private set => SetProperty(ref _isVisible, value);
    }

    public bool ShowUnreadOnly => _showUnreadOnly;

    public bool ShowAll => !_showUnreadOnly;

    public int TotalCount => _all.Count;

    public int UnreadCount => _all.Count(n => n.IsUnread);

    public bool HasUnread => UnreadCount > 0;

    /// <summary>Có thông báo nghiêm trọng chưa đọc (huy hiệu chuông chuyển đỏ).</summary>
    public bool HasCriticalUnread => _all.Any(n => n.IsUnread && n.IsDanger);

    public string UnreadText => UnreadCount > 0 ? $"{UnreadCount} chưa đọc" : "Đã đọc tất cả";

    public bool IsEmpty => VisibleItems.Count == 0;

    public ICommand OpenCommand { get; }
    public ICommand CloseCommand { get; }
    public ICommand MarkAllReadCommand { get; }
    public ICommand ShowAllCommand { get; }
    public ICommand ShowUnreadCommand { get; }

    public void Open()
    {
        _hideTimer.Stop();
        IsVisible = true;
        IsOpen = true;
    }

    public void Close()
    {
        if (!IsOpen)
        {
            return;
        }

        IsOpen = false;
        if (MotionHelper.AnimationsEnabled)
        {
            _hideTimer.Stop();
            _hideTimer.Start();
        }
        else
        {
            IsVisible = false;
        }
    }

    private void Load()
    {
        _all = _notifications.GetNotifications(_session.CurrentRole)
            .Select(n => new NotificationItemViewModel(n, OpenItem))
            .ToList();
        _showUnreadOnly = false;
        Refresh();
    }

    private void SetFilter(bool unreadOnly)
    {
        _showUnreadOnly = unreadOnly;
        Refresh();
    }

    private void MarkAllRead()
    {
        foreach (var item in _all)
        {
            item.IsRead = true;
        }

        Refresh();
    }

    private void OpenItem(NotificationItemViewModel item)
    {
        item.IsRead = true;
        Refresh();
        Close();

        var model = item.Model;
        if (model.TargetRoute is { } route)
        {
            _navigation.Navigate(route, model.TargetParameter);
        }
    }

    private void Refresh()
    {
        VisibleItems.Clear();
        foreach (var item in _all.Where(n => !_showUnreadOnly || n.IsUnread))
        {
            VisibleItems.Add(item);
        }

        OnPropertyChanged(nameof(ShowUnreadOnly));
        OnPropertyChanged(nameof(ShowAll));
        OnPropertyChanged(nameof(TotalCount));
        OnPropertyChanged(nameof(UnreadCount));
        OnPropertyChanged(nameof(HasUnread));
        OnPropertyChanged(nameof(HasCriticalUnread));
        OnPropertyChanged(nameof(UnreadText));
        OnPropertyChanged(nameof(IsEmpty));
        CommandManager.InvalidateRequerySuggested();
    }
}
