namespace SportBooking.Constants;

public static class MaintenanceStatus
{
    public const string Scheduled = "Scheduled";
    public const string InProgress = "InProgress";
    public const string Completed = "Completed";
    public const string Cancelled = "Cancelled";

    public static string Label(string status) => status switch
    {
        Scheduled => "Đã lên lịch",
        InProgress => "Đang bảo trì",
        Completed => "Đã hoàn thành",
        Cancelled => "Đã hủy",
        _ => "Chưa xác định"
    };
}
