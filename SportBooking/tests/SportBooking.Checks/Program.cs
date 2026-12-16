using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using SportBooking.BLL;
using SportBooking.Models;
using BookingService = SportBooking.BLL.BookingService;
using SportBooking.Constants;
using SportBooking.BLL.Owner;

var count = 0;
void Check(bool condition, string name)
{
    if (!condition)
    {
        throw new InvalidOperationException("FAIL: " + name);
    }

    Console.WriteLine("PASS: " + name);
    count++;
}
async Task Reject(Func<Task> action, string name)
{
    try
    {
        await action();
    }
    catch (BusinessException)
    {
        Check(true, name);
        return;
    }
    throw new InvalidOperationException("FAIL: " + name + " was accepted");
}

var day = VietnamTime.Now.Date.AddDays(2);
var date = DateOnly.FromDateTime(day);
var court = new Court
{
    CourtId = 1,
    BasePrice = 100000,
    CourtPricingRules = [
    new() { PricingRuleId = 1, RuleType = "Weekly", DayOfWeek = (byte)day.DayOfWeek, StartTime = new(8, 0), EndTime = new(10, 0), PricePerHour = 120000, EffectiveFrom = date, IsActive = true },
    new() { PricingRuleId = 2, RuleType = "SpecialDate", SpecialDate = date, StartTime = new(9, 0), EndTime = new(10, 0), PricePerHour = 180000, EffectiveFrom = date, IsActive = true }
]
};
var lines = PricingEngine.Calculate(court, VietnamTime.Utc(day.AddHours(7.5)), VietnamTime.Utc(day.AddHours(10.5)));
Check(lines.Count == 4 && lines.Sum(x => x.Amount) == 400000, "Pricing splits base / weekly / special / base");
court.CourtPricingRules.Add(new() { RuleType = "Weekly", DayOfWeek = (byte)day.DayOfWeek, StartTime = new(8, 0), EndTime = new(9, 0), PricePerHour = 1, EffectiveFrom = date, IsActive = true });
await Reject(() =>
{
    PricingEngine.Calculate(court, VietnamTime.Utc(day.AddHours(8)), VietnamTime.Utc(day.AddHours(9)));
    return Task.CompletedTask;
}
, "Reject overlapping equal-priority prices");

var nightRule = new CourtPricingRule
{
    PricingRuleId = 3, RuleType = PricingRuleType.Weekly, DayOfWeek = PricingRuleType.AllDays,
    StartTime = new(22, 0), EndTime = new(2, 0), EffectiveFrom = date, EffectiveTo = date,
    PricePerHour = 160000, IsActive = true
};
var morningRule = new CourtPricingRule
{
    PricingRuleId = 4, RuleType = PricingRuleType.Weekly, DayOfWeek = (byte)date.AddDays(1).DayOfWeek,
    StartTime = new(1, 0), EndTime = new(3, 0), EffectiveFrom = date.AddDays(1), PricePerHour = 120000, IsActive = true
};
Check(CourtPricing.Overlaps(nightRule, morningRule) && CourtPricing.Overlaps(morningRule, nightRule),
    "All-week prices conflict with next-day rules on the last effective night");
morningRule.StartTime = new(2, 0);
Check(!CourtPricing.Overlaps(nightRule, morningRule), "Allow adjacent overnight prices");
morningRule.StartTime = new(1, 0);
morningRule.EffectiveFrom = date.AddDays(2);
Check(!CourtPricing.Overlaps(nightRule, morningRule), "Ignore weekly overlaps outside effective dates");
morningRule.RuleType = PricingRuleType.SpecialDate;
morningRule.SpecialDate = date.AddDays(1);
morningRule.DayOfWeek = null;
morningRule.EffectiveFrom = date.AddDays(1);
court.CourtPricingRules = [nightRule, morningRule];
lines = PricingEngine.Calculate(court, VietnamTime.Utc(day.AddHours(23.5)), VietnamTime.Utc(day.AddHours(27.5)));
Check(lines.Select(line => line.PricingRuleId).SequenceEqual(new int?[] { 3, 4, 4, null }) &&
    lines.Sum(line => line.Amount) == 530000, "Price across midnight with next-day special priority and base rate");
