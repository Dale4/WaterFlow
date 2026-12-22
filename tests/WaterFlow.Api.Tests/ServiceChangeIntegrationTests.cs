using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using WaterFlow.Api.Auth;
using WaterFlow.Api.Data;
using WaterFlow.Api.Directory;
using WaterFlow.Api.Identity;

namespace WaterFlow.Api.Tests;

public class ServiceChangeIntegrationTests : IClassFixture<WaterFlowApiFactory>
{
    private const string Password = "Test-pass-1";

    private readonly WaterFlowApiFactory _factory;
    private readonly HttpClient _client;
    private readonly TokenHosts _hosts = new();

    public ServiceChangeIntegrationTests(WaterFlowApiFactory factory)
    {
        _factory = factory;
        _client = factory.CreateClient();
    }

    [Fact]
    public async Task Transfer_ToExistingAccount_ClosesAndOpensOnTheSameReading()
    {
        var (tenantId, token) = await SignInAsync();
        var seed = await SeedAsync(tenantId);
        var moveDate = new DateOnly(2026, 1, 1);

        var response = await SendAsync(token, Change(seed.FirstLocationId, "transfer", seed.BeaId, null, moveDate, 18m));
        var body = await ReadAsync<ServiceChangeResponse>(response);

        Assert.Equal("transfer", body.Action);
        Assert.Equal("LOC-1", body.LocationCode);
        Assert.NotNull(body.Previous);
        Assert.Equal("NA-1", body.Previous.AccountNumber);
        Assert.Equal(18m, body.Previous.Reading);
        Assert.NotNull(body.Current);
        Assert.Equal("NA-2", body.Current.AccountNumber);
        Assert.Equal("Bea", body.Current.Name);
        Assert.Equal(body.Previous.At, body.Current.At);
        Assert.Equal(18m, body.Current.Reading);

        var links = await LinksAsync(tenantId, seed.FirstLocationId);
        Assert.Equal(2, links.Count);
        var closed = Assert.Single(links, link => link.EndDate != null);
        var opened = Assert.Single(links, link => link.EndDate == null);
        Assert.Equal(seed.AdaId, closed.AccountId);
        Assert.Equal(10m, closed.StartReading);
        Assert.Equal(18m, closed.EndReading);
        Assert.Equal(moveDate, closed.EndDate);
        Assert.Equal(seed.BeaId, opened.AccountId);
        Assert.Equal(closed.EndDate, opened.StartDate);
        Assert.Equal(closed.EndReading, opened.StartReading);
        Assert.Null(opened.EndDate);
        Assert.Empty(await LinksAsync(tenantId, seed.SecondLocationId));
    }

    [Fact]
    public async Task Transfer_ToNewAccount_CreatesTheAccountAndOpensService()
    {
        var (tenantId, token) = await SignInAsync();
        var seed = await SeedAsync(tenantId);
        var moveDate = new DateOnly(2026, 6, 1);
        var created = new NewAccountRequest("NA-3", "Cara", "3 Oak", "Gilroy", "California", "95020", "555-0133", null);

        var response = await SendAsync(token, Change(seed.FirstLocationId, "transfer", null, created, moveDate, 15m));
        var body = await ReadAsync<ServiceChangeResponse>(response);

        Assert.NotNull(body.Current);
        Assert.Equal("NA-3", body.Current.AccountNumber);
        Assert.Equal("Cara", body.Current.Name);
        Assert.NotEqual(seed.AdaId, body.Current.AccountId);

        var account = await FindAccountAsync(tenantId, body.Current.AccountId);
        Assert.Equal("Active", account.Status);
        Assert.Equal(moveDate, account.OpenedDate);
        Assert.Equal("3 Oak", account.MailingAddress);
        Assert.Equal("555-0133", account.Phone);
        Assert.Equal(tenantId, account.TenantId);

        var opened = Assert.Single(await LinksAsync(tenantId, seed.FirstLocationId), link => link.EndDate == null);
        Assert.Equal(account.Id, opened.AccountId);
        Assert.Equal(15m, opened.StartReading);
    }

