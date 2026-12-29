using System.Collections.ObjectModel;
using System.Globalization;
using System.Windows.Input;
using LIBERO.Contracts.Common;
using LIBERO.Controls;
using LIBERO.Helpers;
using LIBERO.Models;
using LIBERO.Services.Data;
using LIBERO.Services.Dialogs;
using LIBERO.Services.Navigation;
using LIBERO.Services.Toasts;
using LIBERO.ViewModels.Base;
using LIBERO.ViewModels.Pages;

namespace LIBERO.ViewModels.Librarian;

/// <summary>
/// Thêm / Sửa sách (UC-13). Thêm: có thể "Tra cứu" ISBN trước; nếu đã có thì điền sẵn thông tin và chỉ nhập thêm bản sao,
/// nếu chưa có thì nhập đầy đủ. Sửa (tham số điều hướng = mã sách): sửa thông tin và/hoặc nhập thêm bản.
/// Thể loại và tác giả được quản lý ngay tại đây (chọn hoặc thêm thể loại mới), không có màn hình riêng.
/// Chưa có BookCopy nên chưa nhập tình trạng/mã vạch từng bản; Import Excel chưa làm. Kiểm tra bắt buộc ở đây chỉ để báo lỗi
/// theo từng ô; dịch vụ kiểm tra lại (kể cả trùng ISBN).
/// </summary>
public sealed class AddEditBookViewModel : AsyncPageViewModelBase
{
    public const string NewCategoryOption = "＋ Thêm thể loại mới...";

    private static readonly string[] FloorOptions = { "Tầng 1", "Tầng 2", "Tầng 3" };

    private readonly IBookService _books;
    private readonly IFileDialogService _files;
    private readonly IToastService _toasts;
    private readonly INavigationService _navigation;
    private string? _editingBookId;

    private string? _foundBookId;
    private string _bookTitle = string.Empty;
    private string _author = string.Empty;
    private string _isbn = string.Empty;
    private string? _selectedCategory;
    private string _newCategoryName = string.Empty;
    private string _publisher = string.Empty;
    private string _yearText = string.Empty;
    private string _priceText = string.Empty;
    private string _callNumber = string.Empty;
    private string _floor = FloorOptions[2];
    private string _shelf = string.Empty;
    private string _description = string.Empty;
    private string _copiesText = "1";
    private string _startBarcode = string.Empty;
    private string? _coverPath;
    private string? _savedCoverPath;
    private bool _hasPendingCoverUpload;
    private string _lookupNote = string.Empty;
    private BadgeKind _lookupKind = BadgeKind.Info;

    private string _titleError = string.Empty;
    private string _authorError = string.Empty;
    private string _isbnError = string.Empty;
    private string _categoryError = string.Empty;
    private string _yearError = string.Empty;
    private string _priceError = string.Empty;
    private string _copiesError = string.Empty;
    private string _barcodeError = string.Empty;
    private string _coverError = string.Empty;
    private bool _isSaving;

    public AddEditBookViewModel(
        IBookService books,
        IFileDialogService files,
        IToastService toasts,
        INavigationService navigation,
        string? editingBookId)
    {
        _books = books;
        _files = files;
        _toasts = toasts;
        _navigation = navigation;
        _editingBookId = editingBookId;

        Categories = new ObservableCollection<string> { NewCategoryOption };
        LookupCommand = new AsyncRelayCommand(LookupAsync, _ => !IsEditMode);
        ResetLookupCommand = new RelayCommand(_ => ResetLookup());
        PickCoverCommand = new RelayCommand(_ => PickCover());
        ClearCoverCommand = new RelayCommand(_ => ClearCover());
        SaveCommand = new AsyncRelayCommand(SaveAsync, _ => !_isSaving);
        CancelCommand = new RelayCommand(_ => _navigation.GoBack());

        StartLoad();
    }

    public bool IsEditMode => _editingBookId != null;

    public string Heading => IsEditMode ? "Sửa thông tin sách" : "Thêm sách mới";

    public string SubHeading => IsEditMode
        ? "Chỉnh thông tin thư mục; có thể nhập thêm bản sao. Các ô có dấu * là bắt buộc."
        : "Tra cứu ISBN trước để tránh trùng. Các ô có dấu * là bắt buộc.";

    public string SaveButtonText => _foundBookId != null ? "Thêm bản sao" : IsEditMode ? "Lưu thay đổi" : "Lưu sách";

    public string CopiesLabel => IsEditMode || _foundBookId != null ? "Số bản nhập thêm" : "Số bản nhập *";

    public ObservableCollection<string> Categories { get; }

