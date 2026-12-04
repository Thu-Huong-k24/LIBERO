namespace LIBERO.Api.Tests.Infrastructure;

/// <summary>
/// Chạy nhiều thao tác <b>cùng lúc</b> cho test tranh chấp (CLAUDE.md §1: hai request đồng thời → đúng một thành công,
/// một nhận 409). Mọi thao tác được khởi tạo và chờ ở một "cổng", rồi cổng mở một lần cho tất cả, nên chúng thật sự
/// chồng lên nhau thay vì chạy lần lượt do thời gian khởi động task chênh nhau.
/// </summary>
public static class Concurrent
{
    /// <summary>
    /// Trả kết quả theo đúng thứ tự <paramref name="actions"/>. Nếu có thao tác ném ngoại lệ, chờ các thao tác còn lại
    /// xong rồi ném lại (giống <see cref="Task.WhenAll(IEnumerable{Task})"/>).
    /// </summary>
    public static async Task<T[]> RunTogetherAsync<T>(params Func<Task<T>>[] actions)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(actions.Length, 2);

        var gate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var ready = new CountdownEvent(actions.Length);

        var tasks = actions.Select(action => Task.Run(async () =>
        {
            ready.Signal();
            await gate.Task;
            return await action();
        })).ToArray();

        // Chờ tất cả đã sẵn sàng rồi mới mở cổng.
        var allReady = await Task.Run(() => ready.Wait(TimeSpan.FromSeconds(10)));
        if (!allReady)
            throw new TimeoutException("Các thao tác không kịp sẵn sàng.");
        gate.SetResult();

        return await Task.WhenAll(tasks);
    }

    /// <summary>Như <see cref="RunTogetherAsync{T}"/> cho hai request HTTP; trả mã trạng thái theo thứ tự.</summary>
    public static async Task<HttpResponseMessage[]> SendTogetherAsync(params Func<Task<HttpResponseMessage>>[] requests)
        => await RunTogetherAsync(requests);
}
