namespace SportBooking.Constants;

public static class ServiceTypes
{
    public const string Sale = "Sale";
    public const string Rental = "Rental";

    public static IReadOnlyDictionary<string, string> Labels { get; } = new Dictionary<string, string>
    {
        [Sale] = "Bán",
        [Rental] = "Cho thuê"
    };
}
