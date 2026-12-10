using Microsoft.EntityFrameworkCore;
using WaterFlow.Api.Auth;
using WaterFlow.Api.Data;

namespace WaterFlow.Api.Directory;

public static class AccountEndpoints
{
    public static void MapAccountEndpoints(this WebApplication app)
    {
        var group = app.MapGroup("/accounts").RequireAuthorization("TenantRead");
        group.MapGet("/", List);
        group.MapGet("/{id:long}", Get);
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

        var rows = await ApplySearch(db.Accounts.AsNoTracking(), q)
            .OrderBy(account => account.AccountNumber)
            .Select(account => new AccountListItem(
                account.Id,
                account.AccountNumber,
                account.Name,
                account.MailingAddress,
                account.MailingCity,
                account.MailingState,
                account.MailingZip,
                account.Status))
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

        var account = await FindAsync(db, id, cancellationToken);
        return account is null ? Results.NotFound() : Results.Ok(Map(account));
    }

    private static async Task<IResult> Update(
        long id,
        UpdateAccountRequest request,
        WaterFlowDbContext db,
        CurrentTenant current,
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

        var saved = await FindAsync(db, id, cancellationToken);
        return saved is null ? Results.NotFound() : Results.Ok(Map(saved));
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
            || (account.MailingZip ?? "").ToLower().Contains(term));
    }

    private static Task<Account?> FindAsync(WaterFlowDbContext db, long id, CancellationToken cancellationToken)
    {
        return db.Accounts
            .AsNoTracking()
            .Include(account => account.AccountServices)
            .ThenInclude(link => link.ServiceLocation)
            .SingleOrDefaultAsync(account => account.Id == id, cancellationToken);
    }

    private static AccountDetailResponse Map(Account account)
    {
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
                link.EndDate))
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
}

public sealed record AccountListItem(
    long Id,
    string AccountNumber,
    string Name,
    string? MailingAddress,
    string? MailingCity,
    string? MailingState,
    string? MailingZip,
    string Status);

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
    DateOnly? EndDate);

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