    [Fact]
    public async Task StartAndStop_OpenOrCloseTheSingleService()
    {
        var (tenantId, token) = await SignInAsync();
        var seed = await SeedAsync(tenantId);

        var stopped = await ReadAsync<ServiceChangeResponse>(await SendAsync(
            token,
            Change(seed.FirstLocationId, "stop", null, null, new DateOnly(2026, 4, 1), 20m)));
        Assert.Equal("Ada", stopped.Previous?.Name);
        Assert.Equal(20m, stopped.Previous?.Reading);
        Assert.Null(stopped.Current);
        var closed = Assert.Single(await LinksAsync(tenantId, seed.FirstLocationId));
        Assert.Equal(10m, closed.StartReading);
        Assert.Equal(20m, closed.EndReading);
        Assert.NotNull(closed.EndDate);

        var tooEarly = await SendAsync(
            token,
            Change(seed.FirstLocationId, "start", seed.BeaId, null, new DateOnly(2026, 3, 1), 20m));
        Assert.Equal(HttpStatusCode.BadRequest, tooEarly.StatusCode);
        Assert.Equal("move_before_end", await ReadErrorAsync(tooEarly));
        Assert.DoesNotContain(await LinksAsync(tenantId, seed.FirstLocationId), link => link.EndDate == null);

        var started = await ReadAsync<ServiceChangeResponse>(await SendAsync(
            token,
            Change(seed.FirstLocationId, "start", seed.BeaId, null, new DateOnly(2026, 4, 1), 20m)));
        Assert.Equal("Bea", started.Current?.Name);
        Assert.Null(started.Previous);
        var open = Assert.Single(await LinksAsync(tenantId, seed.FirstLocationId), link => link.EndDate == null);
        Assert.Equal(seed.BeaId, open.AccountId);
        Assert.Equal(20m, open.StartReading);

        var second = await ReadAsync<ServiceChangeResponse>(await SendAsync(
            token,
            Change(seed.SecondLocationId, "start", seed.AdaId, null, new DateOnly(2026, 5, 1), 0m)));
        Assert.Equal("LOC-2", second.LocationCode);
        Assert.Equal(0m, second.Current?.Reading);
        Assert.Single(await LinksAsync(tenantId, seed.SecondLocationId), link => link.EndDate == null);
    }

    [Fact]
    public async Task RejectedChange_DoesNotCloseTheOpenService()
    {
        var (tenantId, token) = await SignInAsync();
        var seed = await SeedAsync(tenantId);

        var same = await SendAsync(token, Change(seed.FirstLocationId, "transfer", seed.AdaId, null, new DateOnly(2026, 2, 1), 12m));
        Assert.Equal("same_account", await ReadErrorAsync(same));

        var early = await SendAsync(token, Change(seed.FirstLocationId, "stop", null, null, new DateOnly(2025, 12, 31), 12m));
        Assert.Equal("move_before_start", await ReadErrorAsync(early));

        var blank = await SendAsync(
            token,
            Change(seed.FirstLocationId, "transfer", null, new NewAccountRequest(" ", " ", null, null, null, null, null, null), new DateOnly(2026, 2, 1), 12m));
        Assert.Equal("invalid_account", await ReadErrorAsync(blank));

        var duplicate = await SendAsync(
            token,
            Change(seed.FirstLocationId, "transfer", null, new NewAccountRequest("na-1", "Ada Again", null, null, null, null, null, null), new DateOnly(2026, 2, 1), 12m));
        Assert.Equal(HttpStatusCode.Conflict, duplicate.StatusCode);
        Assert.Equal("account_number_in_use", await ReadErrorAsync(duplicate));

        var alreadyOpen = await SendAsync(token, Change(seed.FirstLocationId, "start", seed.BeaId, null, new DateOnly(2026, 2, 1), 12m));
        Assert.Equal("service_already_open", await ReadErrorAsync(alreadyOpen));

        var noService = await SendAsync(token, Change(seed.SecondLocationId, "transfer", seed.BeaId, null, new DateOnly(2026, 2, 1), 12m));
        Assert.Equal("no_current_service", await ReadErrorAsync(noService));

        var missingReading = await SendAsync(token, Change(seed.FirstLocationId, "stop", null, null, new DateOnly(2026, 2, 1), null));
        Assert.Equal("reading_required", await ReadErrorAsync(missingReading));

        var open = Assert.Single(await LinksAsync(tenantId, seed.FirstLocationId));
        Assert.Null(open.EndDate);
        Assert.Equal(10m, open.StartReading);
        Assert.Null(open.EndReading);
        Assert.Equal(2, await CountAccountsAsync(tenantId));
    }