    public IReadOnlyList<string> Floors => FloorOptions;

    public ICommand LookupCommand { get; }
    public ICommand ResetLookupCommand { get; }
    public ICommand PickCoverCommand { get; }
    public ICommand ClearCoverCommand { get; }
    public ICommand SaveCommand { get; }
    public ICommand CancelCommand { get; }

    /// <summary>Đã tra cứu và thấy sách trong hệ thống: khóa thông tin, chỉ nhập thêm bản sao.</summary>
    public bool IsExistingMatch => _foundBookId != null;

    public bool AreMetadataEditable => _foundBookId == null;

    public bool ShowLookup => !IsEditMode;

    public bool IsNewCategory => _selectedCategory == NewCategoryOption;

    public string BookTitle { get => _bookTitle; set { if (SetProperty(ref _bookTitle, value)) TitleError = string.Empty; } }

    public string Author { get => _author; set { if (SetProperty(ref _author, value)) AuthorError = string.Empty; } }

    public string Isbn { get => _isbn; set { if (SetProperty(ref _isbn, value)) IsbnError = string.Empty; } }

    public string? SelectedCategory
    {
        get => _selectedCategory;
        set
        {
            if (SetProperty(ref _selectedCategory, value))
            {
                CategoryError = string.Empty;
                OnPropertyChanged(nameof(IsNewCategory));
            }
        }
    }

    public string NewCategoryName { get => _newCategoryName; set { if (SetProperty(ref _newCategoryName, value)) CategoryError = string.Empty; } }

    public string Publisher { get => _publisher; set => SetProperty(ref _publisher, value); }

    public string YearText { get => _yearText; set { if (SetProperty(ref _yearText, value)) YearError = string.Empty; } }

    public string PriceText { get => _priceText; set { if (SetProperty(ref _priceText, value)) PriceError = string.Empty; } }

    public string CallNumber { get => _callNumber; set => SetProperty(ref _callNumber, value); }

    public string Floor { get => _floor; set => SetProperty(ref _floor, value); }

    public string Shelf { get => _shelf; set => SetProperty(ref _shelf, value); }

    public string Description { get => _description; set => SetProperty(ref _description, value); }

    public string CopiesText { get => _copiesText; set { if (SetProperty(ref _copiesText, value)) CopiesError = string.Empty; } }

    public string StartBarcode { get => _startBarcode; set { if (SetProperty(ref _startBarcode, value)) BarcodeError = string.Empty; } }

    public string? CoverPath
    {
        get => _coverPath;
        private set
        {
            if (SetProperty(ref _coverPath, value))
            {
                OnPropertyChanged(nameof(HasCover));
                OnPropertyChanged(nameof(CanClearCover));
            }
        }
    }

    public bool HasCover => !string.IsNullOrEmpty(_coverPath);

    /// <summary>Chỉ cho phép "Bỏ ảnh" khi có ảnh mới chọn chưa tải lên (hoặc đang tạo mới chưa có ảnh đã lưu).</summary>
    public bool CanClearCover => _hasPendingCoverUpload || (_savedCoverPath == null && HasCover);

    public string LookupNote { get => _lookupNote; private set { if (SetProperty(ref _lookupNote, value)) OnPropertyChanged(nameof(HasLookupNote)); } }

    public bool HasLookupNote => _lookupNote.Length > 0;

    public BadgeKind LookupKind { get => _lookupKind; private set => SetProperty(ref _lookupKind, value); }

    public string TitleError { get => _titleError; private set => SetProperty(ref _titleError, value); }
    public string AuthorError { get => _authorError; private set => SetProperty(ref _authorError, value); }
    public string IsbnError { get => _isbnError; private set => SetProperty(ref _isbnError, value); }
    public string CategoryError { get => _categoryError; private set => SetProperty(ref _categoryError, value); }
    public string YearError { get => _yearError; private set => SetProperty(ref _yearError, value); }
    public string PriceError { get => _priceError; private set => SetProperty(ref _priceError, value); }
    public string CopiesError { get => _copiesError; private set => SetProperty(ref _copiesError, value); }
    public string BarcodeError { get => _barcodeError; private set => SetProperty(ref _barcodeError, value); }
    public string CoverError
    {
        get => _coverError;
        private set
        {
            if (SetProperty(ref _coverError, value))
            {
                OnPropertyChanged(nameof(HasCoverError));
            }
        }
    }
    public bool HasCoverError => _coverError.Length > 0;

