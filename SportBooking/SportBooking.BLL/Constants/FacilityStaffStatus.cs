namespace SportBooking.Constants;

public static class FacilityStaffStatus
{
    public const string Active = "Active";
    public const string Suspended = "Suspended";
    public const string Resigned = "Resigned";

    public static string Label(string status) => status switch
    {
        Active => "Đang phân công",
        Suspended => "Đã khóa quyền",
        Resigned => "Đã nghỉ việc",
        _ => "Chưa xác định"
    };
}
