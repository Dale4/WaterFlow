using Microsoft.EntityFrameworkCore;
using WaterFlow.Api.Auth;
using WaterFlow.Api.Data;

namespace WaterFlow.Api.Directory;

public static class MeterEndpoints
{
    public static void MapMeterEndpoints(this WebApplication app)
    {
        var group = app.MapGroup("/meters").RequireAuthorization("TenantRead");
        group.MapGet("/", List);
    }

    private static async Task<IResult> List(
        string? q,
        WaterFlowDbContext db,
        CurrentTenant current,
        CancellationToken cancellationToken)
    {
        if (DirectoryText.MissingTenant(current) is { } missing)
            return missing;

        var rows = await ApplySearch(db.Meters.AsNoTracking(), q)
            .OrderBy(meter => meter.SerialNo)
            .ThenBy(meter => meter.Make)
            .Select(meter => new MeterListItem(
                meter.Id,
                meter.SerialNo,
                meter.Make,
                meter.Model,
                meter.Size,
                meter.Status,
                meter.Installations
                    .Where(installation => installation.EndAt == null)
                    .Select(installation => (long?)installation.ServiceLocationId)
                    .FirstOrDefault(),
                meter.Installations
                    .Where(installation => installation.EndAt == null)
                    .Select(installation => installation.ServiceLocation.LocationCode)
                    .FirstOrDefault(),
                meter.Installations
                    .Where(installation => installation.EndAt == null)
                    .Select(installation => installation.ServiceLocation.StreetAddress)
                    .FirstOrDefault(),
                meter.Installations
                    .Where(installation => installation.EndAt == null)
                    .Select(installation => installation.ServiceLocation.Unit)
                    .FirstOrDefault(),
                meter.Installations
                    .Where(installation => installation.EndAt == null)
                    .Select(installation => installation.ServiceLocation.City)
                    .FirstOrDefault(),
                meter.Installations
                    .Where(installation => installation.EndAt == null)
                    .Select(installation => installation.ServiceLocation.State)
                    .FirstOrDefault(),
                meter.Installations
                    .Where(installation => installation.EndAt == null)
                    .Select(installation => installation.ServiceLocation.Zip)
                    .FirstOrDefault()))
            .ToListAsync(cancellationToken);

        return Results.Ok(rows);
    }

    private static IQueryable<Meter> ApplySearch(IQueryable<Meter> query, string? q)
    {
        var term = q?.Trim().ToLower() ?? "";
        if (term.Length == 0)
            return query;

        return query.Where(meter =>
            meter.SerialNo.ToLower().Contains(term)
            || meter.Make.ToLower().Contains(term)
            || (meter.Model ?? "").ToLower().Contains(term)
            || (meter.Size ?? "").ToLower().Contains(term)
            || meter.Status.ToLower().Contains(term)
            || meter.Installations.Any(installation =>
                installation.EndAt == null
                && (installation.ServiceLocation.LocationCode.ToLower().Contains(term)
                    || (installation.ServiceLocation.StreetAddress ?? "").ToLower().Contains(term)
                    || (installation.ServiceLocation.City ?? "").ToLower().Contains(term))));
    }
}

public sealed record MeterListItem(
    long Id,
    string SerialNo,
    string Make,
    string? Model,
    string? Size,
    string Status,
    long? ServiceLocationId,
    string? LocationCode,
    string? StreetAddress,
    string? Unit,
    string? City,
    string? State,
    string? Zip);
