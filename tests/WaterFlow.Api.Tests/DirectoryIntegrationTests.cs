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

public class DirectoryIntegrationTests : IClassFixture<WaterFlowApiFactory>
{
    private const string Password = "Test-pass-1";

    private readonly WaterFlowApiFactory _factory;
    private readonly HttpClient _client;
    private readonly TokenHosts _hosts = new();

    public DirectoryIntegrationTests(WaterFlowApiFactory factory)
    {
        _factory = factory;
        _client = factory.CreateClient();
    }

    [Fact]
    public async Task ListAccounts_SearchesByNumberNameAndAddress()
    {
        var (tenantId, token) = await SignInAsync();
        await SeedAsync(tenantId);

        var all = await ReadAsync<AccountListItem[]>(await SendAsync(HttpMethod.Get, "/accounts", token));
        Assert.Equal(["NA-1", "NA-2"], all.Select(row => row.AccountNumber).ToArray());

        var byNumber = await ReadAsync<AccountListItem[]>(await SendAsync(HttpMethod.Get, "/accounts?q=na-1", token));
        Assert.Equal("NA-1", Assert.Single(byNumber).AccountNumber);

        var byName = await ReadAsync<AccountListItem[]>(await SendAsync(HttpMethod.Get, "/accounts?q=BEA", token));
        Assert.Equal("Bea", Assert.Single(byName).Name);

        var byStreet = await ReadAsync<AccountListItem[]>(await SendAsync(HttpMethod.Get, "/accounts?q=oak", token));
        Assert.Equal("NA-2", Assert.Single(byStreet).AccountNumber);

        var byCity = await ReadAsync<AccountListItem[]>(await SendAsync(HttpMethod.Get, "/accounts?q=gilroy", token));
        Assert.Equal(["NA-1", "NA-2"], byCity.Select(row => row.AccountNumber).ToArray());

        var padded = await ReadAsync<AccountListItem[]>(await SendAsync(HttpMethod.Get, "/accounts?q=%20%20ada%20", token));
        Assert.Equal("Ada", Assert.Single(padded).Name);

        var phone = await ReadAsync<AccountListItem[]>(await SendAsync(HttpMethod.Get, "/accounts?q=555-0100", token));
        Assert.Empty(phone);

        var byServiceStreet = await ReadAsync<AccountListItem[]>(
            await SendAsync(HttpMethod.Get, "/accounts?q=11%20river", token));
        Assert.Equal("NA-1", Assert.Single(byServiceStreet).AccountNumber);
    }

    [Fact]
    public async Task ListAccounts_ShowsCurrentLocationTypeAndMeter()
    {
        var (tenantId, token) = await SignInAsync();
        var seed = await SeedAsync(tenantId);
        await SeedMetersAsync(tenantId, seed.FirstLocationId, seed.SecondLocationId);

        var all = await ReadAsync<AccountListItem[]>(await SendAsync(HttpMethod.Get, "/accounts", token));
        var ada = Assert.Single(all, row => row.AccountNumber == "NA-1");
        var adaLocation = Assert.Single(ada.CurrentLocations);
        Assert.Equal("LOC-2", adaLocation.LocationCode);
        Assert.Equal("11 River", adaLocation.StreetAddress);
        Assert.Equal("house", adaLocation.LocationType);
        Assert.Equal("EX-10076", adaLocation.MeterSerial);

        var bea = Assert.Single(all, row => row.AccountNumber == "NA-2");
        var beaLocation = Assert.Single(bea.CurrentLocations);
        Assert.Equal("LOC-1", beaLocation.LocationCode);
        Assert.Equal("EX-10001", beaLocation.MeterSerial);
    }

    [Fact]
    public async Task ListAccounts_FiltersByStatus()
    {
        var (tenantId, token) = await SignInAsync();
        await SeedAsync(tenantId);
        await SeedClosedAccountAsync(tenantId);

        var active = await ReadAsync<AccountListItem[]>(
            await SendAsync(HttpMethod.Get, "/accounts?status=Active", token));
        Assert.Equal(["NA-1", "NA-2"], active.Select(row => row.AccountNumber).ToArray());

        var closed = await ReadAsync<AccountListItem[]>(
            await SendAsync(HttpMethod.Get, "/accounts?status=closed", token));
        Assert.Equal("NA-9", Assert.Single(closed).AccountNumber);

        var all = await ReadAsync<AccountListItem[]>(
            await SendAsync(HttpMethod.Get, "/accounts?status=all", token));
        Assert.Equal(3, all.Length);
    }

