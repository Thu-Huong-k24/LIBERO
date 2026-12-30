using System.Collections.ObjectModel;
using System.Windows.Input;
using LIBERO.Controls;
using LIBERO.Helpers;
using LIBERO.Models;
using LIBERO.Services.Data;
using LIBERO.Services.Navigation;
using LIBERO.Services.Session;
using LIBERO.ViewModels.Base;
using LIBERO.ViewModels.Pages;
using LIBERO.ViewModels.Reader;

namespace LIBERO.ViewModels.Admin;

/// <summary>
/// Tổng quan Quản trị viên: tổng người dùng, tài khoản bị khóa, phạt thu tháng này, lượt mượn tháng này, xu hướng 6 tháng
/// và 5 hoạt động gần nhất trong nhật ký. Mọi số liệu tính từ dữ liệu mock hiện hành (IReportService.GetAdminOverviewAsync).
/// </summary>
public sealed class AdminDashboardViewModel : AsyncPageViewModelBase
{
    private readonly IReportService _reports;
    private readonly ISessionContext _session;
    private AdminOverview? _overview;
    private string _searchKeyword = string.Empty;
    private List<AuditRowViewModel> _allRecent = new();

    public AdminDashboardViewModel(IReportService reports, ISessionContext session, INavigationService navigation)
    {
        _reports = reports;
        _session = session;
        GoUsersCommand = new RelayCommand(_ => navigation.Navigate(AppRoute.Users));
        GoReportsCommand = new RelayCommand(_ => navigation.Navigate(AppRoute.Reports));
        GoConfigCommand = new RelayCommand(_ => navigation.Navigate(AppRoute.SystemConfig, 0));
        GoAuditCommand = new RelayCommand(_ => navigation.Navigate(AppRoute.SystemConfig, 2));
        StartLoad();
    }

    public override string SearchPlaceholder => "Lọc hoạt động gần đây...";
    public override bool CanSearch => true;
    public override string InitialSearchText => _searchKeyword;
    public override void ApplySearch(string text)
    {
        text ??= string.Empty;
        if (_searchKeyword == text) return;
        _searchKeyword = text;
        ApplyFilter();
    }

    public ICommand GoUsersCommand { get; }
    public ICommand GoReportsCommand { get; }
    public ICommand GoConfigCommand { get; }
    public ICommand GoAuditCommand { get; }

    public ObservableCollection<AuditRowViewModel> Recent { get; } = new();

    public IReadOnlyList<string> Labels { get; private set; } = Array.Empty<string>();
    public IReadOnlyList<double> BorrowedValues { get; private set; } = Array.Empty<double>();

    public string Greeting => $"Xin chào, {_session.DisplayName.Split(' ', StringSplitOptions.RemoveEmptyEntries).Last()}.";

    public string HeroText => _overview == null
        ? "Đang tổng hợp số liệu hệ thống..."
        : $"Hệ thống có {_overview.TotalUsers} tài khoản, trong đó {_overview.LockedUsers} tài khoản đang bị khóa.";

    public string UsersText => (_overview?.TotalUsers ?? 0).ToString("N0");
    public string LockedText => (_overview?.LockedUsers ?? 0).ToString("N0");
    public string FinesText => ReaderText.Money(_overview?.FinesThisMonth ?? 0);
    public string BorrowedText => (_overview?.BorrowedThisMonth ?? 0).ToString("N0");
    public string UsersDetail => _overview == null ? string.Empty : $"{_overview.Readers} độc giả · {_overview.Librarians} thủ thư · {_overview.Admins} quản trị";
    public BadgeKind LockedTone => (_overview?.LockedUsers ?? 0) > 0 ? BadgeKind.Warning : BadgeKind.Success;
    public bool HasRecent => Recent.Count > 0;

    protected override async Task LoadCoreAsync(CancellationToken cancellationToken)
    {
        var data = (await _reports.GetAdminOverviewAsync(cancellationToken)).ValueOrThrow();
        cancellationToken.ThrowIfCancellationRequested();
        _overview = data;
        Labels = data.Months.Select(m => m.Label).ToList();
        BorrowedValues = data.Months.Select(m => (double)m.Borrowed).ToList();
        _allRecent = data.Recent.Select(entry => new AuditRowViewModel(entry)).ToList();
        ApplyFilter();
        foreach (var name in new[]
        {
            nameof(HeroText), nameof(UsersText), nameof(LockedText), nameof(FinesText), nameof(BorrowedText), nameof(UsersDetail),
            nameof(LockedTone), nameof(Labels), nameof(BorrowedValues)
        })
        {
            OnPropertyChanged(name);
        }
    }

    private void ApplyFilter()
    {
        Recent.Clear();
        foreach (var row in _allRecent.Where(r => TextSearch.MatchesAny(_searchKeyword, r.ShortTimeText, r.Action, r.Target, r.Actor, r.Detail)))
        {
            Recent.Add(row);
        }

        OnPropertyChanged(nameof(HasRecent));
    }
}
