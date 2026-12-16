namespace SportBooking.Constants;

public static class PricingRuleType
{
    public const string Weekly = "Weekly";
    public const string SpecialDate = "SpecialDate";
    public const byte AllDays = 7;

    public static IReadOnlyDictionary<string, string> Labels { get; } = new Dictionary<string, string>
    {
        [Weekly] = "Theo tuần",
        [SpecialDate] = "Ngày đặc biệt"
    };

    public static IReadOnlyList<string> Weekdays { get; } =
        ["Chủ nhật", "Thứ hai", "Thứ ba", "Thứ tư", "Thứ năm", "Thứ sáu", "Thứ bảy", "Cả tuần"];
}