    [Fact]
    public async Task CreateAccount_SavesAndRejectsBlankAndDuplicate()
    {
        var (tenantId, token) = await SignInAsync();
        await SeedAsync(tenantId);

        var blank = await SendAsync(HttpMethod.Post, "/accounts", token, SampleAccount(number: " ", name: " "));
        Assert.Equal(HttpStatusCode.BadRequest, blank.StatusCode);
        Assert.Equal("invalid_account", await ReadErrorAsync(blank));

        var createdResponse = await SendAsync(
            HttpMethod.Post,
            "/accounts",
            token,
            SampleAccount(number: "NA-3", name: "Cal", status: null));
        Assert.Equal(HttpStatusCode.Created, createdResponse.StatusCode);
        var created = await createdResponse.Content.ReadFromJsonAsync<AccountDetailResponse>();
        Assert.NotNull(created);
        Assert.Equal("NA-3", created.AccountNumber);
        Assert.Equal("Cal", created.Name);
        Assert.Equal("Active", created.Status);
        Assert.Empty(created.Locations);

        var duplicate = await SendAsync(HttpMethod.Post, "/accounts", token, SampleAccount(number: "na-3", name: "Other"));
        Assert.Equal(HttpStatusCode.Conflict, duplicate.StatusCode);
        Assert.Equal("account_number_in_use", await ReadErrorAsync(duplicate));

        var (_, board) = await SignInAsync(MemberRole.Board, tenantId, "Board");
        var boardCreate = await SendAsync(HttpMethod.Post, "/accounts", board, SampleAccount(number: "NA-4", name: "Dee"));
        Assert.Equal(HttpStatusCode.Forbidden, boardCreate.StatusCode);

        var (_, other) = await SignInAsync();
        var isolated = await ReadAsync<AccountListItem[]>(await SendAsync(HttpMethod.Get, "/accounts?q=na-3", other));
        Assert.Empty(isolated);
    }

    [Fact]
    public async Task ListMeters_ShowsTheOpenInstallationAndSearches()
    {
        var (tenantId, token) = await SignInAsync();
        var seed = await SeedAsync(tenantId);
        await SeedMetersAsync(tenantId, seed.FirstLocationId, seed.SecondLocationId);

        var all = await ReadAsync<MeterListItem[]>(await SendAsync(HttpMethod.Get, "/meters", token));
        Assert.Equal(["EX-10001", "EX-10002", "EX-10076", "EX-19001"], all.Select(row => row.SerialNo).ToArray());

        var installed = all[0];
        Assert.Equal("Zenner", installed.Make);
        Assert.Equal("ZSUR", installed.Model);
        Assert.Equal("5/8 x 3/4 in", installed.Size);
        Assert.Equal("installed", installed.Status);
        Assert.Equal(seed.FirstLocationId, installed.ServiceLocationId);
        Assert.Equal("LOC-1", installed.LocationCode);
        Assert.Equal("10 River", installed.StreetAddress);
        Assert.Equal("Gilroy", installed.City);

        Assert.Equal("removed", all[1].Status);
        Assert.Null(all[1].ServiceLocationId);
        Assert.Null(all[1].LocationCode);

        Assert.Equal("2 in", all[2].Size);
        Assert.Equal(seed.SecondLocationId, all[2].ServiceLocationId);
        Assert.Equal("11 River", all[2].StreetAddress);
        Assert.Equal("B", all[2].Unit);

        Assert.Equal("in stock", all[3].Status);
        Assert.Null(all[3].ServiceLocationId);

        var bySerial = await ReadAsync<MeterListItem[]>(await SendAsync(HttpMethod.Get, "/meters?q=ex-10076", token));
        Assert.Equal("EX-10076", Assert.Single(bySerial).SerialNo);

        var bySize = await ReadAsync<MeterListItem[]>(await SendAsync(HttpMethod.Get, "/meters?q=2%20in", token));
        Assert.Equal("EX-10076", Assert.Single(bySize).SerialNo);

        var byStreet = await ReadAsync<MeterListItem[]>(await SendAsync(HttpMethod.Get, "/meters?q=10%20river", token));
        Assert.Equal("EX-10001", Assert.Single(byStreet).SerialNo);

        var byLocation = await ReadAsync<MeterListItem[]>(await SendAsync(HttpMethod.Get, "/meters?q=loc-2", token));
        Assert.Equal("EX-10076", Assert.Single(byLocation).SerialNo);

        var byStock = await ReadAsync<MeterListItem[]>(await SendAsync(HttpMethod.Get, "/meters?q=%20stock%20", token));
        Assert.Equal("EX-19001", Assert.Single(byStock).SerialNo);

        var (otherTenant, _) = await SignInAsync();
        await SeedSpareMeterAsync(otherTenant);
        var still = await ReadAsync<MeterListItem[]>(await SendAsync(HttpMethod.Get, "/meters", token));
        Assert.Equal(4, still.Length);
    }