    protected override async Task LoadCoreAsync(CancellationToken cancellationToken)
    {
        var categories = (await _books.GetCategoriesAsync(cancellationToken)).ValueOrThrow();
        Categories.Clear();
        foreach (var category in categories)
        {
            Categories.Add(category);
        }

        Categories.Add(NewCategoryOption);

        if (_editingBookId != null)
        {
            var book = (await _books.GetBookAsync(_editingBookId, cancellationToken)).ValueOrThrow();
            if (book == null)
            {
                _toasts.Show("Không tìm thấy sách cần sửa.", ToastKind.Danger, "Sửa sách");
                _navigation.GoBack();
                return;
            }

            FillFrom(book);
            _copiesText = "0";
            _startBarcode = string.Empty;
            _barcodeError = string.Empty;
            OnPropertyChanged(nameof(CopiesText));
            OnPropertyChanged(nameof(CopiesLabel));
            OnPropertyChanged(nameof(StartBarcode));
            OnPropertyChanged(nameof(BarcodeError));
        }
    }

    private async Task LookupAsync(object? parameter)
    {
        if (string.IsNullOrWhiteSpace(_isbn))
        {
            IsbnError = "Nhập hoặc quét ISBN để tra cứu.";
            return;
        }

        var lookup = await _books.GetBookByCodeAsync(_isbn);
        if (!lookup.Success)
        {
            // Lỗi tải không phải "sách chưa có trong hệ thống": không cho nhập như sách mới khi chưa biết sách đã tồn tại hay chưa.
            _foundBookId = null;
            LookupKind = BadgeKind.Danger;
            LookupNote = lookup.Message ?? "Không tra cứu được ISBN. Vui lòng thử lại.";
            return;
        }

        var book = lookup.Value;
        if (book != null)
        {
            _foundBookId = book.Id;
            FillFrom(book);
            LookupKind = BadgeKind.Success;
            LookupNote = $"Đã có trong hệ thống: “{book.Title}”. Thông tin được điền sẵn, chỉ cần nhập số bản nhập thêm.";
        }
        else
        {
            _foundBookId = null;
            LookupKind = BadgeKind.Info;
            LookupNote = "Chưa có trong hệ thống. Nhập đầy đủ thông tin sách mới.";
        }

        RaiseModeChanged();
    }

    private void ResetLookup()
    {
        _foundBookId = null;
        LookupNote = string.Empty;
        BookTitle = string.Empty;
        Author = string.Empty;
        Isbn = string.Empty;
        SelectedCategory = null;
        Publisher = string.Empty;
        YearText = string.Empty;
        PriceText = string.Empty;
        CallNumber = string.Empty;
        Shelf = string.Empty;
        Description = string.Empty;
        CopiesText = "1";
        StartBarcode = string.Empty;
        _savedCoverPath = null;
        _hasPendingCoverUpload = false;
        CoverError = string.Empty;
        CoverPath = null;
        RaiseModeChanged();
    }

    private void PickCover()
    {
        var path = _files.PickImage(out var error);
        if (error != null)
        {
            CoverError = error;
            _toasts.Show(error, ToastKind.Warning, "Ảnh bìa");
        }
        else if (path != null)
        {
            CoverError = string.Empty;
            _hasPendingCoverUpload = true;
            CoverPath = path;
        }
    }

    private void ClearCover()
    {
        CoverError = string.Empty;
        _hasPendingCoverUpload = false;
        CoverPath = _savedCoverPath;
    }

