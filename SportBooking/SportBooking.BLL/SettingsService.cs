using System.ComponentModel.DataAnnotations;
using Microsoft.EntityFrameworkCore;
using SportBooking.DAL;
using SportBooking.Models;

namespace SportBooking.BLL;

public sealed class WebsiteSettingsInput
{
    [Required, StringLength(150)]
    public string SiteName { get; set; } = "SportBooking";
    [Required, EmailAddress, StringLength(254)]
    public string SupportEmail { get; set; } = "support@example.com";
    [Required, StringLength(1000)]
    public string Announcement { get; set; } = "Chào mừng đến với SportBooking.";
}

public sealed class SettingsService(Repository repository, AccessService access)
{
    public async Task<WebsiteSettingsInput> GetAsync(int actor)
    {
        await access.RequireAdminAsync(actor);
        var values = await repository.Query<WebsiteSetting>().AsNoTracking().ToDictionaryAsync(x => x.Key, x => x.Value);
        return new() { SiteName = values.GetValueOrDefault("SiteName", "SportBooking"), SupportEmail = values.GetValueOrDefault("SupportEmail", "support@example.com"), Announcement = values.GetValueOrDefault("Announcement", "Chào mừng đến với SportBooking.") };
    }

    public async Task<Dictionary<string, string>> PublicAsync() => await repository.Query<WebsiteSetting>().AsNoTracking().ToDictionaryAsync(x => x.Key, x => x.Value);

    public async Task SaveAsync(int actor, WebsiteSettingsInput input)
    {
        await access.RequireAdminAsync(actor);
        AccountService.Validate(input);
        foreach (var pair in new Dictionary<string, string> { ["SiteName"] = input.SiteName, ["SupportEmail"] = input.SupportEmail, ["Announcement"] = input.Announcement })
        {
            var item = await repository.Query<WebsiteSetting>().SingleOrDefaultAsync(x => x.Key == pair.Key);
            if (item == null)
            {
                repository.Add(new WebsiteSetting { Key = pair.Key, Value = pair.Value });
            }
            else
            {
                item.Value = pair.Value;
            }
        }
        access.Audit(actor, "Update", "WebsiteSettings", "Global");
        await repository.SaveAsync();
    }
}
