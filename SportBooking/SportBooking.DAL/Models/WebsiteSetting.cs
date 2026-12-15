using System.ComponentModel.DataAnnotations;
namespace SportBooking.Models;
public sealed class WebsiteSetting
{
    [Key, MaxLength(100)] public string Key { get; set; } = "";
    [MaxLength(1000)] public string Value { get; set; } = "";
}
