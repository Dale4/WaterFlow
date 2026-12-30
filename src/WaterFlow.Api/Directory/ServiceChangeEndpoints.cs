using Microsoft.EntityFrameworkCore;
using WaterFlow.Api.Audit;
using WaterFlow.Api.Auth;
using WaterFlow.Api.Data;

namespace WaterFlow.Api.Directory;

public static class ServiceChangeEndpoints
{
    public static void MapServiceChangeEndpoints(this WebApplication app)
    {
        app.MapPost("/service-changes", Change).RequireAuthorization("CanWrite");
    }

    private static async Task<IResult> Change(
        ServiceChangeRequest request,
        WaterFlowDbContext db,
        CurrentTenant current,
        HttpContext http,
        CancellationToken cancellationToken)
    {
        if (DirectoryText.MissingTenant(current) is { } missing)
            return missing;

        var action = request.Action?.Trim().ToLowerInvariant() ?? "";
        if (action is not ("transfer" or "start" or "stop"))
            return Problem("invalid_action");
        if (request.MoveDate is not { } moveDate)
            return Problem("move_date_required");
        if (request.Reading is not { } reading)
            return Problem("reading_required");

        var location = await db.ServiceLocations.SingleOrDefaultAsync(
            item => item.Id == request.ServiceLocationId,
            cancellationToken);
        if (location is null)
            return Results.NotFound();

        var open = await db.AccountServices
            .Include(link => link.Account)
            .SingleOrDefaultAsync(
                link => link.ServiceLocationId == location.Id && link.EndDate == null,
                cancellationToken);

        if (action is "transfer" or "stop")
        {
            if (open is null)
                return Problem("no_current_service");
            if (moveDate < open.StartDate)
                return Problem("move_before_start");
        }
        else
        {
            if (open is not null)
                return Problem("service_already_open");
            if (await StartsBeforePreviousEnd(db, location.Id, moveDate, cancellationToken))
                return Problem("move_before_end");
        }

        Account? nextAccount = null;
        if (action is "transfer" or "start")
        {
            var resolved = await ResolveAccountAsync(db, current, request, moveDate, cancellationToken);
            if (resolved.Error is not null || resolved.Account is null)
                return resolved.Error ?? Problem("account_required");
            nextAccount = resolved.Account;
            if (open is not null && nextAccount.Id == open.AccountId)
                return Problem("same_account");
        }

        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        try
        {
            ServiceParty? previous = null;
            if (open is not null)
            {
                open.EndDate = moveDate;
                open.EndReading = reading;
                previous = new ServiceParty(
                    open.AccountId,
                    open.Account.AccountNumber,
                    open.Account.Name,
                    moveDate,
                    reading);
                // The unique index allows one open service per location. Close this row
                // before inserting the next, and commit both writes in this transaction.
                await db.SaveChangesAsync(cancellationToken);
            }

            ServiceParty? opened = null;
            if (nextAccount is not null)
            {
                db.AccountServices.Add(new AccountService
                {
                    TenantId = current.Id,
                    ServiceLocationId = location.Id,
                    Account = nextAccount,
                    StartDate = moveDate,
                    StartReading = reading
                });
                await db.SaveChangesAsync(cancellationToken);
                opened = new ServiceParty(
                    nextAccount.Id,
                    nextAccount.AccountNumber,
                    nextAccount.Name,
                    moveDate,
                    reading);
            }

            await transaction.CommitAsync(cancellationToken);
            var actionLabel = action switch
            {
                "transfer" => "Service transferred",
                "start" => "Service started",
                _ => "Service stopped"
            };
            var detail = previous is not null && opened is not null
                ? $"{previous.AccountNumber} to {opened.AccountNumber}"
                : opened?.AccountNumber ?? previous?.AccountNumber;
            await AuditLog.WriteAsync(
                db,
                current,
                http,
                actionLabel,
                "location",
                location.Id.ToString(),
                location.LocationCode,
                detail,
                cancellationToken,
                opened?.AccountId ?? previous?.AccountId,
                location.Id);
            return Results.Ok(new ServiceChangeResponse(location.Id, location.LocationCode, action, previous, opened));
        }
        catch (DbUpdateException)
        {
            var code = request.NewAccount is not null ? "account_number_in_use" : "service_conflict";
            return Problem(code, StatusCodes.Status409Conflict);
        }
    }