    private async Task SaveAsync(object? parameter)
    {
        if (!Validate(out var draft))
        {
            _toasts.Show("Vui lòng kiểm tra các ô báo lỗi.", ToastKind.Warning, "Chưa thể lưu");
            return;
        }

        _isSaving = true;
        CommandManager.InvalidateRequerySuggested();
        try
        {
            ServiceResult<Book> result;
            if (_foundBookId != null)
            {
                result = await _books.AddCopiesAsync(_foundBookId, draft.Copies, draft.StartBarcode);
            }
            else if (_editingBookId != null)
            {
                result = await _books.UpdateBookAsync(_editingBookId, draft);
            }
            else
            {
                result = await _books.AddBookAsync(draft);
            }

            if (!result.Success)
            {
                ApplyFailureToFields(result);
                return;
            }

            var savedBook = result.Value!;
            if (_foundBookId == null)
            {
                var transitionedToEdit = _editingBookId == null;
                if (transitionedToEdit)
                {
                    // Sách vừa được tạo: chuyển sang chế độ sửa sách này để nếu bước tải ảnh bìa lỗi,
                    // người dùng bấm Lưu lại sẽ không gọi POST /api/books gây trùng ISBN hoặc cộng bản sao lần hai.
                    _editingBookId = savedBook.Id;
                    foreach (var name in new[]
                    {
                        nameof(IsEditMode), nameof(Heading), nameof(SubHeading), nameof(SaveButtonText),
                        nameof(CopiesLabel), nameof(ShowLookup)
                    })
                    {
                        OnPropertyChanged(name);
                    }
                }

                // Xóa số bản nhập thêm và mã vạch đã lưu thành công (cả thêm mới lẫn sửa sách)
                // để tránh gửi trùng mã vạch / cộng bản sao lần hai nếu bước tải ảnh bìa lỗi và người dùng bấm Lưu lại.
                if (transitionedToEdit || draft.Copies > 0)
                {
                    _copiesText = "0";
                    _startBarcode = string.Empty;
                    _copiesError = string.Empty;
                    _barcodeError = string.Empty;
                    foreach (var name in new[] { nameof(CopiesText), nameof(StartBarcode), nameof(CopiesError), nameof(BarcodeError) })
                    {
                        OnPropertyChanged(name);
                    }
                }
            }

            if (_foundBookId == null && _hasPendingCoverUpload && !string.IsNullOrWhiteSpace(_coverPath))
            {
                CoverError = string.Empty;
                var uploadResult = await _books.UploadCoverAsync(savedBook.Id, _coverPath);
                if (!uploadResult.Success)
                {
                    ApplyFailureToFields(uploadResult);
                    if (string.IsNullOrEmpty(CoverError) && !string.IsNullOrWhiteSpace(uploadResult.Message))
                    {
                        CoverError = uploadResult.Message;
                    }

                    if (uploadResult.ErrorCode is null or ApiErrorCodes.ValidationFailed)
                    {
                        _toasts.Show(
                            $"Đã lưu thông tin sách nhưng tải ảnh bìa thất bại: {CoverError}",
                            ToastKind.Warning,
                            "Ảnh bìa");
                    }

                    return;
                }

                savedBook = uploadResult.Value ?? savedBook;
                _savedCoverPath = savedBook.CoverImagePath;
                _coverPath = savedBook.CoverImagePath;
                _hasPendingCoverUpload = false;
                OnPropertyChanged(nameof(CoverPath));
                OnPropertyChanged(nameof(HasCover));
                OnPropertyChanged(nameof(CanClearCover));
            }

            _toasts.Show(result.Message ?? "Đã lưu.", ToastKind.Success, "Quản lý sách");
            _navigation.GoBack();
        }
        finally
        {
            _isSaving = false;
            CommandManager.InvalidateRequerySuggested();
        }
    }

    /// <summary>Kiểm tra bắt buộc/định dạng theo từng ô và dựng BookDraft; false nếu có ô lỗi.</summary>
    private bool Validate(out BookDraft draft)
    {
        TitleError = string.IsNullOrWhiteSpace(_bookTitle) ? "Nhập tên sách." : string.Empty;
        AuthorError = string.IsNullOrWhiteSpace(_author) ? "Nhập tác giả." : string.Empty;
        // Định dạng chỉ kiểm tra cho sách mới: sách đã có trong hệ thống không gửi lại ISBN để tạo.
        IsbnError = string.IsNullOrWhiteSpace(_isbn)
            ? "Nhập ISBN."
            : IsEditMode || _foundBookId != null || FormValidation.IsValidIsbn(_isbn) ? string.Empty : "ISBN phải gồm 10 hoặc 13 chữ số.";

        var category = IsNewCategory ? _newCategoryName.Trim() : _selectedCategory?.Trim() ?? string.Empty;
        CategoryError = category.Length == 0 ? (IsNewCategory ? "Nhập tên thể loại mới." : "Chọn thể loại.") : string.Empty;

        var year = 0;
        YearError = string.Empty;
        if (!string.IsNullOrWhiteSpace(_yearText) && (!int.TryParse(_yearText.Trim(), out year) || year < 1000 || year > DateTime.Now.Year + 1))
        {
            YearError = "Năm xuất bản không hợp lệ.";
        }

        var price = 0m;
        PriceError = string.Empty;
        var priceDigits = _priceText.Replace(".", string.Empty).Replace(",", string.Empty).Replace(" ", string.Empty);
        if (priceDigits.Length > 0 && (!FormValidation.IsValidPrice(_priceText)
                                       || !decimal.TryParse(priceDigits, NumberStyles.None, CultureInfo.InvariantCulture, out price)))
        {
            PriceError = "Giá sách không hợp lệ.";
        }

        var copies = 0;
        var minCopies = IsEditMode && _foundBookId == null ? 0 : 1;
        CopiesError = !int.TryParse(_copiesText.Trim(), out copies) || copies < minCopies
            ? $"Số bản phải là số nguyên từ {minCopies} trở lên."
            : string.Empty;

        BarcodeError = CopiesError.Length == 0 && copies > 0 && string.IsNullOrWhiteSpace(_startBarcode)
            ? "Nhập mã vạch bắt đầu (vd. LB-000101)."
            : string.Empty;

        var shelf = string.IsNullOrWhiteSpace(_shelf) ? "—" : _shelf.Trim();
        draft = new BookDraft(
            _bookTitle, _author, _isbn, category, _publisher, year, price, _callNumber,
            $"{_floor} · {shelf}", _description, copies, _coverPath,
            string.IsNullOrWhiteSpace(_startBarcode) ? null : _startBarcode.Trim());

        return TitleError.Length == 0 && AuthorError.Length == 0 && IsbnError.Length == 0 && CategoryError.Length == 0
            && YearError.Length == 0 && PriceError.Length == 0 && CopiesError.Length == 0 && BarcodeError.Length == 0;
    }