var nightHours = new OperatingHours(new(21, 0), new(4, 0));
var daily = CourtPricing.GetDailyRates(date.AddDays(1), nightHours, court.BasePrice, [nightRule, morningRule]);
Check(daily.Count == 4 && daily[0].PricingRuleId == 3 && daily[0].Start == day.AddDays(1) &&
    daily[1].PricingRuleId == 4 && daily[^1].Start == day.AddHours(45),
    "Owner price preview includes the previous night and merges adjacent periods");
Check(nightHours.Contains(day.AddHours(23), day.AddHours(28)) &&
    nightHours.Contains(day.AddHours(25), day.AddHours(28)) &&
    !nightHours.Contains(day.AddHours(25), day.AddHours(46)),
    "Opening hours cover the night and early morning but exclude the daytime gap");
var allDayHours = new OperatingHours(new(6, 0), new(6, 0));
Check(allDayHours.Contains(day.AddHours(23), day.AddHours(47)) &&
    allDayHours.DailyWindows().Single() == (0L, TimeSpan.TicksPerDay),
    "Matching operating hours provide continuous availability across the configured time");
nightRule.RuleType = PricingRuleType.SpecialDate;
nightRule.SpecialDate = date;
nightRule.DayOfWeek = null;
Check(CourtPricing.Overlaps(nightRule, morningRule), "Reject overlapping special prices on consecutive dates");

var policy = new FacilityPolicy { FreeCancelHours = 24, PartialCancelHours = 6, PartialRefundPercent = 50 };
var now = DateTime.UtcNow;
Check(PricingEngine.RefundPercent(policy, now.AddHours(24), now, false) == 100 && PricingEngine.RefundPercent(policy, now.AddHours(6), now, false) == 50 && PricingEngine.RefundPercent(policy, now.AddHours(5), now, false) == 0, "Cancellation thresholds at 6 / 24 hours");
Check(PricingEngine.RefundPercent(policy, now.AddHours(1), now, true) == 100, "Facility cancellation refunds 100 percent");
if (!args.Contains("--integration"))
{
    Console.WriteLine($"{count} checks passed. Use --integration for isolated SQL Server tests.");
    return;
}

var databaseName = "SportBooking_Checks_" + Guid.NewGuid().ToString("N")[..12];
var connection = $"Server=.\\SQLEXPRESS;Database={databaseName};Trusted_Connection=True;TrustServerCertificate=True;Encrypt=False";
var services = new ServiceCollection();
services.AddLogging();
services.AddSportBooking(connection);
await using var provider = services.BuildServiceProvider();
async Task<T> Run<TService, T>(Func<TService, Task<T>> action) where TService : notnull
{
    using var scope = provider.CreateScope();
    return await action(scope.ServiceProvider.GetRequiredService<TService>());
}
async Task Do<TService>(Func<TService, Task> action) where TService : notnull
{
    using var scope = provider.CreateScope();
    await action(scope.ServiceProvider.GetRequiredService<TService>());
}