    [Fact]
    public async Task CreateServiceLocation_SavesAndRejectsDuplicates()
    {
        var (tenantId, token) = await SignInAsync();
        var created = await SendAsync(token, new UpdateServiceLocationRequest(
            "LOC-9",
            "house",
            "Active",
            "9 River",
            "A",
            "Gilroy",
            "California",
            "95020",
            "apn-9",
            "3"), HttpMethod.Post, "/service-locations");
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        var body = await created.Content.ReadFromJsonAsync<ServiceLocationDetailResponse>();
        Assert.NotNull(body);
        Assert.Equal("LOC-9", body.LocationCode);
        Assert.Equal("house", body.LocationType);
        Assert.Equal("9 River", body.StreetAddress);
        Assert.Equal("A", body.Unit);
        Assert.Equal("apn-9", body.Apn);
        Assert.Null(body.CurrentAccount);
        Assert.Empty(body.PastAccounts);

        var stored = await FindLocationAsync(tenantId, body.Id);
        Assert.Equal(tenantId, stored.TenantId);
        Assert.Equal("3", stored.Route);

        var duplicate = await SendAsync(token, new UpdateServiceLocationRequest(
            "loc-9", "house", "Active", null, null, null, null, null, null, null), HttpMethod.Post, "/service-locations");
        Assert.Equal(HttpStatusCode.Conflict, duplicate.StatusCode);
        Assert.Equal("location_number_in_use", await ReadErrorAsync(duplicate));

        var blank = await SendAsync(token, new UpdateServiceLocationRequest(
            "LOC-10", " ", "Active", null, null, null, null, null, null, null), HttpMethod.Post, "/service-locations");
        Assert.Equal(HttpStatusCode.BadRequest, blank.StatusCode);
        Assert.Equal("invalid_location", await ReadErrorAsync(blank));
        Assert.Equal(1, await CountLocationsAsync(tenantId));

        var (_, other) = await SignInAsync();
        var hidden = await SendAsync(other, null, HttpMethod.Get, $"/service-locations/{body.Id}");
        Assert.Equal(HttpStatusCode.NotFound, hidden.StatusCode);
    }

    [Fact]
    public async Task ReaderAndOtherTenant_CannotChangeService()
    {
        var (tenantId, _) = await SignInAsync();
        var seed = await SeedAsync(tenantId);
        var (_, reader) = await SignInAsync(MemberRole.Homeowner, tenantId, "Reader");
        var (_, other) = await SignInAsync();

        var read = await SendAsync(reader, Change(seed.FirstLocationId, "stop", null, null, new DateOnly(2026, 3, 1), 11m));
        Assert.Equal(HttpStatusCode.Forbidden, read.StatusCode);
        var foreign = await SendAsync(other, Change(seed.FirstLocationId, "stop", null, null, new DateOnly(2026, 3, 1), 11m));
        Assert.Equal(HttpStatusCode.NotFound, foreign.StatusCode);
        var anonymous = await _client.PostAsJsonAsync(
            "/service-changes",
            Change(seed.FirstLocationId, "stop", null, null, new DateOnly(2026, 3, 1), 11m));
        Assert.Equal(HttpStatusCode.Unauthorized, anonymous.StatusCode);

        var create = await SendAsync(reader, new UpdateServiceLocationRequest(
            "LOC-8", "house", "Active", null, null, null, null, null, null, null), HttpMethod.Post, "/service-locations");
        Assert.Equal(HttpStatusCode.Forbidden, create.StatusCode);

        var open = Assert.Single(await LinksAsync(tenantId, seed.FirstLocationId));
        Assert.Null(open.EndDate);
    }

    private static ServiceChangeRequest Change(
        long locationId,
        string action,
        long? accountId,
        NewAccountRequest? newAccount,
        DateOnly? moveDate,
        decimal? reading) =>
        new(locationId, action, accountId, newAccount, moveDate, reading);

    private async Task<Seed> SeedAsync(Guid tenantId)
    {
        await using var scope = _factory.Services.CreateAsyncScope();
        var current = scope.ServiceProvider.GetRequiredService<CurrentTenant>();
        var db = scope.ServiceProvider.GetRequiredService<WaterFlowDbContext>();
        current.Id = tenantId;

        var ada = new Account
        {
            TenantId = tenantId,
            AccountNumber = "NA-1",
            Name = "Ada",
            Status = "Active"
        };
        var bea = new Account
        {
            TenantId = tenantId,
            AccountNumber = "NA-2",
            Name = "Bea",
            Status = "Active"
        };
        var first = new ServiceLocation
        {
            TenantId = tenantId,
            LocationCode = "LOC-1",
            LocationType = "house",
            Status = "Active",
            StreetAddress = "10 River"
        };
        var second = new ServiceLocation
        {
            TenantId = tenantId,
            LocationCode = "LOC-2",
            LocationType = "house",
            Status = "Active",
            StreetAddress = "11 River"
        };
        db.AddRange(ada, bea, first, second);
        await db.SaveChangesAsync();
        db.AccountServices.Add(new AccountService
        {
            TenantId = tenantId,
            AccountId = ada.Id,
            ServiceLocationId = first.Id,
            StartDate = new DateOnly(2026, 1, 1),
            StartReading = 10m
        });
        await db.SaveChangesAsync();
        return new Seed(ada.Id, bea.Id, first.Id, second.Id);
    }

