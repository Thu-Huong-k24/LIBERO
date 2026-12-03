using System.Windows.Threading;
using LIBERO.ViewModels.Base;

namespace LIBERO.ViewModels.Auth;

/// <summary>
/// Giờ mở cửa thư viện (07:30 - 20:00, Thứ 2 đến Thứ 7, nghỉ Chủ nhật) và trạng thái đang mở/đóng theo giờ máy.
/// Cập nhật mỗi phút.
/// </summary>
public sealed class OpeningHoursViewModel : ViewModelBase
{
    private static readonly TimeSpan OpenTimeValue = new(7, 30, 0);
    private static readonly TimeSpan CloseTimeValue = new(20, 0, 0);

    private readonly TimeProvider _timeProvider;
    private readonly DispatcherTimer _timer;
    private bool _isOpenNow;

    public OpeningHoursViewModel(TimeProvider timeProvider)
    {
        _timeProvider = timeProvider;
        Refresh();

        _timer = new DispatcherTimer { Interval = TimeSpan.FromMinutes(1) };
        _timer.Tick += (_, _) => Refresh();
        _timer.Start();
    }

    public string OpenTime => OpenTimeValue.ToString(@"hh\:mm");

    public string CloseTime => CloseTimeValue.ToString(@"hh\:mm");

    public string DaysText => "Thứ 2 – Thứ 7 · Chủ nhật nghỉ";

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
        IsOpenNow = now.DayOfWeek != DayOfWeek.Sunday
                    && now.TimeOfDay >= OpenTimeValue
                    && now.TimeOfDay < CloseTimeValue;
    }
}