    [Fact]
    public async Task GetAccount_ListsLinkedLocations()
    {
        var (tenantId, token) = await SignInAsync();
        var seed = await SeedAsync(tenantId);

        var account = await ReadAsync<AccountDetailResponse>(
            await SendAsync(HttpMethod.Get, $"/accounts/{seed.AdaId}", token));

        Assert.Equal("Ada", account.Name);
        Assert.Equal(2, account.Locations.Count);
        Assert.Equal("LOC-2", account.Locations[0].LocationCode);
        Assert.Null(account.Locations[0].EndDate);
        Assert.Equal(5m, account.Locations[0].StartReading);
        Assert.Null(account.Locations[0].PreviousAccount);
        Assert.Equal("LOC-1", account.Locations[1].LocationCode);
        Assert.Equal(new DateOnly(2026, 6, 1), account.Locations[1].EndDate);
        Assert.Equal("10 River", account.Locations[1].StreetAddress);
        Assert.Equal(10m, account.Locations[1].StartReading);
        Assert.Equal(40m, account.Locations[1].EndReading);
        var next = account.Locations[1].NextAccount;
        Assert.NotNull(next);
        Assert.Equal("NA-2", next.AccountNumber);
        Assert.Equal("Bea", next.Name);
    }

    [Fact]
    public async Task UpdateAccount_SavesEdits_RejectsBlankAndDuplicate()
    {
        var (tenantId, token) = await SignInAsync();
        var seed = await SeedAsync(tenantId);

        var blank = await SendAsync(HttpMethod.Put, $"/accounts/{seed.AdaId}", token, SampleAccount(name: "  "));
        Assert.Equal(HttpStatusCode.BadRequest, blank.StatusCode);
        Assert.Equal("invalid_account", await ReadErrorAsync(blank));
        Assert.Equal("Ada", (await FindAccountAsync(tenantId, seed.AdaId)).Name);

        var saved = await ReadAsync<AccountDetailResponse>(await SendAsync(
            HttpMethod.Put,
            $"/accounts/{seed.AdaId}",
            token,
            SampleAccount(
                number: "NA-1B",
                name: "Ada Lovelace",
                accountType: "residential",
                address: "",
                city: "San Martin",
                state: "",
                zip: "95046",
                phone: "555-0199",
                email: "ada@example.com",
                billing: "email",
                status: "Inactive",
                opened: new DateOnly(2026, 3, 1),
                closed: new DateOnly(2026, 12, 31))));

        Assert.Equal("NA-1B", saved.AccountNumber);
        Assert.Equal("Ada Lovelace", saved.Name);
        Assert.Equal("residential", saved.AccountType);
        Assert.Null(saved.MailingAddress);
        Assert.Equal("San Martin", saved.MailingCity);
        Assert.Null(saved.MailingState);
        Assert.Equal("95046", saved.MailingZip);
        Assert.Equal("555-0199", saved.Phone);
        Assert.Equal("ada@example.com", saved.Email);
        Assert.Equal("email", saved.BillingPreference);
        Assert.Equal("Inactive", saved.Status);
        Assert.Equal(new DateOnly(2026, 3, 1), saved.OpenedDate);
        Assert.Equal(new DateOnly(2026, 12, 31), saved.ClosedDate);
        Assert.Equal(2, saved.Locations.Count);

        var conflict = await SendAsync(
            HttpMethod.Put,
            $"/accounts/{seed.AdaId}",
            token,
            SampleAccount(number: "na-2", name: "Ada Lovelace"));
        Assert.Equal(HttpStatusCode.Conflict, conflict.StatusCode);
        Assert.Equal("account_number_in_use", await ReadErrorAsync(conflict));
        Assert.Equal("NA-1B", (await FindAccountAsync(tenantId, seed.AdaId)).AccountNumber);
    }

