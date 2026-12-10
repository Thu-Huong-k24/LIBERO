using LIBERO.Api.Domain;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace LIBERO.Api.Jobs;

/// <summary>
/// Dịch vụ nền chạy 4 tác vụ lưu thông theo lịch SRS §9.6 (D-15, BE-309, UC-20):
/// hết hạn đặt giữ (10 phút), nhắc đơn giữ sắp hết hạn (60 phút), đánh dấu quá hạn (01:00 VN) và nhắc trả sách (08:00 VN).
/// </summary>
public sealed class CirculationJobsHostedService(
    IServiceScopeFactory scopeFactory,
    TimeProvider clock,
    IOptions<CirculationJobsOptions> options,
    ILogger<CirculationJobsHostedService> logger) : BackgroundService
{
    private static readonly TimeSpan TickInterval = TimeSpan.FromMinutes(1);
    private static readonly TimeSpan ExpireInterval = TimeSpan.FromMinutes(10);
    private static readonly TimeSpan ReservationReminderInterval = TimeSpan.FromMinutes(60);
    private static readonly TimeOnly OverdueRunAfterVn = new(1, 0);
    private static readonly TimeOnly DueReminderRunAfterVn = new(8, 0);

    // shortcut: lưu mốc chạy gần nhất trong bộ nhớ (1 instance theo D-32); cần bảng job_runs hoặc khóa phân tán nếu chạy nhiều instance.
    private DateTimeOffset? _lastExpireUtc;
    private DateTimeOffset? _lastReservationReminderUtc;
    private DateOnly? _lastOverdueDateVn;
    private DateOnly? _lastDueReminderDateVn;

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (!options.Value.Enabled)
            return;

        await RunTickAsync(stoppingToken);

        using var timer = new PeriodicTimer(TickInterval, clock);
        while (await timer.WaitForNextTickAsync(stoppingToken))
            await RunTickAsync(stoppingToken);
    }

    public async Task RunTickAsync(CancellationToken ct = default)
    {
        var nowUtc = clock.GetUtcNow();
        var nowLocal = nowUtc.UtcDateTime.Add(VietnamCalendar.Offset);
        var todayVn = DateOnly.FromDateTime(nowLocal);
        var timeVn = TimeOnly.FromDateTime(nowLocal);

        if (_lastExpireUtc is null || nowUtc - _lastExpireUtc.Value >= ExpireInterval)
        {
            await RunJobAsync("ExpireReservations", r => r.ExpireReservationsAsync(ct), ct);
            _lastExpireUtc = nowUtc;
        }

        if (_lastReservationReminderUtc is null || nowUtc - _lastReservationReminderUtc.Value >= ReservationReminderInterval)
        {
            await RunJobAsync("ReservationExpiryReminder", r => r.SendReservationExpiryRemindersAsync(ct), ct);
            _lastReservationReminderUtc = nowUtc;
        }

        if (timeVn >= OverdueRunAfterVn && _lastOverdueDateVn != todayVn)
        {
            await RunJobAsync("MarkOverdueLoans", r => r.MarkOverdueLoansAsync(ct), ct);
            _lastOverdueDateVn = todayVn;
        }

        if (timeVn >= DueReminderRunAfterVn && _lastDueReminderDateVn != todayVn)
        {
            await RunJobAsync("DueReminder", r => r.SendDueRemindersAsync(ct), ct);
            _lastDueReminderDateVn = todayVn;
        }
    }

    private async Task RunJobAsync(string jobName, Func<CirculationJobRunner, Task<int>> run, CancellationToken ct)
    {
        try
        {
            await using var scope = scopeFactory.CreateAsyncScope();
            var runner = scope.ServiceProvider.GetRequiredService<CirculationJobRunner>();
            var processed = await run(runner);
            if (processed > 0)
                logger.LogInformation("Job {JobName} đã xử lý {Count} bản ghi.", jobName, processed);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogError(ex, "Job {JobName} gặp lỗi ngoài dự kiến.", jobName);
        }
    }
}

