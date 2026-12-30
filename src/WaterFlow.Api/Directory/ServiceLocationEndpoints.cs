using Microsoft.EntityFrameworkCore;
using WaterFlow.Api.Audit;
using WaterFlow.Api.Auth;
using WaterFlow.Api.Data;

namespace WaterFlow.Api.Directory;

public static class ServiceLocationEndpoints
{
    public static void MapServiceLocationEndpoints(this WebApplication app)
    {
        var group = app.MapGroup("/service-locations").RequireAuthorization("TenantRead");
        group.MapGet("/", List);
        group.MapGet("/{id:long}", Get);
        group.MapPost("/", Create).RequireAuthorization("CanWrite");
        group.MapPut("/{id:long}", Update).RequireAuthorization("CanWrite");
    }

    private static async Task<IResult> List(
        string? q,
        WaterFlowDbContext db,
        CurrentTenant current,
        CancellationToken cancellationToken)
    {
        if (DirectoryText.MissingTenant(current) is { } missing)
            return missing;

        var rows = await ApplySearch(db.ServiceLocations.AsNoTracking(), q)
            .OrderBy(location => location.LocationCode)
            .Select(location => new ServiceLocationListItem(
                location.Id,
                location.LocationCode,
                location.StreetAddress,
                location.Unit,
                location.City,
                location.State,
                location.Zip,
                location.Status,
                location.AccountServices
                    .Where(link => link.EndDate == null)
                    .Select(link => (long?)link.AccountId)
                    .FirstOrDefault(),
                location.AccountServices
                    .Where(link => link.EndDate == null)
                    .Select(link => link.Account.AccountNumber)
                    .FirstOrDefault(),
                location.AccountServices
                    .Where(link => link.EndDate == null)
                    .Select(link => link.Account.Name)
                    .FirstOrDefault()))
            .ToListAsync(cancellationToken);

        return Results.Ok(rows);
    }

    private static async Task<IResult> Get(
        long id,
        WaterFlowDbContext db,
        CurrentTenant current,
        CancellationToken cancellationToken)
    {
        if (DirectoryText.MissingTenant(current) is { } missing)
            return missing;

        var location = await FindAsync(db, id, cancellationToken);
        return location is null ? Results.NotFound() : Results.Ok(Map(location));
    }

    private static async Task<IResult> Update(
        long id,
        UpdateServiceLocationRequest request,
        WaterFlowDbContext db,
        CurrentTenant current,
        HttpContext http,
        CancellationToken cancellationToken)
    {
        if (DirectoryText.MissingTenant(current) is { } missing)
            return missing;

        var number = DirectoryText.Required(request.LocationCode);
        var locationType = DirectoryText.Required(request.LocationType);
        var status = DirectoryText.Required(request.Status);
        if (number.Length == 0 || locationType.Length == 0 || status.Length == 0)
            return Results.Json(new ErrorResponse("invalid_location"), statusCode: StatusCodes.Status400BadRequest);

        var location = await db.ServiceLocations.SingleOrDefaultAsync(item => item.Id == id, cancellationToken);
        if (location is null)
            return Results.NotFound();

        var taken = await db.ServiceLocations.AnyAsync(
            item => item.Id != id && item.LocationCode.ToLower() == number.ToLower(),
            cancellationToken);
        if (taken)
            return Results.Json(new ErrorResponse("location_number_in_use"), statusCode: StatusCodes.Status409Conflict);

        location.LocationCode = number;
        location.LocationType = locationType;
        location.Status = status;
        location.StreetAddress = DirectoryText.Optional(request.StreetAddress);
        location.Unit = DirectoryText.Optional(request.Unit);
        location.City = DirectoryText.Optional(request.City);
        location.State = DirectoryText.Optional(request.State);
        location.Zip = DirectoryText.Optional(request.Zip);
        location.Apn = DirectoryText.Optional(request.Apn);
        location.Route = DirectoryText.Optional(request.Route);

        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException)
        {
            return Results.Json(new ErrorResponse("location_number_in_use"), statusCode: StatusCodes.Status409Conflict);
        }

        await AuditLog.WriteAsync(
            db,
            current,
            http,
            "Location updated",
            "location",
            location.Id.ToString(),
            location.LocationCode,
            null,
            cancellationToken,
            serviceLocationId: location.Id);