    [Fact]
    public async Task ListServiceLocations_SearchesByNumberNameAndAddress()
    {
        var (tenantId, token) = await SignInAsync();
        await SeedAsync(tenantId);

        var all = await ReadAsync<ServiceLocationListItem[]>(
            await SendAsync(HttpMethod.Get, "/service-locations", token));
        Assert.Equal(["LOC-1", "LOC-2"], all.Select(row => row.LocationCode).ToArray());
        Assert.Equal("Bea", all[0].AccountName);
        Assert.Equal("Ada", all[1].AccountName);

        var byNumber = await ReadAsync<ServiceLocationListItem[]>(
            await SendAsync(HttpMethod.Get, "/service-locations?q=loc-2", token));
        Assert.Equal("LOC-2", Assert.Single(byNumber).LocationCode);

        var byPayer = await ReadAsync<ServiceLocationListItem[]>(
            await SendAsync(HttpMethod.Get, "/service-locations?q=bea", token));
        Assert.Equal("LOC-1", Assert.Single(byPayer).LocationCode);

        var pastPayer = await ReadAsync<ServiceLocationListItem[]>(
            await SendAsync(HttpMethod.Get, "/service-locations?q=ada", token));
        Assert.Equal("LOC-2", Assert.Single(pastPayer).LocationCode);

        var byAccountNumber = await ReadAsync<ServiceLocationListItem[]>(
            await SendAsync(HttpMethod.Get, "/service-locations?q=NA-2", token));
        Assert.Equal("LOC-1", Assert.Single(byAccountNumber).LocationCode);

        var byStreet = await ReadAsync<ServiceLocationListItem[]>(
            await SendAsync(HttpMethod.Get, "/service-locations?q=11%20river", token));
        var match = Assert.Single(byStreet);
        Assert.Equal("LOC-2", match.LocationCode);
        Assert.Equal("B", match.Unit);

        var byCity = await ReadAsync<ServiceLocationListItem[]>(
            await SendAsync(HttpMethod.Get, "/service-locations?q=gilroy", token));
        Assert.Equal(2, byCity.Length);
    }

    [Fact]
    public async Task GetServiceLocation_ShowsCurrentPayerAndPastAccounts()
    {
        var (tenantId, token) = await SignInAsync();
        var seed = await SeedAsync(tenantId);

        var first = await ReadAsync<ServiceLocationDetailResponse>(
            await SendAsync(HttpMethod.Get, $"/service-locations/{seed.FirstLocationId}", token));
        Assert.NotNull(first.CurrentAccount);
        Assert.Equal("NA-2", first.CurrentAccount.AccountNumber);
        Assert.Equal("Bea", first.CurrentAccount.Name);
        Assert.Null(first.CurrentAccount.EndDate);
        Assert.Equal(new DateOnly(2026, 6, 1), first.CurrentAccount.StartDate);
        Assert.Equal(40m, first.CurrentAccount.StartReading);
        var past = Assert.Single(first.PastAccounts);
        Assert.Equal("NA-1", past.AccountNumber);
        Assert.Equal(new DateOnly(2026, 6, 1), past.EndDate);
        Assert.Equal(10m, past.StartReading);
        Assert.Equal(40m, past.EndReading);
        Assert.Empty(first.MeterInstallations);

        var second = await ReadAsync<ServiceLocationDetailResponse>(
            await SendAsync(HttpMethod.Get, $"/service-locations/{seed.SecondLocationId}", token));
        Assert.NotNull(second.CurrentAccount);
        Assert.Equal("Ada", second.CurrentAccount.Name);
        Assert.Empty(second.PastAccounts);
        Assert.Empty(second.MeterInstallations);
    }

