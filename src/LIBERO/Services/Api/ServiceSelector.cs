namespace LIBERO.Services.Api;

/// <summary>
/// Nơi duy nhất quyết định dùng mock hay API cho một nhóm dịch vụ (composition root trong <c>App.xaml.cs</c>).
/// Cờ tắt → mock, không đụng tới API. Cờ bật mà chưa có adapter thì <b>báo lỗi ngay lúc khởi động</b> thay vì lặng lẽ chạy
/// mock trong khi người dùng tưởng đang dùng API.
/// </summary>
public static class ServiceSelector
{
    /// <param name="group">Tên nhóm để hiển thị trong thông báo lỗi.</param>
    /// <param name="flags">
    /// Tên cờ thật nêu trong thông báo lỗi khi nhóm không có đúng một cờ <c>Api:Use{group}</c> (vd. nhóm Catalog/Books
    /// bật bởi <c>UseCatalog</c> hoặc <c>UseBooks</c>). Bỏ trống thì dùng <c>Api:Use{group}</c>.
    /// </param>
    public static T Pick<T>(string group, bool useApi, Func<T> mock, Func<T>? api, string? flags = null)
    {
        if (!useApi)
            return mock();

        return api is null
            ? throw new InvalidOperationException(
                $"Cờ {flags ?? $"Api:Use{group}"} đang bật nhưng nhóm '{group}' chưa có ApiXxxService. Tắt cờ để dùng mock.")
            : api();
    }
}
