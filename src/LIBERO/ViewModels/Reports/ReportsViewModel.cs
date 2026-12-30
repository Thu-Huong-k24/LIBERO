using System.Collections.ObjectModel;
using System.Windows.Input;
using LIBERO.Controls;
using LIBERO.Helpers;
using LIBERO.Models;
using LIBERO.Services.Data;
using LIBERO.Services.Dialogs;
using LIBERO.Services.Toasts;
using LIBERO.ViewModels.Base;
using LIBERO.ViewModels.Pages;
using LIBERO.ViewModels.Reader;

namespace LIBERO.ViewModels.Reports;

/// <summary>
/// Báo cáo & thống kê, dùng chung cho Admin và Thủ thư (BR-32). Chọn kỳ (3 tháng / 6 tháng / năm nay), 3 KPI, xu hướng
/// mượn trả, doanh thu phạt, top sách và sách quá hạn. Mọi số liệu do IReportService tính từ phiếu mượn. Xuất CSV theo
/// kỳ đang chọn; PDF/Excel chưa hỗ trợ (cần thư viện bên thứ ba).
/// </summary>
public sealed class ReportsViewModel : AsyncPageViewModelBase
{
    private static readonly IReadOnlyList<FilterOption<ReportPeriod>> PeriodOptions = new[]
    {
        new FilterOption<ReportPeriod>("3 tháng gần nhất", ReportPeriod.Last3Months),
        new FilterOption<ReportPeriod>("6 tháng gần nhất", ReportPeriod.Last6Months),
        new FilterOption<ReportPeriod>("Năm nay", ReportPeriod.ThisYear)
    };

    private readonly IReportService _reports;
    private readonly IReportExportService _export;
    private readonly IFileDialogService _files;
    private readonly IToastService _toasts;
    private FilterOption<ReportPeriod> _period = PeriodOptions[1];
    private ReportData? _data;
    private string _searchKeyword = string.Empty;
    private List<TopBookRow> _allTopBooks = new();
    private List<OverdueRow> _allOverdue = new();

    public ReportsViewModel(IReportService reports, IReportExportService export, IFileDialogService files, IToastService toasts)
    {
        _reports = reports;
        _export = export;
        _files = files;
        _toasts = toasts;
        ExportCommand = new AsyncRelayCommand(ExportAsync, _ => _data != null && !IsLoading);
        StartLoad();
    }

    public override string SearchPlaceholder => "Lọc sách mượn nhiều hoặc quá hạn...";
    public override bool CanSearch => true;
    public override string InitialSearchText => _searchKeyword;
    public override void ApplySearch(string text)
    {
        text ??= string.Empty;
        if (_searchKeyword == text) return;
        _searchKeyword = text;
        ApplyFilter();
    }

    public IReadOnlyList<FilterOption<ReportPeriod>> Periods => PeriodOptions;

    public ICommand ExportCommand { get; }

    public ObservableCollection<TopBookRow> TopBooks { get; } = new();

    public ObservableCollection<OverdueRow> Overdue { get; } = new();

    public IReadOnlyList<string> Labels { get; private set; } = Array.Empty<string>();

    public IReadOnlyList<double> BorrowedValues { get; private set; } = Array.Empty<double>();

    public IReadOnlyList<double> ReturnedValues { get; private set; } = Array.Empty<double>();

    public IReadOnlyList<double> FineValues { get; private set; } = Array.Empty<double>();

    public FilterOption<ReportPeriod> SelectedPeriod
    {
        get => _period;
        set
        {
            if (value != null && SetProperty(ref _period, value))
            {
                StartLoad();
            }
        }
    }

    public string BorrowedText => (_data?.BorrowedThisMonth ?? 0).ToString("N0");

    public string BorrowedTrend => Trend(_data?.BorrowedThisMonth ?? 0, _data?.BorrowedPrevMonth ?? 0);

    public TrendDirection BorrowedDirection => Direction(_data?.BorrowedThisMonth ?? 0, _data?.BorrowedPrevMonth ?? 0);

    public string OverdueText => (_data?.OverdueNow ?? 0).ToString("N0");

    public string FinesText => ReaderText.Money(_data?.FinesThisMonth ?? 0);

    public string FinesTrend => Trend((double)(_data?.FinesThisMonth ?? 0), (double)(_data?.FinesPrevMonth ?? 0));

    public TrendDirection FinesDirection => Direction((double)(_data?.FinesThisMonth ?? 0), (double)(_data?.FinesPrevMonth ?? 0));

    public bool HasTopBooks => TopBooks.Count > 0;

    public bool HasOverdue => Overdue.Count > 0;

    protected override async Task LoadCoreAsync(CancellationToken cancellationToken)
    {
        var data = (await _reports.GetReportAsync(_period.Value, cancellationToken)).ValueOrThrow();
        cancellationToken.ThrowIfCancellationRequested();
        _data = data;
        Labels = data.Months.Select(m => m.Label).ToList();
        BorrowedValues = data.Months.Select(m => (double)m.Borrowed).ToList();
        ReturnedValues = data.Months.Select(m => (double)m.Returned).ToList();
        FineValues = data.Months.Select(m => (double)m.FinesCollected).ToList();
        _allTopBooks = data.TopBooks.ToList();
        _allOverdue = data.Overdue.ToList();
        ApplyFilter();
        foreach (var name in new[]
        {
            nameof(Labels), nameof(BorrowedValues), nameof(ReturnedValues), nameof(FineValues), nameof(BorrowedText), nameof(BorrowedTrend),
            nameof(BorrowedDirection), nameof(OverdueText), nameof(FinesText), nameof(FinesTrend), nameof(FinesDirection)
        })
        {
            OnPropertyChanged(name);
        }
    }

    private void ApplyFilter()
    {
        TopBooks.Clear();
        foreach (var row in _allTopBooks.Where(r => TextSearch.MatchesAny(_searchKeyword, r.Title, r.BookId)))
        {
            TopBooks.Add(row);
        }

        Overdue.Clear();
        foreach (var row in _allOverdue.Where(r => TextSearch.MatchesAny(_searchKeyword, r.BookTitle, r.BorrowerName, r.LoanId)))
        {
            Overdue.Add(row);
        }

        OnPropertyChanged(nameof(HasTopBooks));
        OnPropertyChanged(nameof(HasOverdue));
    }

    private static string Trend(double current, double previous)
    {
        if (previous <= 0)
        {
            return current <= 0 ? "Chưa có dữ liệu tháng trước" : "Tháng trước chưa có dữ liệu";
        }

        var delta = (current - previous) / previous * 100;
        return $"{Math.Abs(delta):0.#}% so với tháng trước";
    }

    private static TrendDirection Direction(double current, double previous)
        => previous <= 0 || current == previous ? TrendDirection.None : current > previous ? TrendDirection.Up : TrendDirection.Down;

    private async Task ExportAsync(object? parameter)
    {
        if (_data == null)
        {
            return;
        }

        var path = _files.PickSaveCsv($"bao-cao-{DateTime.Now:yyyyMMdd}.csv");
        if (path == null)
        {
            return;
        }

        var result = await _export.ExportCsvAsync(_data, path);
        _toasts.Show(result.Message ?? (result.Success ? "Đã xuất báo cáo." : "Không thể xuất báo cáo."), result.Success ? ToastKind.Success : ToastKind.Danger, "Xuất báo cáo");
    }
}