    [Fact]
    public async Task GetServiceLocation_ShowsMeterInstallationHistory()
    {
        var (tenantId, token) = await SignInAsync();
        var seed = await SeedAsync(tenantId);
        await SeedMetersAsync(tenantId, seed.FirstLocationId, seed.SecondLocationId);

        var first = await ReadAsync<ServiceLocationDetailResponse>(
            await SendAsync(HttpMethod.Get, $"/service-locations/{seed.FirstLocationId}", token));
        Assert.Equal(2, first.MeterInstallations.Count);
        Assert.Equal("EX-10001", first.MeterInstallations[0].SerialNo);
        Assert.Null(first.MeterInstallations[0].EndAt);
        Assert.Equal(0m, first.MeterInstallations[0].InstallReading);
        Assert.Equal("EX-10002", first.MeterInstallations[1].SerialNo);
        Assert.NotNull(first.MeterInstallations[1].EndAt);
        Assert.Equal(100m, first.MeterInstallations[1].FinalReading);
    }

    [Fact]
    public async Task UpdateServiceLocation_SavesEdits_RejectsBlankAndDuplicate()
    {
        var (tenantId, token) = await SignInAsync();
        var seed = await SeedAsync(tenantId);

        var blank = await SendAsync(
            HttpMethod.Put,
            $"/service-locations/{seed.FirstLocationId}",
            token,
            SampleLocation(locationType: " "));
        Assert.Equal(HttpStatusCode.BadRequest, blank.StatusCode);
        Assert.Equal("invalid_location", await ReadErrorAsync(blank));
        Assert.Equal("house", (await FindLocationAsync(tenantId, seed.FirstLocationId)).LocationType);

        var saved = await ReadAsync<ServiceLocationDetailResponse>(await SendAsync(
            HttpMethod.Put,
            $"/service-locations/{seed.FirstLocationId}",
            token,
            SampleLocation(
                number: "LOC-1",
                locationType: "commercial",
                status: "Inactive",
                address: "12 River",
                unit: "A",
                city: "Morgan Hill",
                state: "California",
                zip: "95037",
                apn: "123",
                route: "4")));

        Assert.Equal("commercial", saved.LocationType);
        Assert.Equal("Inactive", saved.Status);
        Assert.Equal("12 River", saved.StreetAddress);
        Assert.Equal("A", saved.Unit);
        Assert.Equal("Morgan Hill", saved.City);
        Assert.Equal("123", saved.Apn);
        Assert.Equal("4", saved.Route);
        Assert.Equal("Bea", saved.CurrentAccount?.Name);
        Assert.Single(saved.PastAccounts);

        var stored = await FindLocationAsync(tenantId, seed.FirstLocationId);
        Assert.Equal(37.006m, stored.Latitude);

        var conflict = await SendAsync(
            HttpMethod.Put,
            $"/service-locations/{seed.FirstLocationId}",
            token,
            SampleLocation(number: "loc-2"));
        Assert.Equal(HttpStatusCode.Conflict, conflict.StatusCode);
        Assert.Equal("location_number_in_use", await ReadErrorAsync(conflict));
        Assert.Equal("LOC-1", (await FindLocationAsync(tenantId, seed.FirstLocationId)).LocationCode);
    }

    [Fact]
    public async Task Reader_CanView_AndCannotEdit()
    {
        var (tenantId, _) = await SignInAsync();
        var seed = await SeedAsync(tenantId);
        var (_, reader) = await SignInAsync(MemberRole.Homeowner, tenantId, "Reader");

        var accounts = await SendAsync(HttpMethod.Get, "/accounts", reader);
        Assert.Equal(HttpStatusCode.OK, accounts.StatusCode);
        var location = await SendAsync(HttpMethod.Get, $"/service-locations/{seed.FirstLocationId}", reader);
        Assert.Equal(HttpStatusCode.OK, location.StatusCode);

        var accountEdit = await SendAsync(HttpMethod.Put, $"/accounts/{seed.AdaId}", reader, SampleAccount(name: "Changed"));
        Assert.Equal(HttpStatusCode.Forbidden, accountEdit.StatusCode);
        var accountCreate = await SendAsync(HttpMethod.Post, "/accounts", reader, SampleAccount(number: "NA-8", name: "Eve"));
        Assert.Equal(HttpStatusCode.Forbidden, accountCreate.StatusCode);
        var locationEdit = await SendAsync(
            HttpMethod.Put,
            $"/service-locations/{seed.FirstLocationId}",
            reader,
            SampleLocation(locationType: "changed"));
        Assert.Equal(HttpStatusCode.Forbidden, locationEdit.StatusCode);

        Assert.Equal("Ada", (await FindAccountAsync(tenantId, seed.AdaId)).Name);
        Assert.Equal("house", (await FindLocationAsync(tenantId, seed.FirstLocationId)).LocationType);
    }

