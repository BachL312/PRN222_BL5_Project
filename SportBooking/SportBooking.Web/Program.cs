using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Mvc;
using SportBooking.BLL;
using SportBooking.Hubs;

using SportBooking.Security;
using SportBooking.Web.Services;

var builder = WebApplication.CreateBuilder(args);
builder.Services.AddControllersWithViews(o =>
{
    o.Filters.Add(new AutoValidateAntiforgeryTokenAttribute());
    o.Filters.Add<BusinessExceptionFilter>();
    o.ModelBindingMessageProvider.SetAttemptedValueIsInvalidAccessor((_, field) => $"{field} không hợp lệ.");
}).AddRazorOptions(options =>
{
    options.AreaViewLocationFormats.Insert(0, "/Views/{2}/Shared/{0}.cshtml");
    options.AreaViewLocationFormats.Insert(0, "/Views/{2}/{1}/{0}.cshtml");
});
builder.Services.AddSportBooking(builder.Configuration.GetConnectionString("SportsBooking")
    ?? throw new InvalidOperationException("Thiếu ConnectionStrings:SportsBooking."));
builder.Services.AddSignalR();
builder.Services.AddScoped<ApplicationCookieEvents>();
builder.Services.AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme).AddCookie(o =>
{
    o.Cookie.Name = ".SportBooking.Auth";
    o.Cookie.HttpOnly = true;
    o.Cookie.SameSite = SameSiteMode.Lax;
    o.LoginPath = "/Account/Login";
    o.AccessDeniedPath = "/Account/AccessDenied";
    o.EventsType = typeof(ApplicationCookieEvents);
}
);
builder.Services.AddHostedService<BookingExpiryWorker>();
builder.Services.AddHostedService<OwnerDashboardUpdates>();
var app = builder.Build();
if (args.Contains("--schema"))
{
    Console.WriteLine(BootstrapService.ExportSchema());
    return;
}

if (args.Contains("--initialize"))
{
    using var scope = app.Services.CreateScope();
    await scope.ServiceProvider.GetRequiredService<BootstrapService>().InitializeAsync(
        builder.Configuration["Bootstrap:AdminEmail"], builder.Configuration["Bootstrap:AdminPassword"], args.Contains("--seed-demo"));
    Console.WriteLine("Đã khởi tạo dữ liệu.");
    return;
}

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Home/Error");
    app.UseHsts();
    app.UseHttpsRedirection();
}
app.UseStaticFiles();
app.UseRouting();
app.UseAuthentication();
app.UseAuthorization();
app.MapHub<OwnerDashboardHub>(OwnerDashboardHub.Path, options => options.CloseOnAuthenticationExpiration = true);
app.MapControllerRoute("areas", "{area:exists}/{controller}/{action=Index}/{id:int?}");
app.MapControllerRoute("default", "{controller=Home}/{action=Index}/{id?}");
app.MapControllerRoute("owner-facilities", "Facilities/{action=Index}/{id:int?}",
    defaults: new { area = "Owner", controller = "Facilities" });
await app.RunAsync();
