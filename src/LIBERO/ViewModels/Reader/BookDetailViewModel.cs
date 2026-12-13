using System.Collections.ObjectModel;
using System.Windows.Input;
using LIBERO.Contracts.Common;
using LIBERO.Models;
using LIBERO.Services.Data;
using LIBERO.Services.Dialogs;
using LIBERO.Services.Navigation;
using LIBERO.Services.Session;
using LIBERO.Services.Time;
using LIBERO.Services.Toasts;
using LIBERO.ViewModels.Base;
using LIBERO.ViewModels.Pages;

namespace LIBERO.ViewModels.Reader;

/// <summary>Một dòng đánh giá sách hiển thị trong chi tiết sách (UC-09, BR-24).</summary>
public sealed class ReviewItemViewModel
{
    public ReviewItemViewModel(BookReview review)
    {
        ReaderName = review.ReaderName;
        Rating = review.Rating;
        StarsText = ReaderText.Stars(review.Rating);
        RatingText = $"{review.Rating} / 5";
        Comment = review.Comment;
        DateText = ReaderText.Date(review.CreatedAt);
    }

    public string ReaderName { get; }
    public int Rating { get; }
    public string StarsText { get; }
    public string RatingText { get; }
    public string Comment { get; }
    public string DateText { get; }
}

/// <summary>Tùy chọn chọn số sao (1–5) trong biểu mẫu viết đánh giá.</summary>
public sealed class RatingOptionViewModel : ViewModelBase
{
    private bool _isFilled;

    public RatingOptionViewModel(int value)
    {
        Value = value;
    }

    public int Value { get; }

    public bool IsFilled
    {
        get => _isFilled;
        internal set
        {
            if (SetProperty(ref _isFilled, value))
            {
                OnPropertyChanged(nameof(Symbol));
            }
        }
    }

    public string Symbol => IsFilled ? "★" : "☆";
    public string Label => $"{Value} sao";
}

/// <summary>
/// Chi tiết sách (Độc giả): thông tin thư mục, tồn kho, đặt giữ (UC-06), yêu thích (UC-08) và đánh giá (UC-09, BE-208).
/// </summary>
public sealed class BookDetailViewModel : AsyncPageViewModelBase
{
    private readonly IClock _clock;
    private readonly IBookService _books;
    private readonly IReservationService _reservations;
    private readonly IFavoriteService _favorites;
    private readonly IReviewService _reviews;
    private readonly ISessionContext _session;
    private readonly IDialogService _dialogs;
    private readonly IToastService _toasts;
    private readonly INavigationService _navigation;
    private readonly string? _bookId;

    private Book? _book;
    private Reservation? _activeReservation;
    private bool _isFavorite;
    private bool _isNotFound;
    private bool _canReview;
    private bool _hasJustReviewed;
    private string? _loadedBookId;
    private int _totalReviews;
    private string _reviewsError = string.Empty;
    private int _selectedRating = 5;
    private string _reviewComment = string.Empty;
    private string _reviewCommentError = string.Empty;
    private string _reviewGeneralError = string.Empty;
    private bool _isSubmittingReview;

    public BookDetailViewModel(
        IBookService books,
        IReservationService reservations,
        IFavoriteService favorites,
        ISessionContext session,
        IDialogService dialogs,
        IToastService toasts,
        INavigationService navigation,
        object? parameter,
        IClock? clock = null,
        IReviewService? reviews = null)
    {
        _clock = clock ?? MockClock.Instance;
        _books = books;
        _reservations = reservations;
        _favorites = favorites;
        _reviews = reviews ?? new MockReviewService();
        _session = session;
        _dialogs = dialogs;
        _toasts = toasts;
        _navigation = navigation;
        _bookId = parameter as string;

        RatingOptions = Enumerable.Range(ValidationLimits.RatingMin, ValidationLimits.RatingMax)
            .Select(v => new RatingOptionViewModel(v))
            .ToArray();
        RefreshRatingStars();

        ReserveCommand = new AsyncRelayCommand(ReserveAsync, _ => CanReserve);
        ToggleFavoriteCommand = new AsyncRelayCommand(ToggleFavoriteAsync, _ => _book != null);
        BrowseCommand = new RelayCommand(_ => _navigation.NavigateRoot(AppRoute.Browse));
        SelectRatingCommand = new RelayCommand(SelectRating);
        SubmitReviewCommand = new AsyncRelayCommand(SubmitReviewAsync, _ => CanWriteReview && !IsSubmittingReview);

        StartLoad();
    }

