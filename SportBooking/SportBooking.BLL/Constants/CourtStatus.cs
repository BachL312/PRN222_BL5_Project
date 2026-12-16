namespace SportBooking.Constants;

public static class CourtStatus
{
    public const string Active = "Active";
    public const string Inactive = "Inactive";
    public const string Maintenance = "Maintenance";

    public static IReadOnlyDictionary<string, string> Labels { get; } = new Dictionary<string, string>
    {
        [Active] = "Đang hoạt động",
        [Inactive] = "Ngừng hoạt động",
        [Maintenance] = "Bảo trì"
    };
}
