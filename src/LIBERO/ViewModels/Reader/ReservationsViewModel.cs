using System.Collections.ObjectModel;
using System.Windows.Input;
using LIBERO.Data.Mock;
using LIBERO.Models;
using LIBERO.Services.Data;
using LIBERO.Services.Dialogs;
using LIBERO.Services.Navigation;
using LIBERO.Services.Session;
using LIBERO.Services.Toasts;
using LIBERO.ViewModels.Base;
using LIBERO.ViewModels.Pages;
using LIBERO.Services.Time;

namespace LIBERO.ViewModels.Reader;

/// <summary>
/// Sách đã đặt giữ (UC-07): hai tab (đang hiệu lực / đã đóng), lọc bằng ô trên cùng, hủy đơn có xác nhận.
/// Kết quả hủy lấy từ dịch vụ rồi tải lại danh sách, không chỉ báo thành công.
/// </summary>
public sealed class ReservationsViewModel : AsyncPageViewModelBase
{
    private readonly IClock _clock;
    private readonly IReservationService _reservations;
    private readonly ISessionContext _session;
    private readonly IDialogService _dialogs;
    private readonly IToastService _toasts;
    private readonly INavigationService _navigation;

    private List<ReservationRowViewModel> _all = new();
    private string _keyword = string.Empty;
    private int _selectedTab;

    public ReservationsViewModel(
        IReservationService reservations,
        ISessionContext session,
        IDialogService dialogs,
        IToastService toasts,
        INavigationService navigation,
        IClock? clock = null)
    {
        _clock = clock ?? MockClock.Instance;
        _reservations = reservations;
        _session = session;
        _dialogs = dialogs;
        _toasts = toasts;
        _navigation = navigation;

        CancelCommand = new AsyncRelayCommand(CancelReservationAsync);
        OpenBookCommand = new RelayCommand(parameter =>
        {
            if (parameter is ReservationRowViewModel row)
            {
                _navigation.Navigate(AppRoute.BookDetail, row.Book.Id);
            }
        });
        BrowseCommand = new RelayCommand(_ => _navigation.NavigateRoot(AppRoute.Browse));

        StartLoad();
    }

    public override string SearchPlaceholder => "Lọc đơn đặt giữ: mã, tên sách...";

    public override bool CanSearch => true;

    public override string InitialSearchText => _keyword;

    public override void ApplySearch(string text)
    {
        _keyword = text ?? string.Empty;
        StartLoad();
    }

    public ObservableCollection<ReservationRowViewModel> Rows { get; } = new();

    public ICommand CancelCommand { get; }

    public ICommand OpenBookCommand { get; }

    public ICommand BrowseCommand { get; }

    /// <summary>0 = đang hiệu lực, 1 = đã đóng (hủy / hết hạn).</summary>
    public int SelectedTab
    {
        get => _selectedTab;
        set
        {
            if (SetProperty(ref _selectedTab, value))
            {
                ApplyTab();
            }
        }
    }

    public int ActiveCount => _all.Count(r => r.CanCancel);

    public int ClosedCount => _all.Count(r => !r.CanCancel);

    public string ActiveTabText => $"Đang hiệu lực ({ActiveCount})";

    public string ClosedTabText => $"Đã đóng ({ClosedCount})";

    public bool IsEmpty => !IsLoading && !HasError && Rows.Count == 0;

    public string EmptyTitle => SelectedTab == 0 ? "Chưa có đơn đặt giữ nào" : "Chưa có đơn nào đã đóng";

    public string EmptyDescription => string.IsNullOrWhiteSpace(_keyword)
        ? "Mở chi tiết một cuốn sách còn bản sao để đặt giữ."
        : "Không có đơn nào khớp nội dung lọc.";

    protected override void OnLoadingChanged() => OnPropertyChanged(nameof(IsEmpty));

    protected override async Task LoadCoreAsync(CancellationToken cancellationToken)
    {
        var items = (await _reservations.GetReservationsAsync(_session.UserId, new ReservationQuery(_keyword), cancellationToken)).ValueOrThrow();
        cancellationToken.ThrowIfCancellationRequested();

        _all = items.Select(r => new ReservationRowViewModel(r, _clock.Now)).ToList();
        ApplyTab();
    }

    private void ApplyTab()
    {
        Rows.Clear();
        foreach (var row in _all.Where(r => SelectedTab == 0 ? r.CanCancel : !r.CanCancel))
        {
            Rows.Add(row);
        }

        OnPropertyChanged(nameof(ActiveCount));
        OnPropertyChanged(nameof(ClosedCount));
        OnPropertyChanged(nameof(ActiveTabText));
        OnPropertyChanged(nameof(ClosedTabText));
        OnPropertyChanged(nameof(IsEmpty));
        OnPropertyChanged(nameof(EmptyTitle));
        OnPropertyChanged(nameof(EmptyDescription));
    }

    private async Task CancelReservationAsync(object? parameter)
    {
        if (parameter is not ReservationRowViewModel row || !row.CanCancel)
        {
            return;
        }

        var confirmed = await _dialogs.ConfirmAsync(
            "Hủy đặt giữ?",
            $"Bạn có chắc chắn muốn hủy đơn đặt giữ “{row.Title}” (mã {row.Id})? Sách sẽ được trả về kho.",
            "Hủy đặt giữ",
            "Giữ lại",
            isDanger: true);
        if (!confirmed)
        {
            return;
        }

        var result = await _reservations.CancelAsync(row.Id);
        _toasts.Show(
            result.Message ?? (result.Success ? "Hủy đặt giữ thành công." : "Không thể hủy đơn đặt giữ."),
            result.Success ? ToastKind.Success : ToastKind.Danger,
            "Đặt giữ sách");

        await LoadAsync();
    }
}
