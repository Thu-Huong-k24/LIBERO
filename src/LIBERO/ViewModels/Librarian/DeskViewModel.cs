using System.ComponentModel;
using LIBERO.Services.Data;
using LIBERO.Services.Dialogs;
using LIBERO.Services.Toasts;
using LIBERO.ViewModels.Pages;
using LIBERO.Services.Time;

namespace LIBERO.ViewModels.Librarian;

/// <summary>
/// Quầy Mượn / Trả của Thủ thư (prototype: 3 tab Mượn sách, Trả sách, Đơn đặt giữ). Mỗi tab là một ViewModel riêng;
/// tham số điều hướng (int 0..2) chọn tab mở đầu, ví dụ từ nút "Trả sách" ở Tổng quan.
/// </summary>
public sealed class DeskViewModel : PageViewModelBase
{
    private readonly IClock _clock;
    private int _selectedTab;

    public DeskViewModel(
        ILoanService loans,
        IBookService books,
        IReservationService reservations,
        IDialogService dialogs,
        IToastService toasts,
        int initialTab,
        IClock? clock = null)
    {
        _clock = clock ?? MockClock.Instance;
        Borrow = new BorrowDeskViewModel(loans, toasts, dialogs, _clock);
        Return = new ReturnDeskViewModel(loans, dialogs, toasts, _clock);
        Queue = new ReservationQueueViewModel(reservations, dialogs, toasts, _clock);
        Queue.PropertyChanged += OnQueueChanged;
        Queue.KeywordPushed += text =>
        {
            if (_selectedTab == 2)
                PushSearchText(text);
        };
        _selectedTab = Math.Clamp(initialTab, 0, 2);
    }

    public override bool CanSearch => true;

    public override string SearchPlaceholder => _selectedTab switch
    {
        0 => "Lọc bản sao trong phiếu: tên sách, mã vạch...",
        1 => "Lọc phiếu đang hiển thị: mã phiếu, sách, độc giả...",
        _ => "Lọc đơn đặt giữ: mã đơn, độc giả, tên sách..."
    };

    public override string InitialSearchText => _selectedTab switch
    {
        0 => Borrow.FilterText,
        1 => Return.FilterText,
        _ => Queue.Keyword
    };

    public override void ApplySearch(string text)
    {
        switch (_selectedTab)
        {
            case 0:
                Borrow.ApplyFilter(text);
                break;
            case 1:
                Return.ApplyFilter(text);
                break;
            default:
                Queue.SetKeyword(text, push: false);
                break;
        }
    }

    public BorrowDeskViewModel Borrow { get; }

    public ReturnDeskViewModel Return { get; }

    public ReservationQueueViewModel Queue { get; }

    /// <summary>0 = Mượn sách, 1 = Trả sách, 2 = Đơn đặt giữ.</summary>
    public int SelectedTab
    {
        get => _selectedTab;
        set
        {
            if (SetProperty(ref _selectedTab, Math.Clamp(value, 0, 2)))
            {
                OnPropertyChanged(nameof(CurrentTab));
                OnPropertyChanged(nameof(SearchPlaceholder));
                OnPropertyChanged(nameof(CanSearch));
                PushSearchText(InitialSearchText);
                if (_selectedTab == 2)
                {
                    Queue.Refresh();
                }
            }
        }
    }

    /// <summary>ViewModel của tab đang mở (View chọn theo DataTemplate).</summary>
    public object CurrentTab => _selectedTab switch
    {
        0 => Borrow,
        1 => Return,
        _ => Queue
    };

    public string QueueTabText => $"Đơn đặt giữ ({Queue.PendingCount})";

    private void OnQueueChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(ReservationQueueViewModel.PendingCount))
        {
            OnPropertyChanged(nameof(QueueTabText));
        }
    }
}