    private static async Task<bool> StartsBeforePreviousEnd(
        WaterFlowDbContext db,
        long locationId,
        DateOnly moveDate,
        CancellationToken cancellationToken)
    {
        var ends = await db.AccountServices
            .Where(link => link.ServiceLocationId == locationId && link.EndDate != null)
            .Select(link => link.EndDate)
            .ToListAsync(cancellationToken);
        DateOnly? lastEnd = null;
        foreach (var end in ends)
        {
            if (end is not null && (lastEnd is null || end > lastEnd))
                lastEnd = end;
        }

        return lastEnd is not null && moveDate < lastEnd.Value;
    }

    private static async Task<ResolvedAccount> ResolveAccountAsync(
        WaterFlowDbContext db,
        CurrentTenant current,
        ServiceChangeRequest request,
        DateOnly moveDate,
        CancellationToken cancellationToken)
    {
        var hasExisting = request.AccountId is > 0;
        var hasNew = request.NewAccount is not null;
        if (hasExisting && hasNew)
            return ResolvedAccount.Fail(Problem("account_choice"));
        if (!hasExisting && !hasNew)
            return ResolvedAccount.Fail(Problem("account_required"));

        if (hasExisting)
        {
            var existing = await db.Accounts.SingleOrDefaultAsync(item => item.Id == request.AccountId, cancellationToken);
            return existing is null
                ? ResolvedAccount.Fail(Problem("account_not_found"))
                : new ResolvedAccount(existing, null);
        }

        var number = DirectoryText.Required(request.NewAccount!.AccountNumber);
        var name = DirectoryText.Required(request.NewAccount.Name);
        if (number.Length == 0 || name.Length == 0)
            return ResolvedAccount.Fail(Problem("invalid_account"));

        var taken = await db.Accounts.AnyAsync(
            item => item.AccountNumber.ToLower() == number.ToLower(),
            cancellationToken);
        if (taken)
            return ResolvedAccount.Fail(Problem("account_number_in_use", StatusCodes.Status409Conflict));

        var created = new Account
        {
            TenantId = current.Id,
            AccountNumber = number,
            Name = name,
            MailingAddress = DirectoryText.Optional(request.NewAccount.MailingAddress),
            MailingCity = DirectoryText.Optional(request.NewAccount.MailingCity),
            MailingState = DirectoryText.Optional(request.NewAccount.MailingState),
            MailingZip = DirectoryText.Optional(request.NewAccount.MailingZip),
            Phone = DirectoryText.Optional(request.NewAccount.Phone),
            Email = DirectoryText.Optional(request.NewAccount.Email),
            Status = "Active",
            OpenedDate = moveDate
        };
        db.Accounts.Add(created);
        return new ResolvedAccount(created, null);
    }

    private static IResult Problem(string code, int status = StatusCodes.Status400BadRequest) =>
        Results.Json(new ErrorResponse(code), statusCode: status);

    private sealed record ResolvedAccount(Account? Account, IResult? Error)
    {
        public static ResolvedAccount Fail(IResult error) => new(null, error);
    }
}

public sealed record NewAccountRequest(
    string? AccountNumber,
    string? Name,
    string? MailingAddress,
    string? MailingCity,
    string? MailingState,
    string? MailingZip,
    string? Phone,
    string? Email);

public sealed record ServiceChangeRequest(
    long ServiceLocationId,
    string? Action,
    long? AccountId,
    NewAccountRequest? NewAccount,
    DateOnly? MoveDate,
    decimal? Reading);

public sealed record ServiceParty(
    long AccountId,
    string AccountNumber,
    string Name,
    DateOnly At,
    decimal Reading);

public sealed record ServiceChangeResponse(
    long ServiceLocationId,
    string LocationCode,
    string Action,
    ServiceParty? Previous,
    ServiceParty? Current);