    private void ApplyFailureToFields(ServiceResult<Book> result)
    {
        if (result.FieldErrors is { Count: > 0 } fields)
        {
            string? unmapped = null;
            foreach (var (key, messages) in fields)
            {
                var first = messages.FirstOrDefault(m => !string.IsNullOrWhiteSpace(m));
                if (first is null) continue;

                switch (key)
                {
                    case "Title": TitleError = first; break;
                    case "AuthorName": AuthorError = first; break;
                    case "Isbn": IsbnError = first; break;
                    case "CategoryName": CategoryError = first; break;
                    case "PublishYear": YearError = first; break;
                    case "Price": PriceError = first; break;
                    case "CopyCount" or "AdditionalCopies": CopiesError = first; break;
                    case "StartBarcode": BarcodeError = first; break;
                    case "File": CoverError = first; break;
                    default: unmapped ??= first; break;
                }
            }

            if (unmapped is not null)
                _toasts.Show(unmapped, ToastKind.Warning, "Dữ liệu không hợp lệ");
            return;
        }

        if (string.Equals(result.ErrorCode, "DUPLICATE_ISBN", StringComparison.Ordinal)
            || result.Message?.Contains("ISBN", StringComparison.OrdinalIgnoreCase) == true)
        {
            IsbnError = result.Message ?? "ISBN đã tồn tại.";
            return;
        }

        if (string.Equals(result.ErrorCode, "DUPLICATE_BARCODE", StringComparison.Ordinal)
            || result.Message?.Contains("mã vạch", StringComparison.OrdinalIgnoreCase) == true)
        {
            BarcodeError = result.Message ?? "Mã vạch đã tồn tại.";
            return;
        }

        if (result.ErrorCode is null)
            _toasts.Show(result.Message ?? "Không thể lưu sách.", ToastKind.Danger, "Không thể lưu");
    }

    private void FillFrom(Book book)
    {
        _bookTitle = book.Title;
        _author = book.Author;
        _isbn = book.Isbn;
        _selectedCategory = Categories.Contains(book.Category) ? book.Category : null;
        _publisher = book.Publisher;
        _yearText = book.Year > 0 ? book.Year.ToString() : string.Empty;
        _priceText = book.Price > 0 ? book.Price.ToString("0", CultureInfo.InvariantCulture) : string.Empty;
        _callNumber = book.CallNumber;
        _description = book.Description;
        _savedCoverPath = book.CoverImagePath;
        _coverPath = book.CoverImagePath;
        _hasPendingCoverUpload = false;
        _coverError = string.Empty;

        var parts = book.Shelf.Split(" · ", 2);
        _floor = parts.Length == 2 && FloorOptions.Contains(parts[0]) ? parts[0] : FloorOptions[2];
        _shelf = parts.Length == 2 ? (parts[1] == "—" ? string.Empty : parts[1]) : string.Empty;

        foreach (var name in new[]
        {
            nameof(BookTitle), nameof(Author), nameof(Isbn), nameof(SelectedCategory), nameof(Publisher), nameof(YearText),
            nameof(PriceText), nameof(CallNumber), nameof(Description), nameof(CoverPath), nameof(HasCover), nameof(CanClearCover),
            nameof(CoverError), nameof(HasCoverError), nameof(Floor), nameof(Shelf), nameof(IsNewCategory)
        })
        {
            OnPropertyChanged(name);
        }
    }

    private void RaiseModeChanged()
    {
        foreach (var name in new[]
        {
            nameof(IsExistingMatch), nameof(AreMetadataEditable), nameof(SaveButtonText), nameof(CopiesLabel)
        })
        {
            OnPropertyChanged(name);
        }
    }
}
