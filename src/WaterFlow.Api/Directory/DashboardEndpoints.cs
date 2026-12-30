using Microsoft.EntityFrameworkCore;
using WaterFlow.Api.Data;

namespace WaterFlow.Api.Directory;

public static class DashboardEndpoints
{
    public static void MapDashboardEndpoints(this WebApplication app)
    {
        app.MapGet("/dashboard", Get).RequireAuthorization("TenantRead");
    }

    private static async Task<IResult> Get(
        WaterFlowDbContext db,
        CurrentTenant current,
        CancellationToken cancellationToken)
    {
        if (DirectoryText.MissingTenant(current) is { } missing)
            return missing;

        var today = PacificClock.Today();
        var thisMonth = new DateOnly(today.Year, today.Month, 1);
        var staleBefore = DateTimeOffset.UtcNow.AddHours(-48);
        var installed = await CurrentMeters(db, cancellationToken);
        var meterIds = installed.Select(row => row.MeterId).ToList();
        var locationIds = installed.Select(row => row.ServiceLocationId).ToList();

        List<DashReading> readings = [];
        if (meterIds.Count > 0)
        {
            readings = await db.Readings.AsNoTracking()
                .Where(reading => meterIds.Contains(reading.MeterId) || locationIds.Contains(reading.ServiceLocationId))
                .Select(reading => new DashReading(
                    reading.MeterId,
                    reading.ServiceLocationId,
                    reading.ReadAt,
                    reading.Source,
                    reading.Status,
                    reading.ReadType))
                .ToListAsync(cancellationToken);
        }

        var receivedToday = 0;
        var lorawanToday = 0;
        var otherToday = 0;
        var notReporting = 0;
        var alerts = 0;
        var attention = new List<DashboardAttentionItem>();

        foreach (var meter in installed
            .OrderBy(row => row.LocationCode, StringComparer.OrdinalIgnoreCase))
        {
            var meterReadings = readings
                .Where(reading => reading.MeterId == meter.MeterId || reading.ServiceLocationId == meter.ServiceLocationId)
                .OrderBy(reading => reading.ReadAt)
                .ToList();
            var latest = meterReadings.LastOrDefault();
            var todayReading = meterReadings.LastOrDefault(reading => PacificClock.Date(reading.ReadAt) == today);
            var cycleReading = meterReadings.LastOrDefault(reading =>
            {
                var day = PacificClock.Date(reading.ReadAt);
                return day >= thisMonth && day < thisMonth.AddMonths(1);
            });

            if (todayReading is not null)
            {
                receivedToday++;
                if (todayReading.Source.Equals("lorawan", StringComparison.OrdinalIgnoreCase))
                    lorawanToday++;
                else
                    otherToday++;
            }

            var stale = latest is null || latest.ReadAt < staleBefore;
            if (stale)
            {
                notReporting++;
                attention.Add(Item(meter, "not_reporting", "Not reporting", latest is null
                    ? "No reading yet"
                    : $"No reading since {PacificClock.DayText(latest.ReadAt)}"));
            }

            if (cycleReading is not null && cycleReading.Status.Equals("suspect", StringComparison.OrdinalIgnoreCase))
            {
                alerts++;
                attention.Add(Item(meter, "leak", "Possible leak", "This cycle's reading is flagged"));
            }

            if (cycleReading is not null
                && (cycleReading.Status.Equals("no_access", StringComparison.OrdinalIgnoreCase)
                    || cycleReading.ReadType.Equals("no_access", StringComparison.OrdinalIgnoreCase)))
            {
                attention.Add(Item(meter, "re_read", "Re-read", "No access this cycle"));
            }
        }

        var days = new List<DashboardDayCount>();
        for (var offset = 6; offset >= 0; offset--)
        {
            var day = today.AddDays(-offset);
            var count = installed.Count(meter => readings.Any(reading =>
                (reading.MeterId == meter.MeterId || reading.ServiceLocationId == meter.ServiceLocationId)
                && PacificClock.Date(reading.ReadAt) == day));
            days.Add(new DashboardDayCount(PacificClock.DayText(day), count));
        }

        return Results.Ok(new DashboardResponse(
            PacificClock.DayText(today),
            receivedToday,
            installed.Count,
            lorawanToday,
            otherToday,
            notReporting,
            alerts,
            attention,
            days));
    }

    private static DashboardAttentionItem Item(CurrentMeter meter, string kind, string tag, string detail) =>
        new(
            meter.ServiceLocationId,
            meter.LocationCode,
            meter.StreetAddress,
            meter.AddressUnit,
            meter.City,
            meter.State,
            meter.Zip,
            kind,
            tag,
            detail);

    private static async Task<List<CurrentMeter>> CurrentMeters(WaterFlowDbContext db, CancellationToken cancellationToken)
    {
        return await (
            from installation in db.MeterInstallations.AsNoTracking()
            where installation.EndAt == null
            join location in db.ServiceLocations.AsNoTracking()
                on installation.ServiceLocationId equals location.Id
            join meter in db.Meters.AsNoTracking()
                on installation.MeterId equals meter.Id
            select new CurrentMeter(
                meter.Id,
                location.Id,
                location.LocationCode,
                location.StreetAddress,
                location.Unit,
                location.City,
                location.State,
                location.Zip)
        ).ToListAsync(cancellationToken);
    }

    private sealed record CurrentMeter(
        long MeterId,
        long ServiceLocationId,
        string LocationCode,
        string? StreetAddress,
        string? AddressUnit,
        string? City,
        string? State,
        string? Zip);

    private sealed record DashReading(
        long MeterId,
        long ServiceLocationId,
        DateTimeOffset ReadAt,
        string Source,
        string Status,
        string ReadType);
}

public sealed record DashboardResponse(
    string Today,
    int ReadingsReceivedToday,
    int InstalledMeters,
    int LorawanToday,
    int OtherToday,
    int MetersNotReporting,
    int LeakAlerts,
    IReadOnlyList<DashboardAttentionItem> Attention,
    IReadOnlyList<DashboardDayCount> Days);

public sealed record DashboardAttentionItem(
    long ServiceLocationId,
    string LocationCode,
    string? StreetAddress,
    string? Unit,
    string? City,
    string? State,
    string? Zip,
    string Kind,
    string Tag,
    string Detail);

public sealed record DashboardDayCount(string Date, int Count);
