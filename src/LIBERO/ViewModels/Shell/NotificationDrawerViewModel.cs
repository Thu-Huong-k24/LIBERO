using System.Collections.ObjectModel;
using System.Windows.Input;
using System.Windows.Threading;
using LIBERO.Helpers;
using LIBERO.Models;
using LIBERO.Services.Navigation;
using LIBERO.Services.Notifications;
using LIBERO.Services.Session;
using LIBERO.Services.Toasts;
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
    private readonly IToastService? _toasts;
    private readonly DispatcherTimer _hideTimer;
    private List<NotificationItemViewModel> _all = new();
    private bool _isOpen;
    private bool _isVisible;
    private bool _showUnreadOnly;
    private int _totalCount;
    private int _unreadCount;
    private bool _isLoading;
    private bool _isBusyAction;
    private string _errorMessage = string.Empty;
    private int _loadVersion;

    public NotificationDrawerViewModel(
        ISessionContext session,
        INotificationService notifications,
        INavigationService navigation,
        IToastService? toasts = null)
    {
        _session = session;
        _notifications = notifications;
        _navigation = navigation;
        _toasts = toasts;

        _hideTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(320) };
        _hideTimer.Tick += (_, _) =>
        {
            _hideTimer.Stop();
            IsVisible = false;
        };

        OpenCommand = new RelayCommand(_ => Open());
        CloseCommand = new RelayCommand(_ => Close());
        RetryCommand = new AsyncRelayCommand(_ => LoadAsync());
        MarkAllReadCommand = new AsyncRelayCommand(_ => MarkAllReadAsync(), _ => UnreadCount > 0 && !_isBusyAction);
        ShowAllCommand = new RelayCommand(_ => SetFilter(false));
        ShowUnreadCommand = new RelayCommand(_ => SetFilter(true));

        _session.SessionChanged += (_, _) =>
        {
            _showUnreadOnly = false;
            _totalCount = 0;
            _ = LoadAsync();
        };
        _ = LoadAsync();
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

    public int TotalCount => _totalCount;

    public int UnreadCount => _unreadCount;

    public bool HasUnread => _unreadCount > 0;

    /// <summary>Có thông báo nghiêm trọng chưa đọc (huy hiệu chuông chuyển đỏ).</summary>
    public bool HasCriticalUnread => _all.Any(n => n.IsUnread && n.IsDanger);

    public string UnreadText => _unreadCount > 0 ? $"{_unreadCount} chưa đọc" : "Đã đọc tất cả";

    public bool IsLoading
    {
        get => _isLoading;
        private set
        {
            if (SetProperty(ref _isLoading, value))
            {
                OnPropertyChanged(nameof(IsEmpty));
            }
        }
    }

    public string ErrorMessage
    {
        get => _errorMessage;
        private set
        {
            if (SetProperty(ref _errorMessage, value))
            {
                OnPropertyChanged(nameof(HasError));
                OnPropertyChanged(nameof(IsEmpty));
            }
        }
    }

    public bool HasError => _errorMessage.Length > 0;

    public bool IsEmpty => !_isLoading && !HasError && VisibleItems.Count == 0;

    public ICommand OpenCommand { get; }
    public ICommand CloseCommand { get; }
    public ICommand RetryCommand { get; }
    public ICommand MarkAllReadCommand { get; }
    public ICommand ShowAllCommand { get; }
    public ICommand ShowUnreadCommand { get; }

    public void Open()
    {
        _hideTimer.Stop();
        IsVisible = true;
        IsOpen = true;
        if (_session.IsSignedIn)
        {
            _ = LoadAsync();
        }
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

    private async Task LoadAsync()
    {
        var version = ++_loadVersion;
        if (!_session.IsSignedIn)
        {
            _all.Clear();
            _totalCount = 0;
            _unreadCount = 0;
            _showUnreadOnly = false;
            IsLoading = false;
            ErrorMessage = string.Empty;
            Refresh();
            return;
        }

        var unreadOnly = _showUnreadOnly;
        IsLoading = true;
        ErrorMessage = string.Empty;

        var result = await _notifications.GetNotificationsAsync(_session.CurrentRole, unreadOnly);
        if (version != _loadVersion || !_session.IsSignedIn)
        {
            return;
        }

        IsLoading = false;
        if (!result.Success || result.Value is null)
        {
            _all.Clear();
            ErrorMessage = result.Message ?? "Không tải được thông báo.";
            Refresh();
            return;
        }

        var feed = result.Value;
        _all = feed.Items
            .Select(n => new NotificationItemViewModel(n, item => _ = OpenItemAsync(item)))
            .ToList();
        _unreadCount = feed.UnreadCount;
        _totalCount = unreadOnly ? Math.Max(_totalCount, feed.UnreadCount) : feed.TotalCount;
        ErrorMessage = string.Empty;
        Refresh();
    }

    private void SetFilter(bool unreadOnly)
    {
        if (_showUnreadOnly == unreadOnly && !HasError)
        {
            return;
        }

        _showUnreadOnly = unreadOnly;
        _ = LoadAsync();
    }

    private async Task MarkAllReadAsync()
    {
        if (_isBusyAction || _unreadCount == 0)
        {
            return;
        }

        _isBusyAction = true;
        CommandManager.InvalidateRequerySuggested();
        try
        {
            var result = await _notifications.MarkAllAsReadAsync();
            if (!result.Success)
            {
                _toasts?.Show(result.Message ?? "Không đánh dấu được tất cả thông báo.", ToastKind.Warning, "Thông báo");
                return;
            }

            foreach (var item in _all)
            {
                item.IsRead = true;
            }

            _unreadCount = 0;
            Refresh();
        }
        finally
        {
            _isBusyAction = false;
            CommandManager.InvalidateRequerySuggested();
        }
    }

    private async Task OpenItemAsync(NotificationItemViewModel item)
    {
        if (item.IsUnread)
        {
            if (!string.IsNullOrWhiteSpace(item.Model.Id))
            {
                var result = await _notifications.MarkAsReadAsync(item.Model.Id);
                if (!result.Success)
                {
                    _toasts?.Show(result.Message ?? "Không đánh dấu được thông báo đã đọc.", ToastKind.Warning, "Thông báo");
                }
                else
                {
                    item.IsRead = true;
                    _unreadCount = Math.Max(0, _unreadCount - 1);
                    Refresh();
                }
            }
            else
            {
                item.IsRead = true;
                _unreadCount = Math.Max(0, _unreadCount - 1);
                Refresh();
            }
        }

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
