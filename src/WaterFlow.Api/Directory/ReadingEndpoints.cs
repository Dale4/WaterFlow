using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using WaterFlow.Api.Auth;
using WaterFlow.Api.Data;
using WaterFlow.Api.Readings;

namespace WaterFlow.Api.Directory;

public static class ReadingEndpoints
{
    public static void MapReadingEndpoints(this WebApplication app)
    {
        app.MapGet("/route-walk", Walk).RequireAuthorization("TenantRead");
        app.MapGet("/readings", ListHistory).RequireAuthorization("TenantRead");
        app.MapGet("/service-locations/{id:long}/readings", History).RequireAuthorization("TenantRead");
        app.MapPost("/readings", Create).RequireAuthorization("CanWrite");
    }

    private static async Task<IResult> Walk(
        string? route,
        WaterFlowDbContext db,
        CurrentTenant current,
        CancellationToken cancellationToken)
    {
        if (DirectoryText.MissingTenant(current) is { } missing)
            return missing;

        var today = PacificClock.Today();
        var todayAt = PacificClock.MidnightUtc(today);
        var installed = await CurrentMeters(db, cancellationToken);
        var routeKeys = installed
            .Select(row => RouteKey(row.LocationRoute))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .OrderBy(key => key.Length == 0)
            .ThenBy(key => key, StringComparer.OrdinalIgnoreCase)
            .ToList();
        var selected = route is null ? routeKeys.FirstOrDefault() ?? "" : route.Trim();
        var stops = installed
            .Where(row => string.Equals(RouteKey(row.LocationRoute), selected, StringComparison.OrdinalIgnoreCase))
            .OrderBy(row => row.ReadSequence is null)
            .ThenBy(row => row.ReadSequence)
            .ThenBy(row => row.LocationCode, StringComparer.OrdinalIgnoreCase)
            .ToList();

        var meterIds = stops.Select(stop => stop.MeterId).ToList();
        var locationIds = stops.Select(stop => stop.ServiceLocationId).ToList();
        List<StoredReading> readings = [];
        if (meterIds.Count > 0)
        {
            readings = await db.Readings.AsNoTracking()
                .Where(reading => meterIds.Contains(reading.MeterId) || locationIds.Contains(reading.ServiceLocationId))
                .Select(reading => new StoredReading(
                    reading.Id,
                    reading.MeterId,
                    reading.ServiceLocationId,
                    reading.ReadAt,
                    reading.RegisterValue,
                    reading.Unit,
                    reading.ReadType,
                    reading.Status,
                    reading.Source,
                    reading.ReaderNote))
                .ToListAsync(cancellationToken);
        }

        var payload = stops.Select(stop =>
        {
            var prior = readings
                .Where(reading => reading.MeterId == stop.MeterId && reading.ReadAt < todayAt)
                .OrderBy(reading => reading.ReadAt)
                .ToList();
            var baseline = Baseline(stop, prior, todayAt);
            var entered = readings
                .Where(reading => reading.ServiceLocationId == stop.ServiceLocationId && reading.ReadAt == todayAt)
                .OrderByDescending(reading => reading.Id)
                .FirstOrDefault();
            return new RouteStop(
                stop.ServiceLocationId,
                stop.LocationCode,
                stop.StreetAddress,
                stop.AddressUnit,
                stop.City,
                stop.State,
                stop.Zip,
                stop.ReadSequence,
                stop.MeterId,
                stop.SerialNo,
                stop.Unit,
                stop.RegisterDigits,
                baseline.LastRegister,
                baseline.LastReadAt,
                baseline.LastKind,
                baseline.RecentHigh,
                entered is null ? null : new TodayReading(entered.Id, entered.RegisterValue, entered.Status));
        }).ToList();

        return Results.Ok(new RouteWalkResponse(PacificClock.DayText(today), selected, routeKeys, payload));
    }

