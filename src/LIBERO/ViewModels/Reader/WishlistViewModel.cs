using System.Collections.ObjectModel;
using System.Windows.Input;
using LIBERO.Helpers;
using LIBERO.Models;
using LIBERO.Services.Data;
using LIBERO.Services.Navigation;
using LIBERO.Services.Session;
using LIBERO.Services.Toasts;
using LIBERO.ViewModels.Base;
using LIBERO.ViewModels.Pages;

namespace LIBERO.ViewModels.Reader;

/// <summary>
/// Sách yêu thích của Độc giả (UC-06): xem lại sách đã lưu, mở chi tiết để đặt giữ, bỏ khỏi danh sách. Mỗi độc giả
/// chỉ thấy danh sách của chính mình (theo ISessionContext). Không có đánh giá/xếp hạng vì tài liệu yêu cầu không quy định.
/// </summary>
public sealed class WishlistViewModel : AsyncPageViewModelBase
{
    private readonly IFavoriteService _favorites;
    private readonly IBookService _books;
    private readonly ISessionContext _session;
    private readonly IToastService _toasts;
    private readonly INavigationService _navigation;
    private readonly List<Book> _all = new();
    private string _keyword = string.Empty;

    public WishlistViewModel(IFavoriteService favorites, IBookService books, ISessionContext session, IToastService toasts, INavigationService navigation)
    {
        _favorites = favorites;
        _books = books;
        _session = session;
        _toasts = toasts;
        _navigation = navigation;
        OpenBookCommand = new RelayCommand(p => { if (p is Book book) _navigation.Navigate(AppRoute.BookDetail, book.Id); });
        RemoveCommand = new AsyncRelayCommand(RemoveAsync);
        GoBrowseCommand = new RelayCommand(_ => _navigation.Navigate(AppRoute.Browse));
        StartLoad();
    }

    public ObservableCollection<Book> Books { get; } = new();

    public ICommand OpenBookCommand { get; }
    public ICommand RemoveCommand { get; }
    public ICommand GoBrowseCommand { get; }

    public string CountText => _keyword.Length == 0 ? $"{Books.Count} sách đã lưu" : $"{Books.Count} / {_all.Count} sách đã lưu";

    /// <summary>Chưa lưu cuốn nào.</summary>
    public bool IsEmpty => !IsLoading && !HasError && _all.Count == 0;

    /// <summary>Có sách đã lưu nhưng bộ lọc trên thanh trên cùng không khớp cuốn nào.</summary>
    public bool IsFilteredEmpty => !IsLoading && !HasError && _all.Count > 0 && Books.Count == 0;

    public override string SearchPlaceholder => "Lọc sách yêu thích: tên, tác giả, ISBN...";

    public override bool CanSearch => true;

    public override string InitialSearchText => _keyword;

    public override void ApplySearch(string text)
    {
        _keyword = text ?? string.Empty;
        ApplyFilter();
    }

    protected override void OnLoadingChanged()
    {
        OnPropertyChanged(nameof(IsEmpty));
        OnPropertyChanged(nameof(IsFilteredEmpty));
    }

    private void ApplyFilter()
    {
        Books.Clear();
        foreach (var book in _all.Where(b => TextSearch.MatchesAny(_keyword, b.Title, b.Author, b.Isbn, b.CallNumber)))
        {
            Books.Add(book);
        }

        OnPropertyChanged(nameof(CountText));
        OnPropertyChanged(nameof(IsEmpty));
        OnPropertyChanged(nameof(IsFilteredEmpty));
    }

    protected override async Task LoadCoreAsync(CancellationToken cancellationToken)
    {
        var ids = (await _favorites.GetFavoriteBookIdsAsync(_session.UserId, cancellationToken)).ValueOrThrow();
        var lookups = await Task.WhenAll(ids.Select(id => _books.GetBookAsync(id, cancellationToken)));
        cancellationToken.ThrowIfCancellationRequested();
        // Một lần tra cứu lỗi (khác với sách không còn tồn tại = null) làm cả trang vào trạng thái lỗi, không hiện danh sách thiếu.
        var books = lookups.Select(r => r.ValueOrThrow());
        _all.Clear();
        _all.AddRange(books.Where(b => b != null).OrderBy(b => b!.Title, StringComparer.CurrentCulture).Select(b => b!));
        ApplyFilter();
    }

    private async Task RemoveAsync(object? parameter)
    {
        if (parameter is not Book book)
        {
            return;
        }

        await _favorites.ToggleFavoriteAsync(_session.UserId, book.Id);
        _all.Remove(book);
        ApplyFilter();
        _toasts.Show($"Đã bỏ \"{book.Title}\" khỏi danh sách yêu thích.", ToastKind.Success, "Yêu thích");
    }
}
