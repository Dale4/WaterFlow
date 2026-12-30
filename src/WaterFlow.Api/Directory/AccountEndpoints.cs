using Microsoft.EntityFrameworkCore;
using WaterFlow.Api.Audit;
using WaterFlow.Api.Auth;
using WaterFlow.Api.Data;

namespace WaterFlow.Api.Directory;

public static class AccountEndpoints
{
    public static void MapAccountEndpoints(this WebApplication app)
    {
        var group = app.MapGroup("/accounts").RequireAuthorization("TenantRead");
        group.MapGet("/", List);
        group.MapPost("/", Create).RequireAuthorization("CanWrite");
        group.MapGet("/{id:long}", Get);
        group.MapPut("/{id:long}", Update).RequireAuthorization("CanWrite");
    }

    private static async Task<IResult> List(
        string? q,
        string? status,
        WaterFlowDbContext db,
        CurrentTenant current,
        CancellationToken cancellationToken)
    {
        if (DirectoryText.MissingTenant(current) is { } missing)
            return missing;

        var rows = await ApplyStatus(ApplySearch(db.Accounts.AsNoTracking(), q), status)
            .OrderBy(account => account.AccountNumber)
            .Select(account => new
            {
                account.Id,
                account.AccountNumber,
                account.Name,
                account.MailingAddress,
                account.MailingCity,
                account.MailingState,
                account.MailingZip,
                account.Status,
                CurrentLocations = account.AccountServices
                    .Where(link => link.EndDate == null)
                    .OrderBy(link => link.ServiceLocation.LocationCode)
                    .Select(link => new AccountListLocation(
                        link.ServiceLocationId,
                        link.ServiceLocation.LocationCode,
                        link.ServiceLocation.StreetAddress,
                        link.ServiceLocation.Unit,
                        link.ServiceLocation.City,
                        link.ServiceLocation.State,
                        link.ServiceLocation.Zip,
                        link.ServiceLocation.LocationType,
                        link.ServiceLocation.MeterInstallations
                            .Where(installation => installation.EndAt == null)
                            .Select(installation => installation.Meter.SerialNo)
                            .FirstOrDefault()))
                    .ToList()
            })
            .ToListAsync(cancellationToken);

        return Results.Ok(rows.Select(account => new AccountListItem(
            account.Id,
            account.AccountNumber,
            account.Name,
            account.MailingAddress,
            account.MailingCity,
            account.MailingState,
            account.MailingZip,
            account.Status,
            account.CurrentLocations)));
    }

    private static async Task<IResult> Get(
        long id,
        WaterFlowDbContext db,
        CurrentTenant current,
        CancellationToken cancellationToken)
    {
        if (DirectoryText.MissingTenant(current) is { } missing)
            return missing;

        var account = await FindAsync(db, id, cancellationToken);
        return account is null ? Results.NotFound() : Results.Ok(await MapAsync(db, account, cancellationToken));
    }

    private static async Task<IResult> Create(
        UpdateAccountRequest request,
        WaterFlowDbContext db,
        CurrentTenant current,
        HttpContext http,
        CancellationToken cancellationToken)
    {
        if (DirectoryText.MissingTenant(current) is { } missing)
            return missing;

        var number = DirectoryText.Required(request.AccountNumber);
        var name = DirectoryText.Required(request.Name);
        if (number.Length == 0 || name.Length == 0)
            return Results.Json(new ErrorResponse("invalid_account"), statusCode: StatusCodes.Status400BadRequest);

        var taken = await db.Accounts.AnyAsync(
            item => item.AccountNumber.ToLower() == number.ToLower(),
            cancellationToken);
        if (taken)
            return Results.Json(new ErrorResponse("account_number_in_use"), statusCode: StatusCodes.Status409Conflict);

        var status = DirectoryText.Required(request.Status);
        var account = new Account
        {
            TenantId = current.Id,
            AccountNumber = number,
            Name = name,
            AccountType = DirectoryText.Optional(request.AccountType),
            MailingAddress = DirectoryText.Optional(request.MailingAddress),
            MailingCity = DirectoryText.Optional(request.MailingCity),
            MailingState = DirectoryText.Optional(request.MailingState),
            MailingZip = DirectoryText.Optional(request.MailingZip),
            Phone = DirectoryText.Optional(request.Phone),
            Email = DirectoryText.Optional(request.Email),
            BillingPreference = DirectoryText.Optional(request.BillingPreference),
            Status = status.Length == 0 ? "Active" : status,
            OpenedDate = request.OpenedDate,
            ClosedDate = request.ClosedDate
        };
        db.Accounts.Add(account);

        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException)
        {
            return Results.Json(new ErrorResponse("account_number_in_use"), statusCode: StatusCodes.Status409Conflict);
        }

