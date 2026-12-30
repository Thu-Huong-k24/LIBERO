using System.Collections.ObjectModel;
using System.Windows.Input;
using LIBERO.Data.Mock;
using LIBERO.Models;
using LIBERO.Services.Data;
using LIBERO.Services.Dialogs;
using LIBERO.Services.Toasts;
using LIBERO.ViewModels.Base;
using LIBERO.ViewModels.Pages;
using LIBERO.ViewModels.Reader;
using LIBERO.Services.Time;

namespace LIBERO.ViewModels.Librarian;

/// <summary>
/// Tab "Đơn đặt giữ" của quầy: hàng đợi đơn của mọi độc giả (chờ xác nhận lên đầu), thủ thư Xác nhận hoặc Từ chối đơn chờ.
/// Từ chối trả sách về kho (BR-09) nên có hộp xác nhận. Chưa có bước "giao sách đặt giữ thành phiếu mượn" vì SRS/prototype
/// chưa mô tả; độc giả đến nhận sách sẽ được lập phiếu ở tab Mượn sách.
/// </summary>
public sealed class ReservationQueueViewModel : AsyncPageViewModelBase
{
    private readonly IClock _clock;
    private readonly IReservationService _reservations;
    private readonly IDialogService _dialogs;
    private readonly IToastService _toasts;

    private string _keyword = string.Empty;
    private int _pendingCount;

    public ReservationQueueViewModel(IReservationService reservations, IDialogService dialogs, IToastService toasts, IClock? clock = null)
    {
        _clock = clock ?? MockClock.Instance;
        _reservations = reservations;
        _dialogs = dialogs;
        _toasts = toasts;

        ConfirmCommand = new AsyncRelayCommand(ConfirmReservationAsync);
        RejectCommand = new AsyncRelayCommand(RejectReservationAsync);
        StartLoad();
    }

    public ObservableCollection<ReservationRowViewModel> Rows { get; } = new();

    public ICommand ConfirmCommand { get; }

    public ICommand RejectCommand { get; }

    public event Action<string>? KeywordPushed;

    public string Keyword
    {
        get => _keyword;
        set => SetKeyword(value, push: true);
    }

    public void SetKeyword(string? value, bool push = true)
    {
        value ??= string.Empty;
        if (!SetProperty(ref _keyword, value, nameof(Keyword)))
            return;

        if (push)
            KeywordPushed?.Invoke(value);
        StartLoad();
    }

    public int PendingCount
    {
        get => _pendingCount;
        private set => SetProperty(ref _pendingCount, value);
    }

    public bool IsEmpty => !IsLoading && !HasError && Rows.Count == 0;

    public string EmptyDescription => string.IsNullOrWhiteSpace(_keyword)
        ? "Các đơn đặt giữ mới của độc giả sẽ xuất hiện ở đây."
        : "Không có đơn nào khớp nội dung lọc.";

    public void Refresh() => StartLoad();

    protected override void OnLoadingChanged() => OnPropertyChanged(nameof(IsEmpty));

    protected override async Task LoadCoreAsync(CancellationToken cancellationToken)
    {
        var items = (await _reservations.GetAllReservationsAsync(new ReservationQuery(_keyword), cancellationToken)).ValueOrThrow();
        cancellationToken.ThrowIfCancellationRequested();

        Rows.Clear();
        foreach (var reservation in items)
        {
            Rows.Add(new ReservationRowViewModel(reservation, _clock.Now));
        }

        PendingCount = Rows.Count(r => r.CanProcess);
        OnPropertyChanged(nameof(IsEmpty));
        OnPropertyChanged(nameof(EmptyDescription));
    }

    private async Task ConfirmReservationAsync(object? parameter)
    {
        if (parameter is not ReservationRowViewModel row || !row.CanProcess)
        {
            return;
        }

        var result = await _reservations.ConfirmAsync(row.Id);
        _toasts.Show(
            result.Message ?? (result.Success ? "Đã xác nhận đơn đặt giữ." : "Không thể xác nhận."),
            result.Success ? ToastKind.Success : ToastKind.Danger,
            "Đơn đặt giữ");
        await LoadAsync();
    }

    private async Task RejectReservationAsync(object? parameter)
    {
        if (parameter is not ReservationRowViewModel row || !row.CanProcess)
        {
            return;
        }

        var confirmed = await _dialogs.ConfirmAsync(
            "Từ chối đơn đặt giữ?",
            $"Từ chối đơn {row.Id} của {row.UserName} cho “{row.Title}”? Sách sẽ được trả về kho.",
            "Từ chối",
            "Giữ lại",
            isDanger: true);
        if (!confirmed)
        {
            return;
        }

        var result = await _reservations.RejectAsync(row.Id);
        _toasts.Show(
            result.Message ?? (result.Success ? "Đã từ chối đơn." : "Không thể từ chối."),
            result.Success ? ToastKind.Warning : ToastKind.Danger,
            "Đơn đặt giữ");
        await LoadAsync();
    }
}