    private static async Task<IResult> ListHistory(
        string? q,
        WaterFlowDbContext db,
        CurrentTenant current,
        CancellationToken cancellationToken)
    {
        if (DirectoryText.MissingTenant(current) is { } missing)
            return missing;

        var startAt = PacificClock.MidnightUtc(PacificClock.Today().AddMonths(-3));
        var term = q?.Trim().ToLower() ?? "";
        var readings = db.Readings.AsNoTracking();
        // The SQLite test provider cannot translate a DateTimeOffset comparison, so that host still applies the cutoff below.
        if (db.Database.ProviderName != "Microsoft.EntityFrameworkCore.Sqlite")
            readings = readings.Where(reading => reading.ReadAt >= startAt);
        if (term.Length > 0)
        {
            readings = readings.Where(reading =>
                reading.ServiceLocation.LocationCode.ToLower().Contains(term)
                || (reading.ServiceLocation.StreetAddress ?? "").ToLower().Contains(term)
                || (reading.ServiceLocation.City ?? "").ToLower().Contains(term)
                || reading.Meter.SerialNo.ToLower().Contains(term)
                || reading.Status.ToLower().Contains(term)
                || (reading.ReaderNote ?? "").ToLower().Contains(term));
        }

        var stored = await readings
            .Select(reading => new HistoryRow(
                reading.Id,
                reading.ServiceLocationId,
                reading.ServiceLocation.LocationCode,
                reading.ServiceLocation.StreetAddress,
                reading.ServiceLocation.Unit,
                reading.ServiceLocation.City,
                reading.ServiceLocation.State,
                reading.ServiceLocation.Zip,
                reading.Meter.SerialNo,
                reading.ReadAt,
                reading.RegisterValue,
                reading.Unit,
                reading.Status,
                reading.ReaderNote))
            .ToListAsync(cancellationToken);

        var recent = stored
            .Where(row => row.ReadAt >= startAt)
            .OrderByDescending(row => row.ReadAt)
            .ThenBy(row => row.LocationCode, StringComparer.OrdinalIgnoreCase)
            .ThenByDescending(row => row.Id)
            .Select(row => new ReadingHistoryItem(
                row.Id,
                row.ServiceLocationId,
                row.LocationCode,
                row.StreetAddress,
                row.AddressUnit,
                row.City,
                row.State,
                row.Zip,
                row.SerialNo,
                PacificClock.DayText(row.ReadAt),
                row.RegisterValue,
                row.RegisterUnit,
                row.Status,
                row.ReaderNote))
            .ToList();

        return Results.Ok(recent);
    }

    private static async Task<IResult> History(
        long id,
        WaterFlowDbContext db,
        CurrentTenant current,
        CancellationToken cancellationToken)
    {
        if (DirectoryText.MissingTenant(current) is { } missing)
            return missing;

        var location = await db.ServiceLocations.AsNoTracking()
            .SingleOrDefaultAsync(item => item.Id == id, cancellationToken);
        if (location is null)
            return Results.NotFound();

        var open = (await LoadSpans(db, id, cancellationToken))
            .Where(span => span.EndAt == null)
            .OrderByDescending(span => span.StartAt)
            .FirstOrDefault();
        var stored = (await db.Readings.AsNoTracking()
            .Where(reading => reading.ServiceLocationId == id)
            .Select(reading => new StoredReading(
                reading.Id,
                reading.MeterId,
                reading.ServiceLocationId,
                reading.ReadAt,
                reading.RegisterValue,
                reading.Unit,
                reading.ReadType,
                reading.Status,
                reading.Source,
                reading.ReaderNote))
            .ToListAsync(cancellationToken))
            .OrderByDescending(reading => reading.ReadAt)
            .ThenByDescending(reading => reading.Id)
            .ToList();
        var readings = stored.Select(reading => new ReadingListItem(
            reading.Id,
            reading.MeterId,
            PacificClock.DayText(reading.ReadAt),
            reading.RegisterValue,
            reading.Unit,
            reading.ReadType,
            reading.Status,
            reading.Source,
            reading.ReaderNote)).ToList();

        MeterOnLocation? context = null;
        if (open is not null)
        {
            var todayAt = PacificClock.MidnightUtc(PacificClock.Today());
            var prior = stored
                .Where(reading => reading.MeterId == open.MeterId && reading.ReadAt < todayAt)
                .OrderBy(reading => reading.ReadAt)
                .ToList();
            var placed = MeterRow(open);
            var baseline = Baseline(placed, prior, todayAt);
            context = new MeterOnLocation(
                open.MeterId,
                open.SerialNo,
                open.Unit,
                open.RegisterDigits,
                open.InstallReading,
                PacificClock.DayText(open.StartAt),
                baseline.LastRegister,
                baseline.LastReadAt,
                baseline.LastKind,
                baseline.RecentHigh);
        }

        return Results.Ok(new LocationReadingsResponse(
            id,
            location.LocationCode,
            PacificClock.DayText(PacificClock.Today()),
            context,
            readings));
    }

