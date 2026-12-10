using Microsoft.Extensions.Options;

namespace LIBERO.Api.Notifications;

/// <summary>Cấu hình mục <c>EmailOutbox</c>.</summary>
public sealed class EmailOutboxOptions
{
    public const string SectionName = "EmailOutbox";

    /// <summary>Tắt trong test (để test tự gọi <see cref="EmailOutboxDispatcher"/>) hoặc khi chạy nhiều bản API mà chỉ muốn một bản gửi.</summary>
    public bool Enabled { get; set; } = true;

    public int PollSeconds { get; set; } = 30;

    public int BatchSize { get; set; } = 20;
}

/// <summary>
/// BE-009: worker nền gửi email outbox định kỳ (D-29). Mỗi lượt tạo scope mới và gọi <see cref="EmailOutboxDispatcher"/>; lỗi một lượt chỉ ghi log,
/// không dừng worker. Chạy nhiều bản API cùng lúc vẫn an toàn nhờ <c>FOR UPDATE SKIP LOCKED</c>.
/// </summary>
public sealed partial class EmailOutboxWorker(
    IServiceScopeFactory scopes, IOptions<EmailOutboxOptions> options, ILogger<EmailOutboxWorker> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var settings = options.Value;
        if (!settings.Enabled)
            return;

        using var timer = new PeriodicTimer(TimeSpan.FromSeconds(Math.Max(1, settings.PollSeconds)));
        do
        {
            try
            {
                await using var scope = scopes.CreateAsyncScope();
                var dispatcher = scope.ServiceProvider.GetRequiredService<EmailOutboxDispatcher>();
                var result = await dispatcher.DispatchDueAsync(Math.Max(1, settings.BatchSize), stoppingToken);
                if (result.Sent + result.Retried + result.Failed > 0)
                    LogBatch(logger, result.Sent, result.Retried, result.Failed);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                return;
            }
            catch (Exception ex)
            {
                LogError(logger, ex);
            }
        }
        while (await timer.WaitForNextTickAsync(stoppingToken).ConfigureAwait(false));
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Email outbox: gửi {Sent}, hẹn lại {Retried}, thất bại {Failed}.")]
    private static partial void LogBatch(ILogger logger, int sent, int retried, int failed);

    [LoggerMessage(Level = LogLevel.Error, Message = "Lượt gửi email outbox lỗi; sẽ thử lại ở lượt sau.")]
    private static partial void LogError(ILogger logger, Exception ex);
}