    public ICommand ReserveCommand { get; }

    public ICommand ToggleFavoriteCommand { get; }

    /// <summary>Khi không tìm thấy sách: quay về Tra cứu sách.</summary>
    public ICommand BrowseCommand { get; }

    public ICommand SelectRatingCommand { get; }

    public ICommand SubmitReviewCommand { get; }

    public ObservableCollection<ReviewItemViewModel> Reviews { get; } = new();

    public IReadOnlyList<RatingOptionViewModel> RatingOptions { get; }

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

    public bool IsReader => _session.CurrentRole == UserRole.Reader;

    public bool CanWriteReview => HasBook && IsReader && _canReview;

    public bool ShowReviewEligibilityNotice => HasBook && IsReader && !_canReview;

    public string ReviewEligibilityNote => _hasJustReviewed
        ? "Bạn đã gửi đánh giá cho cuốn sách này."
        : "Chỉ độc giả đã từng mượn và trả thành công cuốn sách này mới có thể viết đánh giá (tối đa 1 lần mỗi đầu sách).";

    public bool HasReviews => Reviews.Count > 0;

    public bool IsReviewsEmpty => !HasReviews && string.IsNullOrEmpty(ReviewsError);

    public string ReviewsHeaderText => $"Đánh giá từ độc giả ({_totalReviews})";

    public string ReviewsError
    {
        get => _reviewsError;
        private set
        {
            if (SetProperty(ref _reviewsError, value))
            {
                OnPropertyChanged(nameof(HasReviewsError));
                OnPropertyChanged(nameof(IsReviewsEmpty));
            }
        }
    }

    public bool HasReviewsError => ReviewsError.Length > 0;

    public int SelectedRating
    {
        get => _selectedRating;
        set
        {
            var clamped = Math.Clamp(value, ValidationLimits.RatingMin, ValidationLimits.RatingMax);
            if (SetProperty(ref _selectedRating, clamped))
            {
                RefreshRatingStars();
                OnPropertyChanged(nameof(SelectedRatingText));
            }
        }
    }

    public string SelectedRatingText => $"{SelectedRating} / {ValidationLimits.RatingMax} sao";

    public string ReviewComment
    {
        get => _reviewComment;
        set
        {
            if (SetProperty(ref _reviewComment, value ?? string.Empty))
            {
                ReviewCommentError = string.Empty;
                ReviewGeneralError = string.Empty;
                OnPropertyChanged(nameof(CommentLengthText));
            }
        }
    }

    public string CommentLengthText => $"{ReviewComment.Trim().Length} / {ValidationLimits.ReviewCommentMaxLength} ký tự";

    public string ReviewCommentError
    {
        get => _reviewCommentError;
        private set
        {
            if (SetProperty(ref _reviewCommentError, value))
            {
                OnPropertyChanged(nameof(HasReviewCommentError));
            }
        }
    }

    public bool HasReviewCommentError => ReviewCommentError.Length > 0;

    public string ReviewGeneralError
    {
        get => _reviewGeneralError;
        private set
        {
            if (SetProperty(ref _reviewGeneralError, value))
            {
                OnPropertyChanged(nameof(HasReviewGeneralError));
            }
        }
    }

    public bool HasReviewGeneralError => ReviewGeneralError.Length > 0;

    public bool IsSubmittingReview
    {
        get => _isSubmittingReview;
        private set
        {
            if (SetProperty(ref _isSubmittingReview, value))
            {
                OnPropertyChanged(nameof(CanSubmitReviewForm));
                CommandManager.InvalidateRequerySuggested();
            }
        }
    }

    public bool CanSubmitReviewForm => !IsSubmittingReview;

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

        if (!string.Equals(_loadedBookId, book.Id, StringComparison.Ordinal))
        {
            _hasJustReviewed = false;
            _loadedBookId = book.Id;
        }

        var userId = _session.UserId;
        var reservation = (await _reservations.GetActiveReservationAsync(userId, book.Id, cancellationToken)).ValueOrThrow();
        var favorite = (await _favorites.IsFavoriteAsync(userId, book.Id, cancellationToken)).ValueOrThrow();