    private static async Task<IResult> Create(
        CreateReadingRequest request,
        ClaimsPrincipal user,
        WaterFlowDbContext db,
        CurrentTenant current,
        CancellationToken cancellationToken)
    {
        if (DirectoryText.MissingTenant(current) is { } missing)
            return missing;

        if (request.ReadDate is not { } readDate || request.RegisterValue is not { } register || register < 0)
            return Problem("invalid_reading");
        if (readDate > PacificClock.Today())
            return Problem("read_date_future");

        var source = request.Source?.Trim().ToLowerInvariant() ?? "";
        if (source.Length == 0)
            source = "screen";
        if (source is not ("screen" or "route"))
            return Problem("invalid_reading");

        var location = await db.ServiceLocations.AsNoTracking()
            .SingleOrDefaultAsync(item => item.Id == request.ServiceLocationId, cancellationToken);
        if (location is null)
            return Results.NotFound();

        var spans = await LoadSpans(db, location.Id, cancellationToken);
        var readAt = PacificClock.MidnightUtc(readDate);
        var meter = MeterSpanPicker.Pick(spans, readAt);
        if (meter is null)
            return Problem("meter_not_installed");

        var onMeter = await db.Readings.AsNoTracking()
            .Where(reading => reading.MeterId == meter.MeterId || reading.ServiceLocationId == location.Id)
            .Select(reading => new StoredReading(
                reading.Id,
                reading.MeterId,
                reading.ServiceLocationId,
                reading.ReadAt,
                reading.RegisterValue,
                reading.Unit,
                reading.ReadType,
                reading.Status,
                reading.Source,
                reading.ReaderNote))
            .ToListAsync(cancellationToken);
        if (onMeter.Any(reading => reading.ServiceLocationId == location.Id && reading.ReadAt == readAt))
            return Problem("reading_exists", StatusCodes.Status409Conflict);

        var prior = onMeter
            .Where(reading => reading.MeterId == meter.MeterId && reading.ReadAt < readAt)
            .OrderBy(reading => reading.ReadAt)
            .ToList();
        var baseline = Baseline(MeterRow(meter), prior, readAt);
        var assessment = ReadingCheck.Assess(register, baseline.LastRegister, meter.RegisterDigits, Usages(prior, meter.RegisterDigits));
        var note = DirectoryText.Optional(request.ReaderNote);
        var email = user.FindFirst(JwtRegisteredClaimNames.Email)?.Value?.Trim();

        var reading = new Reading
        {
            TenantId = current.Id,
            ServiceLocationId = location.Id,
            MeterId = meter.MeterId,
            ReadAt = readAt,
            RegisterValue = register,
            Unit = meter.Unit,
            Multiplier = meter.Multiplier,
            Source = source,
            ReadType = "regular",
            EnteredBy = string.IsNullOrEmpty(email) ? null : email,
            EnteredAt = DateTimeOffset.UtcNow,
            ReaderNote = note,
            Status = assessment.Warnings.Count > 0 ? "suspect" : "valid"
        };
        db.Readings.Add(reading);
        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException)
        {
            return Problem("reading_exists", StatusCodes.Status409Conflict);
        }

