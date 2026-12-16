using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using SportBooking.Constants;
using SportBooking.Models;

namespace SportBooking.Controllers.Owner;

[Area("Owner"), Authorize(Roles = "Owner")]
public abstract class OwnerController(AppDbContext db) : SportBooking.Controllers.AppController
{
    protected AppDbContext Db { get; } = db;

    protected int OwnerId => Actor;

    protected IQueryable<Facility> OwnedFacilities
    {
        get
        {
            var ownerId = OwnerId;
            return Db.Facilities.Where(facility => facility.OwnerId == ownerId);
        }
    }

    protected Task<Facility?> FindOwnedFacilityAsync(int facilityId, CancellationToken cancellationToken) =>
        OwnedFacilities.AsNoTracking()
            .SingleOrDefaultAsync(facility => facility.FacilityId == facilityId, cancellationToken);

    protected IQueryable<Court> OwnedCourts(int facilityId) =>
        OwnedFacilities.Where(facility => facility.FacilityId == facilityId)
            .SelectMany(facility => facility.Courts);

    protected Task<bool> HasSellableCourtAsync(
        int facilityId, CancellationToken cancellationToken, int? excludingCourtId = null) =>
        OwnedCourts(facilityId).AnyAsync(court => court.CourtId != excludingCourtId &&
            court.Status == CourtStatus.Active && court.BasePrice > 0, cancellationToken);

    protected void RecordAudit(
        int facilityId, string action, string entityName, int entityId, string? oldValues, string? newValues) =>
        Db.AuditLogs.Add(new AuditLog
        {
            UserId = OwnerId,
            FacilityId = facilityId,
            Action = action,
            EntityName = entityName,
            EntityId = entityId.ToString(CultureInfo.InvariantCulture),
            OldValues = oldValues,
            NewValues = newValues
        });

    protected static bool IsConcurrentWrite(Exception exception) =>
        exception is DbUpdateConcurrencyException || GetSqlErrorNumber(exception) == 1205;

    protected static int? GetSqlErrorNumber(Exception exception)
    {
        for (Exception? cause = exception; cause is not null; cause = cause.InnerException)
        {
            if (cause is SqlException sqlException)
            {
                return sqlException.Number;
            }
        }

        return null;
    }

    protected static string FormVersion(string snapshot) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(snapshot)));

    protected async Task<bool> CanStoreCodeAsync(string code, CancellationToken cancellationToken)
    {
        // Court, employee and service codes use the database collation and varchar(20).
        var storedCode = await Db.Database.SqlQuery<string>(
                $"SELECT CONVERT(nvarchar(20), CONVERT(varchar(20), {code})) AS [Value]")
            .SingleAsync(cancellationToken);
        return storedCode == code;
    }
}
