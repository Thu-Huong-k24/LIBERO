using System.Collections.ObjectModel;
using System.Windows.Input;
using LIBERO.Models;
using LIBERO.Services.Data;
using LIBERO.Services.Navigation;
using LIBERO.ViewModels.Base;
using LIBERO.ViewModels.Pages;

namespace LIBERO.ViewModels.Reader;

/// <summary>
/// Tra cứu sách của Độc giả: từ khóa, thể loại, trạng thái, chuyển lưới/bảng, phân trang. Lọc và phân trang do
/// IBookService thực hiện (ở bản thật sẽ là máy chủ). Ô tìm kiếm trên thanh trên cùng đồng bộ với ô từ khóa của trang.
/// </summary>
public sealed class BrowseBooksViewModel : BookFilterPageViewModelBase
{
    private readonly INavigationService _navigation;

    private int _viewMode;
    public BrowseBooksViewModel(IBookService books, INavigationService navigation, string? initialKeyword)
        : base(books, pageSize: 4, initialKeyword)
    {
        _navigation = navigation;

        OpenBookCommand = new RelayCommand(parameter =>
        {
            if (parameter is Book book)
            {
                _navigation.Navigate(AppRoute.BookDetail, book.Id);
            }
        });

        StartLoad();
    }

    public override string SearchPlaceholder => "Lọc sách: tên, tác giả, ISBN...";

    public ICommand OpenBookCommand { get; }

    /// <summary>0 = lưới thẻ, 1 = bảng.</summary>
    public int ViewMode
    {
        get => _viewMode;
        set
        {
            if (SetProperty(ref _viewMode, Math.Clamp(value, 0, 1)))
            {
                OnPropertyChanged(nameof(IsGridView));
                OnPropertyChanged(nameof(IsListView));
            }
        }
    }

    public bool IsGridView => ViewMode == 0;

    public bool IsListView => ViewMode == 1;

}
