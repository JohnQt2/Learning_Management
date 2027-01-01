using System.Globalization;

namespace LMS.CoreApplicationServices.Common;

/// <summary>Dữ liệu lưu theo UTC; thông báo cho người dùng và thống kê theo ngày dùng giờ Việt Nam (UTC+7, không đổi giờ mùa hè).</summary>
public static class VietnamTime
{
    private static readonly TimeSpan Offset = TimeSpan.FromHours(7);
    public static DateTime FromUtc(DateTime utc) => DateTime.SpecifyKind(utc + Offset, DateTimeKind.Unspecified);
    public static string Format(DateTime utc) => FromUtc(utc).ToString("HH:mm dd/MM/yyyy", CultureInfo.InvariantCulture);
    /// <summary>0 giờ của một ngày Việt Nam, đổi sang UTC.</summary>
    public static DateTime DayStartUtc(DateTime day) => DateTime.SpecifyKind(day.Date - Offset, DateTimeKind.Utc);
}
