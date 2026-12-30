using Microsoft.EntityFrameworkCore;
using WaterFlow.Api.Data;
using WaterFlow.Api.Directory;

namespace WaterFlow.Api.Audit;

public static class AuditEndpoints
{
    public static void MapAuditEndpoints(this WebApplication app)
    {
        app.MapGet("/audit", List).RequireAuthorization("AuditRead");
    }

    private static async Task<IResult> List(
        string? user,
        string? action,
        string? from,
        string? to,
        string? recordType,
        string? recordId,
        long? accountId,
        long? serviceLocationId,
        WaterFlowDbContext db,
        CurrentTenant current,
        CancellationToken cancellationToken)
    {
        if (DirectoryText.MissingTenant(current) is { } missing)
            return missing;

        var rows = (await db.AuditEvents.AsNoTracking().ToListAsync(cancellationToken))
            .OrderByDescending(item => item.OccurredAt)
            .ThenByDescending(item => item.Id)
            .ToList();

        var users = rows
            .Select(item => item.UserEmail)
            .Where(email => email.Length > 0)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .OrderBy(email => email, StringComparer.OrdinalIgnoreCase)
            .ToArray();
        var actions = rows
            .Select(item => item.Action)
            .Where(name => name.Length > 0)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .OrderBy(name => name, StringComparer.OrdinalIgnoreCase)
            .ToArray();

        IEnumerable<AuditEvent> filtered = rows;
        var userTerm = user?.Trim() ?? "";
        if (userTerm.Length > 0)
            filtered = filtered.Where(item => string.Equals(item.UserEmail, userTerm, StringComparison.OrdinalIgnoreCase));

        var actionTerm = action?.Trim() ?? "";
        if (actionTerm.Length > 0)
            filtered = filtered.Where(item => string.Equals(item.Action, actionTerm, StringComparison.OrdinalIgnoreCase));

        if (TryPacificDate(from, out var fromDate))
            filtered = filtered.Where(item => PacificClock.Date(item.OccurredAt) >= fromDate);
        if (TryPacificDate(to, out var toDate))
            filtered = filtered.Where(item => PacificClock.Date(item.OccurredAt) <= toDate);

        var typeTerm = recordType?.Trim() ?? "";
        var idTerm = recordId?.Trim() ?? "";
        if (typeTerm.Length > 0)
            filtered = filtered.Where(item => string.Equals(item.RecordType, typeTerm, StringComparison.OrdinalIgnoreCase));
        if (idTerm.Length > 0)
            filtered = filtered.Where(item => string.Equals(item.RecordId, idTerm, StringComparison.Ordinal));

        if (accountId is { } account)
        {
            var accountKey = account.ToString();
            filtered = filtered.Where(item =>
                item.AccountId == account
                || (item.RecordType == "account" && item.RecordId == accountKey));
        }

        if (serviceLocationId is { } location)
        {
            var locationKey = location.ToString();
            filtered = filtered.Where(item =>
                item.ServiceLocationId == location
                || (item.RecordType == "location" && item.RecordId == locationKey));
        }

        var items = filtered.Select(item => new AuditEventResponse(
            item.Id,
            item.OccurredAt,
            item.UserEmail,
            item.Action,
            item.RecordType,
            item.RecordId,
            item.RecordLabel,
            item.Detail,
            item.CorrelationId)).ToArray();

        return Results.Ok(new AuditListResponse(items, users, actions));
    }

    private static bool TryPacificDate(string? text, out DateOnly date)
    {
        date = default;
        return !string.IsNullOrWhiteSpace(text) && PacificClock.TryDate(text.Trim(), out date);
    }
}

public sealed record AuditListResponse(
    IReadOnlyList<AuditEventResponse> Items,
    IReadOnlyList<string> Users,
    IReadOnlyList<string> Actions);

public sealed record AuditEventResponse(
    long Id,
    DateTimeOffset OccurredAt,
    string UserEmail,
    string Action,
    string RecordType,
    string RecordId,
    string RecordLabel,
    string? Detail,
    string CorrelationId);
