using Microsoft.EntityFrameworkCore;
using WaterFlow.Api.Data;

namespace WaterFlow.Api.Directory;

public static class NetworkEndpoints
{
    public static void MapNetworkEndpoints(this WebApplication app)
    {
        app.MapGet("/network", Get).RequireAuthorization("NetworkRead");
    }

    private static async Task<IResult> Get(
        WaterFlowDbContext db,
        CurrentTenant current,
        CancellationToken cancellationToken)
    {
        if (DirectoryText.MissingTenant(current) is { } missing)
            return missing;

        var radios = await db.Radios.AsNoTracking()
            .OrderBy(radio => radio.DevEui)
            .Select(radio => new { radio.Id, radio.DevEui, radio.Status })
            .ToListAsync(cancellationToken);

        var assignments = await (
            from assignment in db.RadioAssignments.AsNoTracking()
            where assignment.EndAt == null
            join meter in db.Meters.AsNoTracking()
                on assignment.MeterId equals meter.Id
            select new
            {
                assignment.RadioId,
                meter.SerialNo,
                LocationCode = meter.Installations
                    .Where(installation => installation.EndAt == null)
                    .Select(installation => installation.ServiceLocation.LocationCode)
                    .FirstOrDefault(),
                StreetAddress = meter.Installations
                    .Where(installation => installation.EndAt == null)
                    .Select(installation => installation.ServiceLocation.StreetAddress)
                    .FirstOrDefault(),
                Unit = meter.Installations
                    .Where(installation => installation.EndAt == null)
                    .Select(installation => installation.ServiceLocation.Unit)
                    .FirstOrDefault(),
                City = meter.Installations
                    .Where(installation => installation.EndAt == null)
                    .Select(installation => installation.ServiceLocation.City)
                    .FirstOrDefault(),
                State = meter.Installations
                    .Where(installation => installation.EndAt == null)
                    .Select(installation => installation.ServiceLocation.State)
                    .FirstOrDefault(),
                Zip = meter.Installations
                    .Where(installation => installation.EndAt == null)
                    .Select(installation => installation.ServiceLocation.Zip)
                    .FirstOrDefault()
            }
        ).ToListAsync(cancellationToken);

        var byRadio = assignments
            .GroupBy(row => row.RadioId)
            .ToDictionary(group => group.Key, group => group.First());

        var rows = radios.Select(radio =>
        {
            byRadio.TryGetValue(radio.Id, out var assigned);
            return new NetworkRadioRow(
                radio.Id,
                radio.DevEui,
                radio.Status,
                assigned?.SerialNo,
                assigned?.LocationCode,
                assigned?.StreetAddress,
                assigned?.Unit,
                assigned?.City,
                assigned?.State,
                assigned?.Zip,
                assigned is null ? "Unassigned" : null);
        }).ToList();

        return Results.Ok(new NetworkResponse(
            radios.Count,
            byRadio.Count,
            rows));
    }
}

public sealed record NetworkResponse(
    int RadiosRegistered,
    int RadiosJoined,
    IReadOnlyList<NetworkRadioRow> Radios);

public sealed record NetworkRadioRow(
    long Id,
    string DevEui,
    string Status,
    string? SerialNo,
    string? LocationCode,
    string? StreetAddress,
    string? Unit,
    string? City,
    string? State,
    string? Zip,
    string? LikelyCause);