        var saved = await FindAsync(db, id, cancellationToken);
        return saved is null ? Results.NotFound() : Results.Ok(Map(saved));
    }

    private static async Task<IResult> Create(
        UpdateServiceLocationRequest request,
        WaterFlowDbContext db,
        CurrentTenant current,
        HttpContext http,
        CancellationToken cancellationToken)
    {
        if (DirectoryText.MissingTenant(current) is { } missing)
            return missing;

        var number = DirectoryText.Required(request.LocationCode);
        var locationType = DirectoryText.Required(request.LocationType);
        var status = DirectoryText.Required(request.Status);
        if (number.Length == 0 || locationType.Length == 0 || status.Length == 0)
            return Results.Json(new ErrorResponse("invalid_location"), statusCode: StatusCodes.Status400BadRequest);

        var taken = await db.ServiceLocations.AnyAsync(
            item => item.LocationCode.ToLower() == number.ToLower(),
            cancellationToken);
        if (taken)
            return Results.Json(new ErrorResponse("location_number_in_use"), statusCode: StatusCodes.Status409Conflict);

        var location = new ServiceLocation
        {
            TenantId = current.Id,
            LocationCode = number,
            LocationType = locationType,
            Status = status,
            StreetAddress = DirectoryText.Optional(request.StreetAddress),
            Unit = DirectoryText.Optional(request.Unit),
            City = DirectoryText.Optional(request.City),
            State = DirectoryText.Optional(request.State),
            Zip = DirectoryText.Optional(request.Zip),
            Apn = DirectoryText.Optional(request.Apn),
            Route = DirectoryText.Optional(request.Route)
        };
        db.ServiceLocations.Add(location);

        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException)
        {
            return Results.Json(new ErrorResponse("location_number_in_use"), statusCode: StatusCodes.Status409Conflict);
        }

        await AuditLog.WriteAsync(
            db,
            current,
            http,
            "Location created",
            "location",
            location.Id.ToString(),
            location.LocationCode,
            null,
            cancellationToken,
            serviceLocationId: location.Id);

        var saved = await FindAsync(db, location.Id, cancellationToken);
        return saved is null
            ? Results.NotFound()
            : Results.Created($"/service-locations/{location.Id}", Map(saved));
    }

    private static IQueryable<ServiceLocation> ApplySearch(IQueryable<ServiceLocation> query, string? q)
    {
        var term = q?.Trim().ToLower() ?? "";
        if (term.Length == 0)
            return query;

        return query.Where(location =>
            location.LocationCode.ToLower().Contains(term)
            || (location.StreetAddress ?? "").ToLower().Contains(term)
            || (location.Unit ?? "").ToLower().Contains(term)
            || (location.City ?? "").ToLower().Contains(term)
            || (location.State ?? "").ToLower().Contains(term)
            || (location.Zip ?? "").ToLower().Contains(term)
            || location.AccountServices.Any(link =>
                link.EndDate == null
                && (link.Account.Name.ToLower().Contains(term)
                    || link.Account.AccountNumber.ToLower().Contains(term))));
    }

    private static Task<ServiceLocation?> FindAsync(
        WaterFlowDbContext db,
        long id,
        CancellationToken cancellationToken)
    {
        return db.ServiceLocations
            .AsNoTracking()
            .Include(location => location.AccountServices)
            .ThenInclude(link => link.Account)
            .Include(location => location.MeterInstallations)
            .ThenInclude(installation => installation.Meter)
            .SingleOrDefaultAsync(location => location.Id == id, cancellationToken);
    }

    private static ServiceLocationDetailResponse Map(ServiceLocation location)
    {
        var current = location.AccountServices
            .Where(link => link.EndDate == null)
            .OrderByDescending(link => link.StartDate)
            .FirstOrDefault();

        var past = location.AccountServices
            .Where(link => link.EndDate != null)
            .OrderByDescending(link => link.EndDate)
            .ThenByDescending(link => link.StartDate)
            .Select(MapLink)
            .ToList();

        var meters = location.MeterInstallations
            .OrderByDescending(installation => installation.EndAt == null)
            .ThenByDescending(installation => installation.StartAt)
            .Select(installation => new MeterInstallationHistory(
                installation.Id,
                installation.MeterId,
                installation.Meter.SerialNo,
                installation.StartAt,
                installation.EndAt,
                installation.InstallReading,
                installation.FinalReading))
            .ToList();

        return new ServiceLocationDetailResponse(
            location.Id,
            location.LocationCode,
            location.LocationType,
            location.Status,
            location.StreetAddress,
            location.Unit,
            location.City,
            location.State,
            location.Zip,
            location.Apn,
            location.Route,
            current is null ? null : MapLink(current),
            past,
            meters);
    }

    private static AccountServiceLink MapLink(AccountService link) =>
        new(
            link.AccountId,
            link.Account.AccountNumber,
            link.Account.Name,
            link.StartDate,
            link.EndDate,
            link.StartReading,
            link.EndReading);
}

public sealed record ServiceLocationListItem(
    long Id,
    string LocationCode,
    string? StreetAddress,
    string? Unit,
    string? City,
    string? State,
    string? Zip,
    string Status,
    long? AccountId,
    string? AccountNumber,
    string? AccountName);

public sealed record AccountServiceLink(
    long AccountId,
    string AccountNumber,
    string Name,
    DateOnly StartDate,
    DateOnly? EndDate,
    decimal? StartReading,
    decimal? EndReading);

public sealed record MeterInstallationHistory(
    long Id,
    long MeterId,
    string SerialNo,
    DateTimeOffset StartAt,
    DateTimeOffset? EndAt,
    decimal? InstallReading,
    decimal? FinalReading);

public sealed record ServiceLocationDetailResponse(
    long Id,
    string LocationCode,
    string LocationType,
    string Status,
    string? StreetAddress,
    string? Unit,
    string? City,
    string? State,
    string? Zip,
    string? Apn,
    string? Route,
    AccountServiceLink? CurrentAccount,
    IReadOnlyList<AccountServiceLink> PastAccounts,
    IReadOnlyList<MeterInstallationHistory> MeterInstallations);

public sealed record UpdateServiceLocationRequest(
    string? LocationCode,
    string? LocationType,
    string? Status,
    string? StreetAddress,
    string? Unit,
    string? City,
    string? State,
    string? Zip,
    string? Apn,
    string? Route);
