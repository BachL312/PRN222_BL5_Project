using Microsoft.AspNetCore.Mvc;
using SportBooking.Helpers;

namespace SportBooking.Controllers;

public sealed class MediaController(IWebHostEnvironment environment) : Controller
{
    private static readonly (string Extension, string ContentType)[] LegacyImageTypes =
        [(".jpg", "image/jpeg"), (".png", "image/png"), (".webp", "image/webp")];

    [HttpGet(WebImageUrl.LegacyImagePath + "{key:length(32)}")]
    public IActionResult Image(string key)
    {
        if (!Guid.TryParseExact(key, "N", out var id))
        {
            return NotFound();
        }

        foreach (var (extension, contentType) in LegacyImageTypes)
        {
            var path = Path.Combine(environment.ContentRootPath, "App_Data", "legacy-images", $"{id:N}{extension}");
            if (System.IO.File.Exists(path))
            {
                Response.Headers["X-Content-Type-Options"] = "nosniff";
                Response.Headers.CacheControl = "public, max-age=86400";
                return PhysicalFile(path, contentType);
            }
        }
        return NotFound();
    }
}