    [Fact]
    public async Task OtherTenant_CannotReadOrEdit()
    {
        var (tenantId, _) = await SignInAsync();
        var seed = await SeedAsync(tenantId);
        var (_, other) = await SignInAsync();

        var list = await ReadAsync<AccountListItem[]>(await SendAsync(HttpMethod.Get, "/accounts?q=ada", other));
        Assert.Empty(list);

        var account = await SendAsync(HttpMethod.Get, $"/accounts/{seed.AdaId}", other);
        Assert.Equal(HttpStatusCode.NotFound, account.StatusCode);
        var edit = await SendAsync(HttpMethod.Put, $"/accounts/{seed.AdaId}", other, SampleAccount(name: "Stolen"));
        Assert.Equal(HttpStatusCode.NotFound, edit.StatusCode);

        var location = await SendAsync(HttpMethod.Get, $"/service-locations/{seed.FirstLocationId}", other);
        Assert.Equal(HttpStatusCode.NotFound, location.StatusCode);

        Assert.Equal("Ada", (await FindAccountAsync(tenantId, seed.AdaId)).Name);
    }

    [Fact]
    public async Task Anonymous_IsUnauthorized()
    {
        var accounts = await _client.GetAsync("/accounts");
        var locations = await _client.GetAsync("/service-locations");
        var edit = await _client.PutAsJsonAsync("/accounts/1", SampleAccount());

        Assert.Equal(HttpStatusCode.Unauthorized, accounts.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, locations.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, edit.StatusCode);
    }

    private static UpdateAccountRequest SampleAccount(
        string? number = "NA-1",
        string? name = "Ada",
        string? accountType = null,
        string? address = "1 Main",
        string? city = "Gilroy",
        string? state = "California",
        string? zip = "95020",
        string? phone = "555-0100",
        string? email = null,
        string? billing = null,
        string? status = "Active",
        DateOnly? opened = null,
        DateOnly? closed = null) =>
        new(number, name, accountType, address, city, state, zip, phone, email, billing, status, opened, closed);

