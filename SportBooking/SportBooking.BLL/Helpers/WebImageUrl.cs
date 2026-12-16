namespace SportBooking.Helpers;

public static class WebImageUrl
{
    public const string LegacyImagePath = "/media/images/";

    public static bool IsValid(string? url) =>
        Uri.TryCreate(url, UriKind.Absolute, out var uri) &&
        (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps);

    public static bool IsSupported(string? url) => IsLegacyImage(url) || IsValid(url);

    public static bool IsDriveViewer(string? url) =>
        Uri.TryCreate(url, UriKind.Absolute, out var uri) &&
        uri.Host.Equals("drive.google.com", StringComparison.OrdinalIgnoreCase) &&
        (uri.AbsolutePath.StartsWith("/file/", StringComparison.Ordinal) ||
         uri.AbsolutePath.StartsWith("/drive/", StringComparison.Ordinal) ||
         uri.AbsolutePath == "/open");

    public static string ForRendering(string url) => IsLegacyImage(url) ? "~" + url : url;

    private static bool IsLegacyImage(string? url) =>
        url is not null && url.Length == LegacyImagePath.Length + 32 &&
        url.StartsWith(LegacyImagePath, StringComparison.Ordinal) &&
        Guid.TryParseExact(url.AsSpan(LegacyImagePath.Length), "N", out _);
}
