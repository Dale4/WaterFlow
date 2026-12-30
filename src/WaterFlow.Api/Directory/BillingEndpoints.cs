using System.Globalization;
using Microsoft.EntityFrameworkCore;
using WaterFlow.Api.Data;

namespace WaterFlow.Api.Directory;

public static class BillingEndpoints
{
    private const string NewAveSlug = "newave";

    public static void MapBillingEndpoints(this WebApplication app)
    {
        var group = app.MapGroup("/billing").RequireAuthorization("BillingRead");
        group.MapGet("/cycles", Cycles);
        group.MapGet("/rates", Rates);
        group.MapGet("/invoices", Empty);
        group.MapGet("/payments", Empty);
        group.MapGet("/delinquencies", Empty);
    }

    private static async Task<IResult> Cycles(
        WaterFlowDbContext db,
        CurrentTenant current,
        CancellationToken cancellationToken)
    {
        if (DirectoryText.MissingTenant(current) is { } missing)
            return missing;

        var installed = await db.MeterInstallations.AsNoTracking()
            .Where(installation => installation.EndAt == null)
            .Select(installation => installation.ServiceLocationId)
            .Distinct()
            .ToListAsync(cancellationToken);

        var readings = installed.Count == 0
            ? []
            : await db.Readings.AsNoTracking()
                .Where(reading => installed.Contains(reading.ServiceLocationId))
                .Select(reading => new { reading.ServiceLocationId, reading.ReadAt })
                .ToListAsync(cancellationToken);

        var today = PacificClock.Today();
        var currentMonth = new DateOnly(today.Year, today.Month, 1);
        var months = readings
            .Select(reading => MonthOf(PacificClock.Date(reading.ReadAt)))
            .Append(currentMonth)
            .Distinct()
            .OrderByDescending(month => month)
            .ToList();

        var cycles = months.Select(month =>
        {
            var next = month.AddMonths(1);
            var ready = readings
                .Where(reading =>
                {
                    var day = PacificClock.Date(reading.ReadAt);
                    return day >= month && day < next;
                })
                .Select(reading => reading.ServiceLocationId)
                .Distinct()
                .Count();
            return new BillingCycleResponse(
                CycleName(month),
                ReadWindow(month),
                $"{ready} of {installed.Count}",
                "Open",
                null);
        }).ToArray();

        return Results.Ok(cycles);
    }

    private static IResult Rates(CurrentTenant current)
    {
        if (DirectoryText.MissingTenant(current) is { } missing)
            return missing;

        if (!string.Equals(current.Slug, NewAveSlug, StringComparison.OrdinalIgnoreCase))
            return Results.Ok(Array.Empty<BillingRateResponse>());

        return Results.Ok(new BillingRateResponse[]
        {
            new("Lot fixed fee", "$100 per lot per month", null),
            new("Special assessment", "$100 per lot per month", null),
            new("Tier One", "Up to 70 units, $4.50 per unit", null),
            new("Tier Two", "71 units and above, $6.00 per unit", null),
            new("Late fee", null, null)
        });
    }

    private static IResult Empty(CurrentTenant current)
    {
        if (DirectoryText.MissingTenant(current) is { } missing)
            return missing;

        return Results.Ok(Array.Empty<object>());
    }

    private static DateOnly MonthOf(DateOnly date) => new(date.Year, date.Month, 1);

    private static string CycleName(DateOnly month) =>
        month.ToString("MMMM yyyy", CultureInfo.GetCultureInfo("en-US"));

    private static string ReadWindow(DateOnly month)
    {
        var end = month.AddMonths(1).AddDays(-1);
        var culture = CultureInfo.GetCultureInfo("en-US");
        return $"{month.ToString("MMM d", culture)} – {end.ToString("MMM d", culture)}";
    }
}

public sealed record BillingCycleResponse(
    string Name,
    string ReadWindow,
    string ReadingsReady,
    string Status,
    string? Invoices);

public sealed record BillingRateResponse(string Item, string? Amount, string? Effective);
