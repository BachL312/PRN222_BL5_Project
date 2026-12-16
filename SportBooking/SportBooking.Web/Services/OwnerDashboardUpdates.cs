using Microsoft.AspNetCore.SignalR;
using SportBooking.BLL.Owner;
using SportBooking.Hubs;

namespace SportBooking.Web.Services;

public sealed class OwnerDashboardUpdates(
    IServiceScopeFactory scopeFactory,
    IHubContext<OwnerDashboardHub, IOwnerDashboardClient> hub,
    ILogger<OwnerDashboardUpdates> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromSeconds(5));
        var publishedBefore = new byte[8];

        do
        {
            try
            {
                await using var scope = scopeFactory.CreateAsyncScope();
                var reports = scope.ServiceProvider.GetRequiredService<OwnerReports>();
                var changes = await reports.ReadDashboardChangesAsync(publishedBefore, stoppingToken);
                if (changes is null)
                {
                    continue;
                }

                foreach (var recipient in changes.Recipients)
                {
                    await hub.Clients.Group(OwnerDashboardHub.GroupName(recipient.OwnerId, recipient.FacilityId))
                        .DashboardChanged();
                }
                publishedBefore = changes.CommittedBefore;
            }
            catch (Exception exception) when (!stoppingToken.IsCancellationRequested)
            {
                logger.LogWarning(exception, "Could not send owner dashboard updates.");
            }
        }
        while (await timer.WaitForNextTickAsync(stoppingToken));
    }
}
