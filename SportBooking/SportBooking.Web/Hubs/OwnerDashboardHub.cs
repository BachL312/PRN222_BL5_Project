using System.Globalization;
using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.SignalR;
using SportBooking.BLL;

namespace SportBooking.Hubs;

public interface IOwnerDashboardClient
{
    Task DashboardChanged();
}

[Authorize(Roles = "Owner")]
public sealed class OwnerDashboardHub(OwnerFacilityService facilities) : Hub<IOwnerDashboardClient>
{
    public const string Path = "/hubs/owner-dashboard";

    public async Task WatchFacility(int facilityId)
    {
        var ownerClaim = Context.User?.FindFirstValue(ClaimTypes.NameIdentifier);
        if (!int.TryParse(ownerClaim, CultureInfo.InvariantCulture, out var ownerId) ||
            !await facilities.OwnsAsync(ownerId, facilityId, Context.ConnectionAborted))
        {
            throw new HubException("Không có quyền theo dõi cơ sở này.");
        }

        await Groups.AddToGroupAsync(Context.ConnectionId, GroupName(ownerId, facilityId), Context.ConnectionAborted);
    }

    internal static string GroupName(int ownerId, int facilityId) =>
        FormattableString.Invariant($"owner:{ownerId}:facility:{facilityId}");
}
