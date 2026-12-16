namespace SportBooking.BLL;

public sealed class BusinessException(string message) : Exception(message);

public static class VietnamTime
{
    public const int UtcOffsetHours = 7;

    public static readonly TimeZoneInfo Zone = TimeZoneInfo.FindSystemTimeZoneById("SE Asia Standard Time");

    public static DateTime Local(DateTime utc) => TimeZoneInfo.ConvertTimeFromUtc(DateTime.SpecifyKind(utc, DateTimeKind.Utc), Zone);

    public static DateTime Utc(DateTime local) => TimeZoneInfo.ConvertTimeToUtc(DateTime.SpecifyKind(local, DateTimeKind.Unspecified), Zone);
    public static DateTime Now => Local(DateTime.UtcNow);
}
