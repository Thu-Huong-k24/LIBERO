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
/// Chi tiết sách (Độc giả): thông tin thư mục, tồn kho, đặt giữ (UC-06) và yêu thích (UC-08).
/// Chỉ hiển thị trường mà model Book có. Chưa có đánh giá/nhận xét (chưa mô hình hóa, để giai đoạn sau).
/// </summary>
public sealed class BookDetailViewModel : AsyncPageViewModelBase
{
    private readonly IClock _clock;
    private readonly IBookService _books;
    private readonly IReservationService _reservations;
    private readonly IFavoriteService _favorites;
    private readonly ISessionContext _session;
    private readonly IDialogService _dialogs;
    private readonly IToastService _toasts;
    private readonly INavigationService _navigation;
    private readonly string? _bookId;

    private Book? _book;
    private Reservation? _activeReservation;
    private bool _isFavorite;
    private bool _isNotFound;

    public BookDetailViewModel(
        IBookService books,
        IReservationService reservations,
        IFavoriteService favorites,
        ISessionContext session,
        IDialogService dialogs,
        IToastService toasts,
        INavigationService navigation,
        object? parameter,
        IClock? clock = null)
    {
        _clock = clock ?? MockClock.Instance;
        _books = books;
        _reservations = reservations;
        _favorites = favorites;
        _session = session;
        _dialogs = dialogs;
        _toasts = toasts;
        _navigation = navigation;
        _bookId = parameter as string;

        ReserveCommand = new AsyncRelayCommand(ReserveAsync, _ => CanReserve);
        ToggleFavoriteCommand = new AsyncRelayCommand(ToggleFavoriteAsync, _ => _book != null);
        BrowseCommand = new RelayCommand(_ => _navigation.NavigateRoot(AppRoute.Browse));

        StartLoad();
    }

    public ICommand ReserveCommand { get; }

    public ICommand ToggleFavoriteCommand { get; }

    /// <summary>Khi không tìm thấy sách: quay về Tra cứu sách.</summary>
    public ICommand BrowseCommand { get; }

    public Book? Book
    {
        get => _book;
        private set
        {
            if (SetProperty(ref _book, value))
            {
                RaiseBookDependentProperties();
            }
        }
    }

    public bool IsNotFound
    {
        get => _isNotFound;
        private set => SetProperty(ref _isNotFound, value);
    }

    public Reservation? ActiveReservation
    {
        get => _activeReservation;
        private set
        {
            if (SetProperty(ref _activeReservation, value))
            {
                OnPropertyChanged(nameof(HasReservation));
                OnPropertyChanged(nameof(ReservationBanner));
                OnPropertyChanged(nameof(CanReserve));
                OnPropertyChanged(nameof(ReserveButtonText));
            }
        }
    }

    public bool IsFavorite
    {
        get => _isFavorite;
        private set
        {
            if (SetProperty(ref _isFavorite, value))
            {
                OnPropertyChanged(nameof(FavoriteButtonText));
            }
        }
    }

    public bool HasBook => _book != null;

    public bool HasReservation => _activeReservation != null;

    public StockStatus StockStatus => _book?.StockStatus ?? StockStatus.Unavailable;

    public string StockText => _book == null
        ? string.Empty
        : $"{ReaderText.StockLabel(_book.StockStatus)} · {_book.AvailableCopies} / {_book.TotalCopies} bản sao";

    public string RatingText => _book == null
        ? string.Empty
        : _book.Rating <= 0 ? "Chưa có đánh giá" : $"{ReaderText.Stars(_book.Rating)}  {_book.Rating:0.0} / 5";

    public string YearText => _book == null || _book.Year <= 0 ? "—" : _book.Year.ToString();

    public bool CanReserve => _book != null && _book.AvailableCopies >= 1 && _activeReservation == null;

    public string ReserveButtonText => _activeReservation != null
        ? "Đã đặt giữ"
        : _book is { AvailableCopies: < 1 }
            ? "Hết sách"
            : $"Đặt giữ sách ({LoanPolicy.ReservationHoldHours} giờ)";

    public string FavoriteButtonText => _isFavorite ? "Bỏ yêu thích" : "Thêm yêu thích";

    public string ReservationBanner => _activeReservation == null
        ? string.Empty
        : $"Bạn đã đặt giữ cuốn này (mã {_activeReservation.Id}), còn {ReaderText.Remaining(_activeReservation.ExpiresAt - _clock.Now)} để đến nhận tại quầy.";

    protected override async Task LoadCoreAsync(CancellationToken cancellationToken)
    {
        if (string.IsNullOrEmpty(_bookId))
        {
            Book = null;
            IsNotFound = true;
            return;
        }

        var book = (await _books.GetBookAsync(_bookId, cancellationToken)).ValueOrThrow();
        if (book == null)
        {
            Book = null;
            IsNotFound = true;
            return;
        }

        var userId = _session.UserId;
        var reservation = (await _reservations.GetActiveReservationAsync(userId, book.Id, cancellationToken)).ValueOrThrow();
        var favorite = (await _favorites.IsFavoriteAsync(userId, book.Id, cancellationToken)).ValueOrThrow();
        cancellationToken.ThrowIfCancellationRequested();

        IsNotFound = false;
        ActiveReservation = reservation;
        IsFavorite = favorite;
        Book = book;
        RaiseBookDependentProperties();
    }

    private async Task ReserveAsync(object? parameter)
    {
        if (_book == null || !CanReserve)
        {
            return;
        }

        var confirmed = await _dialogs.ConfirmAsync(
            "Đặt giữ sách?",
            $"“{_book.Title}” sẽ được giữ tại quầy trong {LoanPolicy.ReservationHoldHours} giờ. Bạn có thể hủy đơn trong mục Sách đã đặt giữ.",
            "Đặt giữ",
            "Hủy");
        if (!confirmed)
        {
            return;
        }

        var result = await _reservations.ReserveAsync(_session.UserId, _book.Id);
        if (result.Success)
        {
            _toasts.Show(result.Message ?? "Đặt giữ thành công.", ToastKind.Success, "Đặt giữ sách");
        }
        else
        {
            _toasts.Show(result.Message ?? "Không thể đặt giữ sách.", ToastKind.Danger, "Không thể đặt giữ");
        }

        // Tải lại để số bản sao và đơn đặt giữ phản ánh đúng kết quả của dịch vụ
        await LoadAsync();
    }

    private async Task ToggleFavoriteAsync(object? parameter)
    {
        if (_book == null)
        {
            return;
        }

        var nowFavorite = await _favorites.ToggleFavoriteAsync(_session.UserId, _book.Id);
        IsFavorite = nowFavorite;
        _toasts.Show(
            nowFavorite ? $"Đã thêm “{_book.Title}” vào yêu thích." : $"Đã bỏ “{_book.Title}” khỏi yêu thích.",
            ToastKind.Success,
            "Yêu thích");
    }

    private void RaiseBookDependentProperties()
    {
        OnPropertyChanged(nameof(HasBook));
        OnPropertyChanged(nameof(StockStatus));
        OnPropertyChanged(nameof(StockText));
        OnPropertyChanged(nameof(RatingText));
        OnPropertyChanged(nameof(YearText));
        OnPropertyChanged(nameof(CanReserve));
        OnPropertyChanged(nameof(ReserveButtonText));
        OnPropertyChanged(nameof(ReservationBanner));
        CommandManager.InvalidateRequerySuggested();
    }
}