        await AuditLog.WriteAsync(
            db,
            current,
            http,
            "Account created",
            "account",
            account.Id.ToString(),
            $"{account.AccountNumber} {account.Name}",
            null,
            cancellationToken,
            account.Id);

        var saved = await FindAsync(db, account.Id, cancellationToken);
        return saved is null
            ? Results.NotFound()
            : Results.Created($"/accounts/{account.Id}", await MapAsync(db, saved, cancellationToken));
    }

    private static async Task<IResult> Update(
        long id,
        UpdateAccountRequest request,
        WaterFlowDbContext db,
        CurrentTenant current,
        HttpContext http,
        CancellationToken cancellationToken)
    {
        if (DirectoryText.MissingTenant(current) is { } missing)
            return missing;

        var number = DirectoryText.Required(request.AccountNumber);
        var name = DirectoryText.Required(request.Name);
        var status = DirectoryText.Required(request.Status);
        if (number.Length == 0 || name.Length == 0 || status.Length == 0)
            return Results.Json(new ErrorResponse("invalid_account"), statusCode: StatusCodes.Status400BadRequest);

        var account = await db.Accounts.SingleOrDefaultAsync(item => item.Id == id, cancellationToken);
        if (account is null)
            return Results.NotFound();

        var taken = await db.Accounts.AnyAsync(
            item => item.Id != id && item.AccountNumber.ToLower() == number.ToLower(),
            cancellationToken);
        if (taken)
            return Results.Json(new ErrorResponse("account_number_in_use"), statusCode: StatusCodes.Status409Conflict);

        account.AccountNumber = number;
        account.Name = name;
        account.AccountType = DirectoryText.Optional(request.AccountType);
        account.MailingAddress = DirectoryText.Optional(request.MailingAddress);
        account.MailingCity = DirectoryText.Optional(request.MailingCity);
        account.MailingState = DirectoryText.Optional(request.MailingState);
        account.MailingZip = DirectoryText.Optional(request.MailingZip);
        account.Phone = DirectoryText.Optional(request.Phone);
        account.Email = DirectoryText.Optional(request.Email);
        account.BillingPreference = DirectoryText.Optional(request.BillingPreference);
        account.Status = status;
        account.OpenedDate = request.OpenedDate;
        account.ClosedDate = request.ClosedDate;

        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException)
        {
            return Results.Json(new ErrorResponse("account_number_in_use"), statusCode: StatusCodes.Status409Conflict);
        }

        await AuditLog.WriteAsync(
            db,
            current,
            http,
            "Account updated",
            "account",
            account.Id.ToString(),
            $"{account.AccountNumber} {account.Name}",
            null,
            cancellationToken,
            account.Id);

        var saved = await FindAsync(db, id, cancellationToken);
        return saved is null ? Results.NotFound() : Results.Ok(await MapAsync(db, saved, cancellationToken));
    }

    private static IQueryable<Account> ApplySearch(IQueryable<Account> query, string? q)
    {
        var term = q?.Trim().ToLower() ?? "";
        if (term.Length == 0)
            return query;

        return query.Where(account =>
            account.AccountNumber.ToLower().Contains(term)
            || account.Name.ToLower().Contains(term)
            || (account.MailingAddress ?? "").ToLower().Contains(term)
            || (account.MailingCity ?? "").ToLower().Contains(term)
            || (account.MailingState ?? "").ToLower().Contains(term)
            || (account.MailingZip ?? "").ToLower().Contains(term)
            || account.AccountServices.Any(link =>
                link.EndDate == null
                && ((link.ServiceLocation.StreetAddress ?? "").ToLower().Contains(term)
                    || (link.ServiceLocation.Unit ?? "").ToLower().Contains(term)
                    || (link.ServiceLocation.City ?? "").ToLower().Contains(term)
                    || (link.ServiceLocation.State ?? "").ToLower().Contains(term)
                    || (link.ServiceLocation.Zip ?? "").ToLower().Contains(term)
                    || link.ServiceLocation.LocationCode.ToLower().Contains(term))));
    }

    private static IQueryable<Account> ApplyStatus(IQueryable<Account> query, string? status)
    {
        var term = status?.Trim().ToLower() ?? "";
        if (term.Length == 0 || term == "all")
            return query;

        return query.Where(account => account.Status.ToLower() == term);
    }

    private static Task<Account?> FindAsync(WaterFlowDbContext db, long id, CancellationToken cancellationToken)
    {
        return db.Accounts
            .AsNoTracking()
            .Include(account => account.AccountServices)
            .ThenInclude(link => link.ServiceLocation)
            .SingleOrDefaultAsync(account => account.Id == id, cancellationToken);
    }

    private static async Task<AccountDetailResponse> MapAsync(
        WaterFlowDbContext db,
        Account account,
        CancellationToken cancellationToken)
    {
        var locationIds = account.AccountServices.Select(link => link.ServiceLocationId).Distinct().ToList();
        var siblings = locationIds.Count == 0
            ? []
            : await db.AccountServices.AsNoTracking()
                .Include(link => link.Account)
                .Where(link => locationIds.Contains(link.ServiceLocationId))
                .ToListAsync(cancellationToken);

        var locations = account.AccountServices
            .OrderByDescending(link => link.EndDate == null)
            .ThenBy(link => link.ServiceLocation.LocationCode, StringComparer.OrdinalIgnoreCase)
            .ThenByDescending(link => link.StartDate)
            .Select(link => new AccountLocationLink(
                link.ServiceLocationId,
                link.ServiceLocation.LocationCode,
                link.ServiceLocation.StreetAddress,
                link.ServiceLocation.Unit,
                link.ServiceLocation.City,
                link.ServiceLocation.State,
                link.ServiceLocation.Zip,
                link.ServiceLocation.Status,
                link.StartDate,
                link.EndDate,
                link.StartReading,
                link.EndReading,
                PreviousParty(siblings, link),
                NextParty(siblings, link)))
            .ToList();

        return new AccountDetailResponse(
            account.Id,
            account.AccountNumber,
            account.Name,
            account.AccountType,
            account.MailingAddress,
            account.MailingCity,
            account.MailingState,
            account.MailingZip,
            account.Phone,
            account.Email,
            account.BillingPreference,
            account.Status,
            account.OpenedDate,
            account.ClosedDate,
            locations);
    }

    private static AccountParty? PreviousParty(IReadOnlyList<AccountService> siblings, AccountService link)
    {
        var previous = siblings
            .Where(item =>
                item.Id != link.Id
                && item.ServiceLocationId == link.ServiceLocationId
                && item.EndDate != null
                && item.EndDate <= link.StartDate)
            .OrderByDescending(item => item.EndDate)
            .ThenByDescending(item => item.StartDate)
            .FirstOrDefault();
        return previous is null
            ? null
            : new AccountParty(previous.AccountId, previous.Account.AccountNumber, previous.Account.Name);
    }

    private static AccountParty? NextParty(IReadOnlyList<AccountService> siblings, AccountService link)
    {
        if (link.EndDate is not { } endDate)
            return null;

        var next = siblings
            .Where(item =>
                item.Id != link.Id
                && item.ServiceLocationId == link.ServiceLocationId
                && item.StartDate >= endDate)
            .OrderBy(item => item.StartDate)
            .ThenBy(item => item.Id)
            .FirstOrDefault();
        return next is null
            ? null
            : new AccountParty(next.AccountId, next.Account.AccountNumber, next.Account.Name);
    }
}

