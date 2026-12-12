using System.Collections.ObjectModel;
using System.Windows.Input;
using LIBERO.Models;
using LIBERO.Services.Api;
using LIBERO.Services.Data;
using LIBERO.Services.Dialogs;
using LIBERO.Services.Navigation;
using LIBERO.ViewModels.Dialogs;
using LIBERO.Services.Toasts;
using LIBERO.ViewModels.Base;
using LIBERO.ViewModels.Pages;
using LIBERO.ViewModels.Reader;

namespace LIBERO.ViewModels.Librarian;

/// <summary>
/// Quản lý kho sách (UC-13): số liệu tồn kho, lọc theo tên/ISBN/tác giả, thể loại, tình trạng tồn kho (BR-08), phân trang,
/// mở trang Thêm/Sửa sách và xuất CSV theo bộ lọc hiện tại. Chỉ là màn hình kho và bản sao; không xóa sách (sách đã có
/// lịch sử mượn không được xóa) và chưa có Import Excel (cần thư viện đọc Excel).
/// </summary>
public sealed class ManageBooksViewModel : BookFilterPageViewModelBase
{
    private readonly IBookExportService _export;
    private readonly IFileDialogService _files;
    private readonly IToastService _toasts;
    private readonly INavigationService _navigation;
    private readonly IDialogService _dialogs;
    private readonly bool _canEditCopies;

    private BookStockSummary _summary = new(0, 0, 0);

    public ManageBooksViewModel(
        IBookService books,
        IBookExportService export,
        IFileDialogService files,
        IToastService toasts,
        INavigationService navigation,
        IDialogService dialogs,
        bool? canEditCopies = null)
        : base(books, pageSize: 8)
    {
        _dialogs = dialogs;
        _export = export;
        _files = files;
        _toasts = toasts;
        _navigation = navigation;
        _canEditCopies = canEditCopies ?? books is not ApiBookService;

        AddBookCommand = new RelayCommand(_ => _navigation.Navigate(AppRoute.AddEditBook));
        EditBookCommand = new RelayCommand(parameter =>
        {
            if (parameter is Book book)
            {
                _navigation.Navigate(AppRoute.AddEditBook, book.Id);
            }
        });
        ManageCopiesCommand = new AsyncRelayCommand(ManageCopiesAsync);
        ExportCommand = new AsyncRelayCommand(ExportAsync);

        StartLoad();
    }

    public override string SearchPlaceholder => "Lọc kho: tên sách, ISBN, tác giả...";

    public ICommand AddBookCommand { get; }
    public ICommand EditBookCommand { get; }
    /// <summary>Mở hộp thoại bản sao của một đầu sách; tải lại danh sách khi đóng vì tồn kho có thể đã đổi.</summary>
    public ICommand ManageCopiesCommand { get; }
    public ICommand ExportCommand { get; }

    public string TitlesText => _summary.TotalTitles.ToString();

    public string TotalCopiesText => _summary.TotalCopies.ToString();

    public string AvailableCopiesText => _summary.AvailableCopies.ToString();

    /// <summary>Bản đang được mượn hoặc đặt giữ (không tính bản hỏng/mất).</summary>
    public string InUseCopiesText => (_summary.BorrowedCopies + _summary.ReservedCopies).ToString();

    /// <summary>Bản hỏng hoặc mất (không khả dụng).</summary>
    public string UnavailableCopiesText => _summary.UnavailableCopies.ToString();

    protected override async Task LoadExtrasAsync(CancellationToken cancellationToken)
        => _summary = (await BookService.GetStockSummaryAsync(cancellationToken)).ValueOrThrow();

    protected override void OnBooksLoaded()
    {
        OnPropertyChanged(nameof(TitlesText));
        OnPropertyChanged(nameof(TotalCopiesText));
        OnPropertyChanged(nameof(AvailableCopiesText));
        OnPropertyChanged(nameof(InUseCopiesText));
        OnPropertyChanged(nameof(UnavailableCopiesText));
    }

    private async Task ExportAsync(object? parameter)
    {
        var path = _files.PickSaveCsv($"kho-sach-{DateTime.Now:yyyyMMdd}.csv");
        if (path == null)
        {
            return;
        }

        // Xuất theo bộ lọc hiện tại, không phân trang
        var query = await BookService.GetBooksAsync(FilterQuery(1, int.MaxValue));
        if (!query.Success)
        {
            _toasts.Show(query.Message ?? "Không tải được dữ liệu để xuất.", ToastKind.Danger, "Xuất dữ liệu");
            return;
        }

        var result = await _export.ExportCsvAsync(query.Value!.Items, path);
        _toasts.Show(
            result.Message ?? (result.Success ? "Đã xuất file." : "Không thể xuất file."),
            result.Success ? ToastKind.Success : ToastKind.Danger,
            "Xuất dữ liệu");
    }

    private async Task ManageCopiesAsync(object? parameter)
    {
        if (parameter is not Book book)
        {
            return;
        }

        await _dialogs.ShowAsync(new BookCopiesDialogViewModel(BookService, _toasts, book, _canEditCopies));
        if (_canEditCopies)
        {
            StartLoad();
        }
    }

}
