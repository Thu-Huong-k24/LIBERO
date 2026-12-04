namespace LIBERO.Api.Tests.Domain;

/// <summary>Tạo thời điểm UTC từ giờ địa phương Việt Nam (UTC+7) để test ranh giới nửa đêm.</summary>
internal static class VnTime
{
    public static DateTimeOffset At(int year, int month, int day, int hour = 0, int minute = 0, int second = 0)
        => new DateTimeOffset(year, month, day, hour, minute, second, TimeSpan.FromHours(7)).ToUniversalTime();
}
