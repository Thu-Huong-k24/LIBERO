using System.Windows.Threading;
using LIBERO.Services.Auth;
using LIBERO.ViewModels.Base;

namespace LIBERO.ViewModels.Auth;

/// <summary>
/// Giờ mở cửa thư viện (mặc định 07:30 - 20:00, Thứ 2 đến Thứ 7, nghỉ Chủ nhật; BR-37) và trạng thái đang mở/đóng theo giờ máy.
/// Tự nạp từ <see cref="IOpeningHoursService"/> khi bật chế độ API và cập nhật trạng thái mỗi phút.
/// </summary>
public sealed class OpeningHoursViewModel : ViewModelBase
{
    private readonly TimeProvider _timeProvider;
    private readonly DispatcherTimer _timer;
    private LibraryHours _hours = LibraryHours.Default;
    private bool _isOpenNow;

    public OpeningHoursViewModel(TimeProvider timeProvider, IOpeningHoursService? service = null)
    {
        _timeProvider = timeProvider;
        Refresh();

        _timer = new DispatcherTimer { Interval = TimeSpan.FromMinutes(1) };
        _timer.Tick += (_, _) => Refresh();
        _timer.Start();

        if (service is not null)
        {
            _ = LoadAsync(service);
        }
    }

    public string OpenTime => _hours.OpenTime.ToString(@"hh\:mm");

    public string CloseTime => _hours.CloseTime.ToString(@"hh\:mm");

    public string DaysText => FormatDays(_hours.OpenIsoWeekdays);

    public bool IsOpenNow
    {
        get => _isOpenNow;
        private set
        {
            if (SetProperty(ref _isOpenNow, value))
            {
                OnPropertyChanged(nameof(StatusText));
            }
        }
    }

    public string StatusText => IsOpenNow ? "Đang mở cửa" : "Đang đóng cửa";

    public void Refresh()
    {
        var now = _timeProvider.GetLocalNow();
        var isoDay = now.DayOfWeek == DayOfWeek.Sunday ? 7 : (int)now.DayOfWeek;
        IsOpenNow = _hours.OpenIsoWeekdays.Contains(isoDay)
                    && now.TimeOfDay >= _hours.OpenTime
                    && now.TimeOfDay < _hours.CloseTime;
    }

    private async Task LoadAsync(IOpeningHoursService service)
    {
        var result = await service.GetOpeningHoursAsync();
        if (!result.Success || result.Value is null)
        {
            return;
        }

        _hours = result.Value;
        OnPropertyChanged(nameof(OpenTime));
        OnPropertyChanged(nameof(CloseTime));
        OnPropertyChanged(nameof(DaysText));
        Refresh();
    }

    private static string FormatDays(IReadOnlyList<int> openDays)
    {
        var sorted = openDays.Distinct().Where(d => d is >= 1 and <= 7).Order().ToArray();
        if (sorted.SequenceEqual([1, 2, 3, 4, 5, 6]))
            return "Thứ 2 – Thứ 7 · Chủ nhật nghỉ";
        if (sorted.SequenceEqual([1, 2, 3, 4, 5, 6, 7]))
            return "Mở cửa tất cả các ngày trong tuần";
        if (sorted.SequenceEqual([1, 2, 3, 4, 5]))
            return "Thứ 2 – Thứ 6 · Thứ 7, Chủ nhật nghỉ";

        return string.Join(", ", sorted.Select(d => d == 7 ? "Chủ nhật" : $"Thứ {d + 1}"));
    }
}
