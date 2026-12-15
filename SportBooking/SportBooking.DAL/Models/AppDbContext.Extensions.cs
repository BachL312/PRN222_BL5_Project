using Microsoft.EntityFrameworkCore;
namespace SportBooking.Models;
public partial class AppDbContext
{
    partial void OnModelCreatingPartial(ModelBuilder modelBuilder) => modelBuilder.Entity<WebsiteSetting>().ToTable("WebsiteSettings");
}