    private async Task<(Guid TenantId, string Token)> SignInAsync(
        MemberRole role = MemberRole.BillingClerk,
        Guid? tenantId = null,
        string? tenantName = null)
    {
        var id = tenantId ?? Guid.NewGuid();
        var name = tenantName ?? $"Service {id:N}";
        var email = $"service-{Guid.NewGuid():N}@example.com";
        await CreateUserAsync(email, role, id, name);

        var slug = await SlugAsync(id);
        var login = await TestLogin.TenantAsync(_client, email, Password, slug);
        Assert.Equal(HttpStatusCode.OK, login.StatusCode);
        var body = await login.Content.ReadFromJsonAsync<LoginResponse>();
        Assert.NotNull(body);
        _hosts.Remember(body.Token, slug);
        return (id, body.Token);
    }

    private async Task CreateUserAsync(string email, MemberRole role, Guid tenantId, string tenantName)
    {
        await using var scope = _factory.Services.CreateAsyncScope();
        var users = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        var db = scope.ServiceProvider.GetRequiredService<WaterFlowDbContext>();
        if (!await db.Tenants.AnyAsync(tenant => tenant.Id == tenantId))
        {
            db.Tenants.Add(TestHosts.NewTenant(tenantId, tenantName));
            await db.SaveChangesAsync();
        }

        var user = new ApplicationUser { UserName = email, Email = email, EmailConfirmed = true };
        var created = await users.CreateAsync(user, Password);
        Assert.True(created.Succeeded, string.Join(" ", created.Errors.Select(error => error.Description)));
        db.Memberships.Add(new Membership
        {
            Id = Guid.NewGuid(),
            UserId = user.Id,
            TenantId = tenantId,
            Role = role
        });
        await db.SaveChangesAsync();
    }

    private async Task<HttpResponseMessage> SendAsync(string token, object? body, HttpMethod? method = null, string path = "/service-changes")
    {
        var request = TestLogin.Authorized(token, method ?? (body is null ? HttpMethod.Get : HttpMethod.Post), path, _hosts, body);
        return await _client.SendAsync(request);
    }

    private static async Task<T> ReadAsync<T>(HttpResponseMessage response)
    {
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<T>();
        Assert.NotNull(body);
        return body;
    }

    private static async Task<string?> ReadErrorAsync(HttpResponseMessage response)
    {
        using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        return document.RootElement.GetProperty("error").GetString();
    }

    private async Task<string> SlugAsync(Guid tenantId)
    {
        await using var scope = _factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<WaterFlowDbContext>();
        return (await db.Tenants.SingleAsync(tenant => tenant.Id == tenantId)).Slug;
    }

    private async Task<List<AccountService>> LinksAsync(Guid tenantId, long locationId)
    {
        await using var scope = _factory.Services.CreateAsyncScope();
        var current = scope.ServiceProvider.GetRequiredService<CurrentTenant>();
        var db = scope.ServiceProvider.GetRequiredService<WaterFlowDbContext>();
        current.Id = tenantId;
        return await db.AccountServices.Where(link => link.ServiceLocationId == locationId).ToListAsync();
    }

    private async Task<Account> FindAccountAsync(Guid tenantId, long id)
    {
        await using var scope = _factory.Services.CreateAsyncScope();
        var current = scope.ServiceProvider.GetRequiredService<CurrentTenant>();
        var db = scope.ServiceProvider.GetRequiredService<WaterFlowDbContext>();
        current.Id = tenantId;
        return await db.Accounts.SingleAsync(account => account.Id == id);
    }

    private async Task<ServiceLocation> FindLocationAsync(Guid tenantId, long id)
    {
        await using var scope = _factory.Services.CreateAsyncScope();
        var current = scope.ServiceProvider.GetRequiredService<CurrentTenant>();
        var db = scope.ServiceProvider.GetRequiredService<WaterFlowDbContext>();
        current.Id = tenantId;
        return await db.ServiceLocations.SingleAsync(location => location.Id == id);
    }

    private async Task<int> CountAccountsAsync(Guid tenantId)
    {
        await using var scope = _factory.Services.CreateAsyncScope();
        var current = scope.ServiceProvider.GetRequiredService<CurrentTenant>();
        var db = scope.ServiceProvider.GetRequiredService<WaterFlowDbContext>();
        current.Id = tenantId;
        return await db.Accounts.CountAsync();
    }

    private async Task<int> CountLocationsAsync(Guid tenantId)
    {
        await using var scope = _factory.Services.CreateAsyncScope();
        var current = scope.ServiceProvider.GetRequiredService<CurrentTenant>();
        var db = scope.ServiceProvider.GetRequiredService<WaterFlowDbContext>();
        current.Id = tenantId;
        return await db.ServiceLocations.CountAsync();
    }

    private sealed record Seed(long AdaId, long BeaId, long FirstLocationId, long SecondLocationId);
}