        return Results.Ok(new ReadingCreated(
            reading.Id,
            location.Id,
            meter.MeterId,
            PacificClock.DayText(readAt),
            reading.RegisterValue,
            reading.Unit,
            reading.Status,
            reading.Source,
            assessment.Usage,
            assessment.Rollover,
            baseline.LastRegister,
            baseline.LastReadAt,
            assessment.Warnings));
    }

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
                location.Route,
                location.ReadSequence,
                location.StreetAddress,
                location.Unit,
                location.City,
                location.State,
                location.Zip,
                meter.SerialNo,
                meter.Unit,
                meter.RegisterDigits,
                installation.InstallReading,
                installation.StartAt)
        ).ToListAsync(cancellationToken);
    }

    private static async Task<List<MeterSpan>> LoadSpans(
        WaterFlowDbContext db,
        long locationId,
        CancellationToken cancellationToken)
    {
        return await db.MeterInstallations.AsNoTracking()
            .Where(installation => installation.ServiceLocationId == locationId)
            .Select(installation => new MeterSpan(
                installation.MeterId,
                installation.ServiceLocationId,
                installation.ServiceLocation.LocationCode,
                installation.Meter.SerialNo,
                installation.StartAt,
                installation.EndAt,
                installation.Meter.Unit,
                installation.Meter.Multiplier,
                installation.Meter.RegisterDigits,
                installation.InstallReading))
            .ToListAsync(cancellationToken);
    }

    private static CurrentMeter MeterRow(MeterSpan meter) =>
        new(
            meter.MeterId,
            meter.ServiceLocationId,
            meter.LocationCode,
            null,
            null,
            null,
            null,
            null,
            null,
            null,
            meter.SerialNo,
            meter.Unit,
            meter.RegisterDigits,
            meter.InstallReading,
            meter.StartAt);

    private static List<decimal> Usages(IReadOnlyList<StoredReading> prior, int? registerDigits) =>
        ReadingCheck.Usages(
            prior.Select(reading => new ReadingPoint(reading.RegisterValue, reading.ReadType, reading.Status)),
            registerDigits);

    private static ReadingBaseline Baseline(CurrentMeter meter, IReadOnlyList<StoredReading> prior, DateTimeOffset readAt)
    {
        if (prior.Count > 0)
        {
            var last = prior[^1];
            return new ReadingBaseline(
                last.RegisterValue,
                PacificClock.DayText(last.ReadAt),
                "reading",
                ReadingCheck.RecentHigh(Usages(prior, meter.RegisterDigits)));
        }

        if (meter.InstallReading is { } install && meter.StartAt <= readAt)
        {
            return new ReadingBaseline(install, PacificClock.DayText(meter.StartAt), "install", null);
        }

        return new ReadingBaseline(null, null, "none", null);
    }

    private static string RouteKey(string? route) => route?.Trim() ?? "";

    private static IResult Problem(string code, int status = StatusCodes.Status400BadRequest) =>
        Results.Json(new ErrorResponse(code), statusCode: status);

    private sealed record CurrentMeter(
        long MeterId,
        long ServiceLocationId,
        string LocationCode,
        string? LocationRoute,
        int? ReadSequence,
        string? StreetAddress,
        string? AddressUnit,
        string? City,
        string? State,
        string? Zip,
        string SerialNo,
        string? Unit,
        int? RegisterDigits,
        decimal? InstallReading,
        DateTimeOffset StartAt);

    private sealed record HistoryRow(
        long Id,
        long ServiceLocationId,
        string LocationCode,
        string? StreetAddress,
        string? AddressUnit,
        string? City,
        string? State,
        string? Zip,
        string SerialNo,
        DateTimeOffset ReadAt,
        decimal RegisterValue,
        string? RegisterUnit,
        string Status,
        string? ReaderNote);

    private sealed record StoredReading(
        long Id,
        long MeterId,
        long ServiceLocationId,
        DateTimeOffset ReadAt,
        decimal RegisterValue,
        string? Unit,
        string ReadType,
        string Status,
        string Source,
        string? ReaderNote);

    private sealed record ReadingBaseline(
        decimal? LastRegister,
        string? LastReadAt,
        string LastKind,
        decimal? RecentHigh);
}

public sealed record RouteWalkResponse(
    string ReadDate,
    string Route,
    IReadOnlyList<string> Routes,
    IReadOnlyList<RouteStop> Stops);

public sealed record RouteStop(
    long ServiceLocationId,
    string LocationCode,
    string? StreetAddress,
    string? Unit,
    string? City,
    string? State,
    string? Zip,
    int? ReadSequence,
    long MeterId,
    string SerialNo,
    string? MeterUnit,
    int? RegisterDigits,
    decimal? LastRegister,
    string? LastReadAt,
    string LastKind,
    decimal? RecentHigh,
    TodayReading? EnteredToday);

public sealed record TodayReading(long Id, decimal RegisterValue, string Status);

public sealed record ReadingHistoryItem(
    long Id,
    long ServiceLocationId,
    string LocationCode,
    string? StreetAddress,
    string? Unit,
    string? City,
    string? State,
    string? Zip,
    string SerialNo,
    string ReadDate,
    decimal RegisterValue,
    string? RegisterUnit,
    string Status,
    string? ReaderNote);

public sealed record LocationReadingsResponse(
    long ServiceLocationId,
    string LocationCode,
    string Today,
    MeterOnLocation? Meter,
    IReadOnlyList<ReadingListItem> Readings);

public sealed record MeterOnLocation(
    long MeterId,
    string SerialNo,
    string? Unit,
    int? RegisterDigits,
    decimal? InstallReading,
    string InstallDate,
    decimal? LastRegister,
    string? LastReadAt,
    string LastKind,
    decimal? RecentHigh);

public sealed record ReadingListItem(
    long Id,
    long MeterId,
    string ReadAt,
    decimal RegisterValue,
    string? Unit,
    string ReadType,
    string Status,
    string Source,
    string? ReaderNote);

public sealed record CreateReadingRequest(
    long ServiceLocationId,
    DateOnly? ReadDate,
    decimal? RegisterValue,
    string? ReaderNote,
    string? Source);

public sealed record ReadingCreated(
    long Id,
    long ServiceLocationId,
    long MeterId,
    string ReadAt,
    decimal RegisterValue,
    string? Unit,
    string Status,
    string Source,
    decimal? Usage,
    bool Rollover,
    decimal? LastRegister,
    string? LastReadAt,
    IReadOnlyList<ReadingWarning> Warnings);
