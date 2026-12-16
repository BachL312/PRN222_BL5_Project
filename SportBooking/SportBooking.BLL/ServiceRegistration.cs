using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using SportBooking.BLL.Owner;
using SportBooking.DAL;
using SportBooking.Models;

namespace SportBooking.BLL;

public static class ServiceRegistration
{
    public static IServiceCollection AddSportBooking(this IServiceCollection services, string connection)
    {
        services.AddDbContext<AppDbContext>(o => o.UseSqlServer(connection));
        services.AddScoped<Repository>();
        services.AddScoped<IPasswordHasher<User>, PasswordHasher<User>>();
        services.AddScoped<AccountService>();
        services.AddScoped<AccessService>();
        services.AddScoped<CatalogService>();
        services.AddScoped<BookingService>();
        services.AddScoped<PlatformService>();
        services.AddScoped<SettingsService>();
        services.AddScoped<OwnerFacilityService>();
        services.AddScoped<OwnerReports>();
        services.AddScoped<BootstrapService>();
        services.AddScoped<DatabaseSetup>();
        return services;
    }
}