public sealed record AccountListLocation(
    long ServiceLocationId,
    string LocationCode,
    string? StreetAddress,
    string? Unit,
    string? City,
    string? State,
    string? Zip,
    string LocationType,
    string? MeterSerial);

public sealed record AccountListItem(
    long Id,
    string AccountNumber,
    string Name,
    string? MailingAddress,
    string? MailingCity,
    string? MailingState,
    string? MailingZip,
    string Status,
    IReadOnlyList<AccountListLocation> CurrentLocations);

public sealed record AccountParty(long AccountId, string AccountNumber, string Name);

public sealed record AccountLocationLink(
    long ServiceLocationId,
    string LocationCode,
    string? StreetAddress,
    string? Unit,
    string? City,
    string? State,
    string? Zip,
    string Status,
    DateOnly StartDate,
    DateOnly? EndDate,
    decimal? StartReading,
    decimal? EndReading,
    AccountParty? PreviousAccount,
    AccountParty? NextAccount);

public sealed record AccountDetailResponse(
    long Id,
    string AccountNumber,
    string Name,
    string? AccountType,
    string? MailingAddress,
    string? MailingCity,
    string? MailingState,
    string? MailingZip,
    string? Phone,
    string? Email,
    string? BillingPreference,
    string Status,
    DateOnly? OpenedDate,
    DateOnly? ClosedDate,
    IReadOnlyList<AccountLocationLink> Locations);

public sealed record UpdateAccountRequest(
    string? AccountNumber,
    string? Name,
    string? AccountType,
    string? MailingAddress,
    string? MailingCity,
    string? MailingState,
    string? MailingZip,
    string? Phone,
    string? Email,
    string? BillingPreference,
    string? Status,
    DateOnly? OpenedDate,
    DateOnly? ClosedDate);