        var canReview = false;
        if (_session.CurrentRole == UserRole.Reader)
        {
            if (book.CanReview.HasValue)
            {
                canReview = book.CanReview.Value;
            }
            else
            {
                var canRes = await _reviews.CanReviewAsync(userId, book.Id, cancellationToken);
                canReview = canRes.Success && canRes.Value;
            }
        }

        var reviewsRes = await _reviews.GetReviewsAsync(book.Id, page: 1, pageSize: 20, cancellationToken);
        cancellationToken.ThrowIfCancellationRequested();

        Reviews.Clear();
        if (reviewsRes.Success && reviewsRes.Value is { } pagedReviews)
        {
            foreach (var r in pagedReviews.Items)
            {
                Reviews.Add(new ReviewItemViewModel(r));
            }
            _totalReviews = pagedReviews.TotalCount;
            ReviewsError = string.Empty;
        }
        else
        {
            _totalReviews = 0;
            ReviewsError = reviewsRes.Message ?? "Không tải được danh sách đánh giá.";
        }

        _canReview = canReview;
        IsNotFound = false;
        ActiveReservation = reservation;
        IsFavorite = favorite;
        Book = book;
        RaiseBookDependentProperties();
    }

    private void SelectRating(object? parameter)
    {
        if (parameter is RatingOptionViewModel option)
        {
            SelectedRating = option.Value;
        }
        else if (parameter is int rating)
        {
            SelectedRating = rating;
        }
        else if (parameter is string text && int.TryParse(text, out var parsed))
        {
            SelectedRating = parsed;
        }
    }

    private void RefreshRatingStars()
    {
        foreach (var option in RatingOptions)
        {
            option.IsFilled = option.Value <= SelectedRating;
        }
    }

    private async Task SubmitReviewAsync(object? parameter)
    {
        if (_book == null || !CanWriteReview)
        {
            return;
        }

        ReviewCommentError = string.Empty;
        ReviewGeneralError = string.Empty;

        var trimmed = ReviewComment.Trim();
        if (trimmed.Length == 0)
        {
            ReviewCommentError = "Nhập nhận xét về cuốn sách.";
            return;
        }

        if (trimmed.Length > ValidationLimits.ReviewCommentMaxLength)
        {
            ReviewCommentError = $"Nhận xét tối đa {ValidationLimits.ReviewCommentMaxLength} ký tự.";
            return;
        }

        IsSubmittingReview = true;
        try
        {
            var result = _reviews is MockReviewService mockReviews
                ? await mockReviews.SubmitForUserAsync(_session.UserId, _session.DisplayName, _book.Id, SelectedRating, trimmed)
                : await _reviews.SubmitReviewAsync(_book.Id, SelectedRating, trimmed);

            if (!result.Success)
            {
                if (result.ErrorCode == ApiErrorCodes.ValidationFailed)
                {
                    ReviewCommentError = result.Message ?? "Dữ liệu đánh giá không hợp lệ.";
                }
                else
                {
                    ReviewGeneralError = result.Message ?? "Không thể gửi đánh giá.";
                    if (result.ErrorCode == ApiErrorCodes.ReviewNotAllowed)
                    {
                        _toasts.Show(ReviewGeneralError, ToastKind.Warning, "Chưa thể đánh giá");
                    }
                }
                return;
            }

            ReviewComment = string.Empty;
            SelectedRating = ValidationLimits.RatingMax;
            _hasJustReviewed = true;
            _toasts.Show("Đã gửi đánh giá của bạn.", ToastKind.Success, "Đánh giá sách");
        }
        finally
        {
            IsSubmittingReview = false;
        }

        await LoadAsync();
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
        OnPropertyChanged(nameof(IsReader));
        OnPropertyChanged(nameof(CanWriteReview));
        OnPropertyChanged(nameof(ShowReviewEligibilityNotice));
        OnPropertyChanged(nameof(ReviewEligibilityNote));
        OnPropertyChanged(nameof(HasReviews));
        OnPropertyChanged(nameof(IsReviewsEmpty));
        OnPropertyChanged(nameof(ReviewsHeaderText));
        CommandManager.InvalidateRequerySuggested();
    }
}
