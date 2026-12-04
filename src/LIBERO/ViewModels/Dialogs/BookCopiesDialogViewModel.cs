using System.Collections.ObjectModel;
using System.Windows.Input;
using LIBERO.Models;
using LIBERO.Services.Data;
using LIBERO.Services.Toasts;
using LIBERO.ViewModels.Base;
using LIBERO.ViewModels.Reader;

namespace LIBERO.ViewModels.Dialogs;

/// <summary>Một dòng bản sao trong hộp thoại quản lý bản sao; Location/Note có thể sửa tại chỗ.</summary>
public sealed class CopyRowViewModel : ViewModelBase
{
    private BookCopy _copy;
    private string _location;
    private string _note;

    public CopyRowViewModel(BookCopy copy)
    {
        _copy = copy;
        _location = copy.Location;
        _note = copy.Note;
    }

    public string Barcode => _copy.Barcode;
    public CopyStatus Status => _copy.Status;
    public CopyCondition Condition => _copy.Condition;

    public string ConditionText => _copy.Condition switch
    {
        CopyCondition.Good => "Tốt",
        CopyCondition.Damaged => "Hỏng",
        _ => "Mất"
    };

    public string Location { get => _location; set => SetProperty(ref _location, value); }

    /// <summary>Ghi chú / lý do (bắt buộc khi ghi nhận hỏng hoặc mất).</summary>
    public string Note { get => _note; set => SetProperty(ref _note, value); }

    /// <summary>Bản đang mượn hoặc đang giữ cho đơn đặt giữ thì không được đổi tình trạng.</summary>
    public bool CanChangeCondition => _copy.Status is CopyStatus.Available or CopyStatus.Unavailable;

    public bool CanMarkProblem => CanChangeCondition && _copy.Condition == CopyCondition.Good;

    public bool CanRestore => _copy.Status == CopyStatus.Unavailable && _copy.Condition != CopyCondition.Good;

    public void Refresh(BookCopy copy)
    {
        _copy = copy;
        foreach (var name in new[] { nameof(Status), nameof(Condition), nameof(ConditionText), nameof(CanChangeCondition), nameof(CanMarkProblem), nameof(CanRestore) })
        {
            OnPropertyChanged(name);
        }
    }
}

/// <summary>
/// Quản lý bản sao của một đầu sách (BR-18, BR-19): xem mã vạch / trạng thái, sửa vị trí, ghi nhận bản hỏng hoặc mất
/// (chuyển sang Không khả dụng, kèm lý do) và đưa bản sao trở lại kho. Bản đang mượn hoặc đang giữ không đổi được.
/// </summary>
public sealed class BookCopiesDialogViewModel : DialogViewModelBase
{
    private readonly IBookService _books;
    private readonly IToastService _toasts;
    private readonly string _bookId;
    private string _summary = string.Empty;

    public BookCopiesDialogViewModel(IBookService books, IToastService toasts, Book book) : base("Quản lý bản sao")
    {
        _books = books;
        _toasts = toasts;
        _bookId = book.Id;
        BookTitle = book.Title;
        SaveLocationCommand = new AsyncRelayCommand(p => p is CopyRowViewModel row ? SaveLocationAsync(row) : Task.CompletedTask);
        MarkDamagedCommand = new AsyncRelayCommand(p => p is CopyRowViewModel row ? SetConditionAsync(row, CopyCondition.Damaged) : Task.CompletedTask);
        MarkLostCommand = new AsyncRelayCommand(p => p is CopyRowViewModel row ? SetConditionAsync(row, CopyCondition.Lost) : Task.CompletedTask);
        RestoreCommand = new AsyncRelayCommand(p => p is CopyRowViewModel row ? SetConditionAsync(row, CopyCondition.Good) : Task.CompletedTask);
        CloseCommand = new RelayCommand(_ => Close(true));
        _ = LoadAsync();
    }

    public string BookTitle { get; }
    public ObservableCollection<CopyRowViewModel> Rows { get; } = new();
    public ICommand SaveLocationCommand { get; }
    public ICommand MarkDamagedCommand { get; }
    public ICommand MarkLostCommand { get; }
    public ICommand RestoreCommand { get; }
    public ICommand CloseCommand { get; }

    public string Summary { get => _summary; private set => SetProperty(ref _summary, value); }

    private async Task LoadAsync()
    {
        var loaded = await _books.GetCopiesAsync(_bookId);
        if (!loaded.Success)
        {
            // Giữ nguyên danh sách đang hiện, không thay bằng danh sách rỗng như thể sách không có bản sao.
            Summary = loaded.Message ?? "Không tải được danh sách bản sao.";
            return;
        }

        Rows.Clear();
        foreach (var copy in loaded.Value!)
        {
            Rows.Add(new CopyRowViewModel(copy));
        }

        UpdateSummary();
    }

    private void UpdateSummary()
    {
        var available = Rows.Count(r => r.Status == CopyStatus.Available);
        var borrowed = Rows.Count(r => r.Status == CopyStatus.Borrowed);
        var reserved = Rows.Count(r => r.Status == CopyStatus.Reserved);
        var unavailable = Rows.Count(r => r.Status == CopyStatus.Unavailable);
        Summary = $"{Rows.Count} bản · {available} sẵn sàng · {borrowed} đang mượn · {reserved} đang giữ · {unavailable} không khả dụng";
    }

    private async Task SaveLocationAsync(CopyRowViewModel row)
    {
        var result = await _books.UpdateCopyAsync(row.Barcode, row.Location, row.Note);
        _toasts.Show(result.Message ?? (result.Success ? "Đã lưu." : "Không thể lưu."), result.Success ? ToastKind.Success : ToastKind.Danger, "Bản sao " + row.Barcode);
    }

    private async Task SetConditionAsync(CopyRowViewModel row, CopyCondition condition)
    {
        var result = await _books.SetCopyConditionAsync(row.Barcode, condition, condition == CopyCondition.Good ? string.Empty : row.Note);
        if (result.Success && result.Value != null)
        {
            row.Refresh(result.Value);
            UpdateSummary();
        }

        _toasts.Show(result.Message ?? (result.Success ? "Đã cập nhật." : "Không thể cập nhật."), result.Success ? ToastKind.Success : ToastKind.Danger, "Bản sao " + row.Barcode);
    }
}