try
{
    await Do<BootstrapService>(s => s.InitializeAsync("admin@checks.local", "CheckAdmin!2026", true));
    Check(await Run<AppDbContext, int>(db => db.Database.SqlQueryRaw<int>("SELECT COUNT(*) AS Value FROM sys.check_constraints").SingleAsync()) >= 30,
        "Integration database retains CHECK constraints from supplied SQL");
    var customer = await Run<AccountService, AccountInfo>(s => s.LoginAsync("customer@demo.local", "DemoCustomer!2026"));
    var owner = await Run<AccountService, AccountInfo>(s => s.LoginAsync("owner@demo.local", "DemoOwner!2026"));
    var staff = await Run<AccountService, AccountInfo>(s => s.LoginAsync("staff@demo.local", "DemoStaff!2026"));
    var admin = await Run<AccountService, AccountInfo>(s => s.LoginAsync("admin@checks.local", "CheckAdmin!2026"));
    var courtId = await Run<AppDbContext, int>(db => db.Courts.Select(c => c.CourtId).FirstAsync());
    var facilityId = await Run<AppDbContext, int>(db => db.Courts.Where(c => c.CourtId == courtId).Select(c => c.FacilityId).SingleAsync());
    var input = new BookingInput { CourtId = courtId, Start = day.AddHours(8), End = day.AddHours(9) };
    var id = await Run<BookingService, long>(s => s.CreateAsync(customer.UserId, input, false));
    var detail = await Run<BookingService, BookingDetails>(s => s.DetailsAsync(customer.UserId, id));
    Check(detail.Booking.Status == "PendingDeposit" && detail.Booking.DepositRequired == 30000, "Create booking and snapshot 30 percent deposit");
    await Reject(() => Run<BookingService, long>(s => s.CreateAsync(customer.UserId, input, false)), "Reject overlapping booking");
    await Reject(() => Run<BookingService, BookingDetails>(s => s.DetailsAsync(admin.UserId, id)), "Prevent unrelated account accessing booking");
    var deposit = new PaymentInput { BookingId = id, Amount = 30000, Method = "BankTransfer", Reference = "DEPOSIT01" };
    await Do<BookingService>(s => s.SubmitDepositAsync(customer.UserId, deposit));
    detail = await Run<BookingService, BookingDetails>(s => s.DetailsAsync(customer.UserId, id));
    var paymentId = detail.Booking.Payments.Single().PaymentId;
    await Do<BookingService>(s => s.VerifyDepositAsync(staff.UserId, id, paymentId, true));
    await Reject(() => Do<BookingService>(s => s.VerifyDepositAsync(staff.UserId, id, paymentId, true)), "Reject repeated deposit confirmation");
    var newCourt = await Run<AppDbContext, int>(async db =>
{
    var c = new Court { FacilityId = facilityId, CategoryId = await db.SportCategories.Select(x => x.CategoryId).FirstAsync(), CourtCode = "TEST02", CourtName = "Test court 2", BasePrice = 120000, IsIndoor = true, Status = "Active", CreatedAt = DateTime.UtcNow };
    db.Courts.Add(c);
    await db.SaveChangesAsync();
    return c.CourtId;
}
);
    await Do<BookingService>(s => s.RescheduleAsync(customer.UserId, id, new BookingInput { CourtId = newCourt, Start = day.AddHours(8), End = day.AddHours(9) }, false));
    detail = await Run<BookingService, BookingDetails>(s => s.DetailsAsync(customer.UserId, id));
    Check(detail.Booking.CourtId == newCourt && detail.Booking.CourtAmount == 120000 && detail.Booking.BookingPriceDetails.Single().CourtId == newCourt, "Reschedule across composite court keys atomically");
    await Do<AppDbContext>(async db =>
    {
        var courtWithHours = await db.Courts.SingleAsync(c => c.CourtId == newCourt);
        courtWithHours.OpeningTime = new(22, 0);
        courtWithHours.ClosingTime = new(4, 0);
        db.CourtPricingRules.Add(new CourtPricingRule
        {
            CourtId = newCourt, RuleName = "Overnight", RuleType = PricingRuleType.Weekly, DayOfWeek = PricingRuleType.AllDays,
            StartTime = new(22, 0), EndTime = new(2, 0), EffectiveFrom = date, EffectiveTo = date,
            PricePerHour = 150000, IsActive = true
        });
        await db.SaveChangesAsync();
    });
    await Do<SportBooking.DAL.DatabaseSetup>(setup => setup.InitializeAsync());
    var nightStart = day.AddHours(23);
    var nightEnd = day.AddHours(25);
    var matches = await Run<CatalogService, SearchPage>(s => s.SearchAsync(new SearchInput
        { FacilityId = facilityId, Start = nightStart, End = nightEnd }));
    Check(matches.Courts.Select(c => c.CourtId).SequenceEqual([newCourt]), "Search uses court-specific overnight hours");
    var nightInput = new BookingInput { CourtId = newCourt, Start = nightStart, End = nightEnd };
    var nightId = await Run<BookingService, long>(s => s.CreateAsync(customer.UserId, nightInput, false));
    var nightBooking = await Run<BookingService, BookingDetails>(s => s.DetailsAsync(customer.UserId, nightId));
    Check(nightBooking.Booking.CourtAmount == 300000 && nightBooking.Booking.BookingPriceDetails.Single().DurationMinutes == 120,
        "Persist a cross-midnight booking at the all-week rate");
    await Reject(() => Run<BookingService, BookingQuote>(s => s.QuoteAsync(new BookingInput
        { CourtId = newCourt, Start = day.AddHours(24), End = day.AddHours(26) })), "Reject overnight booking overlap after midnight");
    await Reject(() => Run<BookingService, BookingQuote>(s => s.QuoteAsync(new BookingInput
        { CourtId = courtId, Start = nightStart, End = nightEnd })), "Other courts still inherit daytime hours");
    await Do<AppDbContext>(db => db.Bookings.Where(b => b.BookingId == nightId).ExecuteUpdateAsync(u => u
        .SetProperty(b => b.Status, "CheckedIn").SetProperty(b => b.ActualCheckIn, VietnamTime.Utc(nightStart))
        .SetProperty(b => b.HoldExpiresAt, (DateTime?)null)));
    await Do<BookingService>(s => s.ExtendAsync(staff.UserId, nightId, day.AddHours(26.5)));
    nightBooking = await Run<BookingService, BookingDetails>(s => s.DetailsAsync(customer.UserId, nightId));
    Check(nightBooking.Booking.ExtensionAmount == 210000, "Extend after midnight at the overnight and base rates");
    var nightUsage = await Run<OwnerReports, UsageReport>(s => s.GetUsageAsync(
        new ReportScope(owner.UserId, facilityId, newCourt, new ReportPeriod(date, date.AddDays(1))),
        VietnamTime.Utc(day.AddHours(26.5)), CancellationToken.None));
    Check(nightUsage.AvailableMinutes == 720 && nightUsage.UsedMinutes == 210 && nightUsage.PeakHours.Any(h => h.Hour == 0),
        "Usage report counts court-specific overnight availability and early-morning usage");
    await Do<AppDbContext>(async db =>
    {
        var facility = await db.Facilities.SingleAsync(f => f.FacilityId == facilityId);
        facility.ClosingTime = facility.OpeningTime;
        await db.SaveChangesAsync();
    });
    var allDayStart = day.AddDays(3).AddHours(5);
    var allDayInput = new BookingInput { CourtId = courtId, Start = allDayStart, End = allDayStart.AddDays(1) };
    await Reject(() => Run<BookingService, BookingQuote>(s => s.QuoteAsync(allDayInput)),
        "Opening 24/24 retains the maximum booking duration");
    matches = await Run<CatalogService, SearchPage>(s => s.SearchAsync(new SearchInput
        { FacilityId = facilityId, Start = allDayInput.Start, End = allDayInput.End }));
    Check(matches.Courts.Select(c => c.CourtId).SequenceEqual([courtId]),
        "Search finds a 24-hour opening period without overriding the other court's hours");
    await Do<AppDbContext>(async db =>
    {
        var p = await db.FacilityPolicies.SingleAsync(p => p.FacilityId == facilityId);
        p.MaxBookingMinutes = 1440;
        var courtWithHours = await db.Courts.SingleAsync(c => c.CourtId == newCourt);
        courtWithHours.ClosingTime = courtWithHours.OpeningTime;
        await db.SaveChangesAsync();
    });
    var allDayId = await Run<BookingService, long>(s => s.CreateAsync(customer.UserId, allDayInput, false));
    var allDayBooking = await Run<BookingService, BookingDetails>(s => s.DetailsAsync(customer.UserId, allDayId));
    Check(allDayBooking.Booking.BookingPriceDetails.Sum(p => p.DurationMinutes) == 1440,
        "Persist a 24-hour booking when the policy allows it");
    await Run<BookingService, BookingQuote>(s => s.QuoteAsync(new BookingInput
        { CourtId = newCourt, Start = allDayStart, End = allDayStart.AddHours(2) }));
    var reportDate = DateOnly.FromDateTime(allDayStart);
    var allDayUsage = await Run<OwnerReports, UsageReport>(s => s.GetUsageAsync(
        new ReportScope(owner.UserId, facilityId, newCourt, new ReportPeriod(reportDate, reportDate)),
        DateTime.UtcNow, CancellationToken.None));
    Check(allDayUsage.AvailableMinutes == 1440, "Report counts a full day for a court's own 24-hour schedule");
    await Do<BookingService>(s => s.CancelAsync(customer.UserId, id, "Khách đổi kế hoạch", false));
    await Do<BookingService>(s => s.RefundAsync(owner.UserId, new PaymentInput { BookingId = id, RelatedPaymentId = paymentId, Amount = 30000, Method = "BankTransfer", Reference = "REFUND01" }));
    await Reject(() => Do<BookingService>(s => s.RefundAsync(owner.UserId, new PaymentInput { BookingId = id, RelatedPaymentId = paymentId, Amount = 1, Method = "Cash", Reference = "REFUND02" })), "Reject over-refund against original receipt");
    var walkId = await Run<BookingService, long>(s => s.CreateAsync(owner.UserId, new BookingInput { CourtId = courtId, Start = day.AddHours(10), End = day.AddHours(11), CustomerName = "Khách tại quầy", CustomerPhone = "0901234567" }, true));
    detail = await Run<BookingService, BookingDetails>(s => s.DetailsAsync(owner.UserId, walkId));
    Check(detail.Booking.CustomerId == null && detail.Booking.CustomerName == "Khách tại quầy", "Walk-in booking without customer account");
    await Reject(() => Do<BookingService>(s => s.OperateAsync(customer.UserId, walkId, "CheckIn")), "Customer cannot operate a facility booking");
    await Reject(() => Run<BookingService, long>(s => s.CreateAsync(customer.UserId, new BookingInput { CourtId = courtId, Start = day.AddHours(14).AddMinutes(15), End = day.AddHours(15).AddMinutes(15) }, false)), "Reject booking outside slot increments");
    await Do<AppDbContext>(async db =>
{
    db.CourtMaintenanceSchedules.Add(new CourtMaintenanceSchedule { CourtId = courtId, StartDateTime = VietnamTime.Utc(day.AddHours(14)), EndDateTime = VietnamTime.Utc(day.AddHours(15)), Status = "Scheduled", CreatedBy = owner.UserId, CreatedAt = DateTime.UtcNow, Reason = "Maintenance test" });
    await db.SaveChangesAsync();
}
);
    await Reject(() => Run<BookingService, long>(s => s.CreateAsync(customer.UserId, new BookingInput { CourtId = courtId, Start = day.AddHours(14), End = day.AddHours(15) }, false)), "Reject booking during maintenance");
    await Do<AppDbContext>(db => db.FacilityStaffs.Where(s => s.UserId == staff.UserId).ExecuteUpdateAsync(u => u.SetProperty(s => s.Status, "Suspended")));
    await Reject(() => Do<BookingService>(s => s.CollectAsync(staff.UserId, new PaymentInput { BookingId = walkId, Amount = 30000, Method = "Cash", Reference = "STAFF_BLOCKED" })), "Inactive staff assignment cannot collect");
    await Do<AppDbContext>(db => db.FacilityStaffs.Where(s => s.UserId == staff.UserId).ExecuteUpdateAsync(u => u.SetProperty(s => s.Status, "Active")));
    await Do<BookingService>(s => s.CollectAsync(staff.UserId, new PaymentInput { BookingId = walkId, Amount = 30000, Method = "Cash", Reference = "CASH01" }));
    // Move a confirmed test booking into the check-in window without changing real clock.
    await Do<AppDbContext>(db => db.Bookings.Where(b => b.BookingId == walkId).ExecuteUpdateAsync(u => u.SetProperty(b => b.StartDateTime, DateTime.UtcNow.AddMinutes(-1)).SetProperty(b => b.EndDateTime, DateTime.UtcNow.AddMinutes(59))));
    await Do<BookingService>(s => s.OperateAsync(staff.UserId, walkId, "CheckIn"));
    var serviceId = await Run<AppDbContext, int>(db => db.Services.Select(s => s.ServiceId).FirstAsync());
    await Do<BookingService>(s => s.SetServiceAsync(staff.UserId, walkId, serviceId, 2, null));
    await Do<BookingService>(s => s.OperateAsync(staff.UserId, walkId, "CheckOut"));
    await Reject(() => Do<BookingService>(s => s.CollectAsync(staff.UserId, new PaymentInput { BookingId = walkId, Amount = 90001, Method = "Cash", Reference = "OVER01" })), "Reject overcollection");
    await Do<BookingService>(s => s.CollectAsync(staff.UserId, new PaymentInput { BookingId = walkId, Amount = 90000, Method = "Cash", Reference = "CASH02" }));
    detail = await Run<BookingService, BookingDetails>(s => s.DetailsAsync(owner.UserId, walkId));
    Check(detail.Booking.Status == "Completed" && detail.Balance == 0 && detail.Booking.ServiceAmount == 20000, "Check-in, services, checkout and settle invoice");
    var expireId = await Run<BookingService, long>(s => s.CreateAsync(customer.UserId, new BookingInput { CourtId = courtId, Start = day.AddHours(12), End = day.AddHours(13) }, false));
    await Do<AppDbContext>(db => db.Bookings.Where(b => b.BookingId == expireId).ExecuteUpdateAsync(s => s.SetProperty(b => b.HoldExpiresAt, DateTime.UtcNow.AddMinutes(-1))));
    await Do<BookingService>(s => s.ExpireAsync());
    detail = await Run<BookingService, BookingDetails>(s => s.DetailsAsync(customer.UserId, expireId));
    Check(detail.Booking.Status == "Expired", "Expire unpaid holds");
    var raceInput = new BookingInput { CourtId = courtId, Start = day.AddHours(16), End = day.AddHours(17) };
    async Task<bool> TryRace()
    {
        try
        {
            await Run<BookingService, long>(s => s.CreateAsync(customer.UserId, raceInput, false));
            return true;
        }
        catch (BusinessException)
        {
            return false;
        }
        catch (Microsoft.Data.SqlClient.SqlException ex) when (ex.Number == 1205)
        {
            return false;
        }
        catch (DbUpdateException ex) when (ex.InnerException is Microsoft.Data.SqlClient.SqlException { Number: 1205 })
        {
            return false;
        }
    }

    var racers = await Task.WhenAll(TryRace(), TryRace());
    Check(racers.Count(x => x) == 1, "Concurrent identical bookings allow exactly one winner");
    var extensionId = await Run<BookingService, long>(s => s.CreateAsync(owner.UserId, new BookingInput { CourtId = courtId, Start = day.AddHours(18), End = day.AddHours(19), CustomerName = "Extension test", CustomerPhone = "0901234567" }, true));
    await Do<BookingService>(s => s.CollectAsync(owner.UserId, new PaymentInput { BookingId = extensionId, Amount = 30000, Method = "Cash", Reference = "EXT_DEP" }));
    await Do<AppDbContext>(db => db.Bookings.Where(b => b.BookingId == extensionId).ExecuteUpdateAsync(s => s.SetProperty(b => b.Status, "CheckedIn").SetProperty(b => b.ActualCheckIn, DateTime.UtcNow)));
    await Do<BookingService>(s => s.ExtendAsync(staff.UserId, extensionId, day.AddHours(19.5)));
    detail = await Run<BookingService, BookingDetails>(s => s.DetailsAsync(owner.UserId, extensionId));
    Check(detail.Booking.ExtensionAmount == 50000 && detail.Booking.BookingPriceDetails.Any(p => p.PriceType == "Extension"), "Extend with an additional priced segment");
    await Run<BookingService, long>(s => s.CreateAsync(customer.UserId, new BookingInput { CourtId = courtId, Start = day.AddHours(19.5), End = day.AddHours(20.5) }, false));
    await Reject(() => Do<BookingService>(s => s.ExtendAsync(staff.UserId, extensionId, day.AddHours(20))), "Reject extension overlapping next booking");
    var noShowId = await Run<BookingService, long>(s => s.CreateAsync(owner.UserId, new BookingInput { CourtId = courtId, Start = day.AddHours(17), End = day.AddHours(18), CustomerName = "NoShow test", CustomerPhone = "0901234567" }, true));
    await Do<BookingService>(s => s.CollectAsync(owner.UserId, new PaymentInput { BookingId = noShowId, Amount = 30000, Method = "Cash", Reference = "NS_DEP" }));
    await Reject(() => Do<BookingService>(s => s.OperateAsync(owner.UserId, noShowId, "NoShow")), "NoShow cannot be marked before grace period");
    await Do<AppDbContext>(db => db.Bookings.Where(b => b.BookingId == noShowId).ExecuteUpdateAsync(s => s.SetProperty(b => b.StartDateTime, DateTime.UtcNow.AddMinutes(-31)).SetProperty(b => b.EndDateTime, DateTime.UtcNow.AddMinutes(29))));
    await Do<BookingService>(s => s.OperateAsync(staff.UserId, noShowId, "NoShow"));
    Check((await Run<BookingService, BookingDetails>(s => s.DetailsAsync(owner.UserId, noShowId))).Booking.Status == "NoShow", "Mark NoShow after grace period");
    var applicationId = await Run<PlatformService, int>(s => s.SubmitApplicationAsync(customer.UserId, new ApplicationInput { FacilityName = "Cơ sở kiểm thử", Address = "1 Test", Province = "Test", Ward = "Test", ContactEmail = "test@example.com", ContactPhone = "0901234567" }, null));
    await Do<PlatformService>(s => s.ReviewAsync(admin.UserId, applicationId, true, null));
    var promoted = await Run<AccountService, AccountInfo?>(s => s.FindAsync(customer.UserId));
    Check(promoted is not null && promoted.Roles.Contains("Owner") && await Run<AppDbContext, bool>(db => db.Facilities.AnyAsync(f => f.ApplicationId == applicationId && f.FacilityPolicy != null)), "Approve application, grant Owner, create facility and policy");
    await Do<PlatformService>(s => s.CreateComplaintAsync(customer.UserId, new ComplaintInput { FacilityId = facilityId, BookingId = id, Title = "Kiểm thử", Description = "Nội dung" }));
    var complaintId = await Run<AppDbContext, long>(db => db.Complaints.Select(c => c.ComplaintId).FirstAsync());
    await Do<PlatformService>(s => s.ResolveAsync(admin.UserId, complaintId, "Đã xử lý"));
    Check(await Run<AppDbContext, bool>(db => db.Complaints.AnyAsync(c => c.ComplaintId == complaintId && c.Status == "Resolved")), "Resolve customer complaint");
    await Do<SettingsService>(s => s.SaveAsync(admin.UserId, new WebsiteSettingsInput { SiteName = "Test", SupportEmail = "help@test.local", Announcement = "Thông báo" }));
    Check((await Run<SettingsService, WebsiteSettingsInput>(s => s.GetAsync(admin.UserId))).SiteName == "Test", "Persist website settings");
    var rejectId = await Run<BookingService, long>(s => s.CreateAsync(customer.UserId, new BookingInput { CourtId = courtId, Start = day.AddHours(6), End = day.AddHours(7) }, false));
    await Do<BookingService>(s => s.SubmitDepositAsync(customer.UserId, new PaymentInput { BookingId = rejectId, Amount = 30000, Method = "BankTransfer", Reference = "REJECT_DEP" }));
    var rejectDetail = await Run<BookingService, BookingDetails>(s => s.DetailsAsync(customer.UserId, rejectId));
    await Do<BookingService>(s => s.VerifyDepositAsync(owner.UserId, rejectId, rejectDetail.Booking.Payments.Single().PaymentId, false));
    rejectDetail = await Run<BookingService, BookingDetails>(s => s.DetailsAsync(customer.UserId, rejectId));
    Check(rejectDetail.Booking.Status == "PendingDeposit" && rejectDetail.Booking.Payments.Single().Status == "Rejected" && rejectDetail.Booking.Payments.Single().ConfirmedBy == null,
        "Rejected deposit keeps confirmation fields null per supplied constraint");
    await Do<AppDbContext>(db => db.FacilityPolicies.Where(p => p.FacilityId == facilityId).ExecuteUpdateAsync(s => s.SetProperty(p => p.HoldMinutes, 10000)));
    var cappedId = await Run<BookingService, long>(s => s.CreateAsync(customer.UserId, new BookingInput { CourtId = courtId, Start = day.AddHours(7), End = day.AddHours(8) }, false));
    var capped = await Run<BookingService, BookingDetails>(s => s.DetailsAsync(customer.UserId, cappedId));
    Check(capped.Booking.HoldExpiresAt == capped.Booking.StartDateTime, "Hold deadline cannot exceed booking start per supplied constraint");
    await Do<PlatformService>(s => s.SetUserStatusAsync(admin.UserId, customer.UserId, false));
    await Reject(() => Run<AccountService, AccountInfo>(s => s.LoginAsync("customer@demo.local", "DemoCustomer!2026")), "Blocked account cannot log in");
    Console.WriteLine($"{count} checks passed against isolated SQL Server database.");
}
finally
{
    // Delete only the uniquely named database created by this invocation.
    using var scope = provider.CreateScope();
    var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
    if (db.Database.GetDbConnection().Database == databaseName && databaseName.StartsWith("SportBooking_Checks_"))
    {
        await db.Database.EnsureDeletedAsync();
    }
}