    private static UpdateServiceLocationRequest SampleLocation(
        string? number = "LOC-1",
        string? locationType = "house",
        string? status = "Active",
        string? address = "10 River",
        string? unit = null,
        string? city = "Gilroy",
        string? state = "California",
        string? zip = "95020",
        string? apn = null,
        string? route = "1") =>
        new(number, locationType, status, address, unit, city, state, zip, apn, route);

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
            MailingAddress = "1 Main",
            MailingCity = "Gilroy",
            MailingState = "California",
            MailingZip = "95020",
            Phone = "555-0100",
            Status = "Active",
            OpenedDate = new DateOnly(2026, 1, 1)
        };
        var bea = new Account
        {
            TenantId = tenantId,
            AccountNumber = "NA-2",
            Name = "Bea",
            MailingAddress = "2 Oak",
            MailingCity = "Hollister",
            Status = "Active"
        };
        var first = new ServiceLocation
        {
            TenantId = tenantId,
            LocationCode = "LOC-1",
            LocationType = "house",
            Status = "Active",
            StreetAddress = "10 River",
            City = "Gilroy",
            State = "California",
            Zip = "95020",
            Route = "1",
            Latitude = 37.006m
        };
        var second = new ServiceLocation
        {
            TenantId = tenantId,
            LocationCode = "LOC-2",
            LocationType = "house",
            Status = "Active",
            StreetAddress = "11 River",
            Unit = "B",
            City = "Gilroy",
            State = "California",
            Zip = "95020"
        };
        db.AddRange(ada, bea, first, second);
        await db.SaveChangesAsync();

        db.AccountServices.AddRange(
            new AccountService
            {
                TenantId = tenantId,
                AccountId = ada.Id,
                ServiceLocationId = first.Id,
                StartDate = new DateOnly(2026, 1, 1),
                StartReading = 10,
                EndDate = new DateOnly(2026, 6, 1),
                EndReading = 40
            },
            new AccountService
            {
                TenantId = tenantId,
                AccountId = bea.Id,
                ServiceLocationId = first.Id,
                StartDate = new DateOnly(2026, 6, 1),
                StartReading = 40
            },
            new AccountService
            {
                TenantId = tenantId,
                AccountId = ada.Id,
                ServiceLocationId = second.Id,
                StartDate = new DateOnly(2026, 2, 1),
                StartReading = 5
            });
        await db.SaveChangesAsync();
        return new Seed(ada.Id, bea.Id, first.Id, second.Id);
    }

    private async Task SeedMetersAsync(Guid tenantId, long firstLocationId, long secondLocationId)
    {
        await using var scope = _factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<WaterFlowDbContext>();
        var installed = SampleMeter(tenantId, "EX-10001", "5/8 x 3/4 in", "installed");
        var removed = SampleMeter(tenantId, "EX-10002", "5/8 x 3/4 in", "removed");
        var large = SampleMeter(tenantId, "EX-10076", "2 in", "installed");
        var spare = SampleMeter(tenantId, "EX-19001", "5/8 x 3/4 in", "in stock");
        db.Meters.AddRange(installed, removed, large, spare);
        await db.SaveChangesAsync();

        db.MeterInstallations.AddRange(
            new MeterInstallation
            {
                TenantId = tenantId,
                MeterId = installed.Id,
                ServiceLocationId = firstLocationId,
                StartAt = new DateTimeOffset(2027, 1, 1, 8, 0, 0, TimeSpan.Zero),
                InstallReading = 0
            },
            new MeterInstallation
            {
                TenantId = tenantId,
                MeterId = removed.Id,
                ServiceLocationId = firstLocationId,
                StartAt = new DateTimeOffset(2026, 1, 1, 8, 0, 0, TimeSpan.Zero),
                EndAt = new DateTimeOffset(2026, 6, 1, 7, 0, 0, TimeSpan.Zero),
                InstallReading = 0,
                FinalReading = 100
            },
            new MeterInstallation
            {
                TenantId = tenantId,
                MeterId = large.Id,
                ServiceLocationId = secondLocationId,
                StartAt = new DateTimeOffset(2027, 1, 1, 8, 0, 0, TimeSpan.Zero),
                InstallReading = 0
            });
        await db.SaveChangesAsync();
    }

    private async Task SeedSpareMeterAsync(Guid tenantId)
    {
        await using var scope = _factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<WaterFlowDbContext>();
        db.Meters.Add(SampleMeter(tenantId, "EX-19001", "5/8 x 3/4 in", "in stock"));
        await db.SaveChangesAsync();
    }

    private async Task SeedClosedAccountAsync(Guid tenantId)
    {
        await using var scope = _factory.Services.CreateAsyncScope();
        var current = scope.ServiceProvider.GetRequiredService<CurrentTenant>();
        var db = scope.ServiceProvider.GetRequiredService<WaterFlowDbContext>();
        current.Id = tenantId;
        db.Accounts.Add(new Account
        {
            TenantId = tenantId,
            AccountNumber = "NA-9",
            Name = "Former",
            Status = "Closed",
            ClosedDate = new DateOnly(2026, 6, 1)
        });
        await db.SaveChangesAsync();
    }

    private static Meter SampleMeter(Guid tenantId, string serial, string size, string status) =>
        new()
        {
            TenantId = tenantId,
            Make = "Zenner",
            Model = "ZSUR",
            Size = size,
            Type = "ultrasonic",
            SerialNo = serial,
            SerialNoNormalized = serial,
            RegisterDigits = size == "2 in" ? 6 : 7,
            Unit = "gallons",
            Multiplier = size == "2 in" ? 10 : 1,
            Status = status
        };

    private async Task<(Guid TenantId, string Token)> SignInAsync(
        MemberRole role = MemberRole.BillingClerk,
        Guid? tenantId = null,
        string? tenantName = null)
    {
        var id = tenantId ?? Guid.NewGuid();
        var name = tenantName ?? $"Directory {id:N}";
        var email = $"directory-{Guid.NewGuid():N}@example.com";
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

    private async Task<HttpResponseMessage> SendAsync(HttpMethod method, string path, string token, object? body = null)
    {
        var request = TestLogin.Authorized(token, method, path, _hosts, body);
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

    private sealed record Seed(long AdaId, long BeaId, long FirstLocationId, long SecondLocationId);
}
