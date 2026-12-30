using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using WaterFlow.Api.Auth;
using WaterFlow.Api.Data;
using WaterFlow.Api.Directory;
using WaterFlow.Api.Identity;

namespace WaterFlow.Api.Tests;

public class ReadingIntegrationTests : IClassFixture<WaterFlowApiFactory>
{
    private const string Password = "Test-pass-1";

    private const string LocationHeader =
        "Route,LocationNumber,StreetAddress,Apn,City,State,ZipCode,LocationType,Status";

    private const string MeterHeader =
        "SerialNo,Make,Model,Size,Type,RegisterDigits,Unit,Multiplier,Status,PurchaseDate,LocationNumber,InstallDate,InstallReading";

    private const string ReadingHeader =
        "LocationNumber,ReadDate,RegisterValue,Unit,ReadType,Source,Status,Marker,ReaderNote";

    private readonly WaterFlowApiFactory _factory;
    private readonly HttpClient _client;
    private readonly TokenHosts _hosts = new();

    public ReadingIntegrationTests(WaterFlowApiFactory factory)
    {
        _factory = factory;
        _client = factory.CreateClient();
    }

    [Fact]
    public async Task CreateReading_StoresANormalIncrease()
    {
        var (tenantId, token, email) = await SignInAsync();
        var locationId = await SaveMeterAsync(token, "LOC-001", "1");
        var today = await TodayAsync(token);

        var created = await ReadBodyAsync(await PostReadingAsync(token, locationId, today, 125));

        Assert.Equal("valid", created.Status);
        Assert.Equal("screen", created.Source);
        Assert.Equal(125m, created.Usage);
        Assert.False(created.Rollover);
        Assert.Empty(created.Warnings);
        Assert.Equal(0m, created.LastRegister);

        await using var scope = _factory.Services.CreateAsyncScope();
        var current = scope.ServiceProvider.GetRequiredService<CurrentTenant>();
        var db = scope.ServiceProvider.GetRequiredService<WaterFlowDbContext>();
        current.Id = tenantId;
        var reading = await db.Readings.SingleAsync();
        Assert.Equal(email, reading.EnteredBy);
        Assert.Equal("cubic feet", reading.Unit);
        Assert.Equal(1m, reading.Multiplier);
        Assert.Equal("regular", reading.ReadType);
    }

    [Fact]
    public async Task CreateReading_WhenLowerThanTheLast_SavesItAsSuspect()
    {
        var (_, token, _) = await SignInAsync();
        var locationId = await SaveMeterAsync(token, "LOC-001", "1");
        await ImportReadingAsync(token, "LOC-001", "2026-05-15", 10777);

        var response = await PostReadingAsync(token, locationId, new DateOnly(2026, 6, 15), 6230);
        var created = await ReadBodyAsync(response);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("suspect", created.Status);
        Assert.Null(created.Usage);
        Assert.False(created.Rollover);
        var warning = Assert.Single(created.Warnings);
        Assert.Equal("lower", warning.Code);
        Assert.Equal("Lower than the last reading of 10,777.", warning.Message);
    }

    [Fact]
    public async Task CreateReading_WhenUnusuallyHigh_SavesItAsSuspect()
    {
        var (_, token, _) = await SignInAsync();
        var locationId = await SaveMeterAsync(token, "LOC-001", "1");
        await ImportReadingAsync(token, "LOC-001", "2026-01-15", 1000);
        await ImportReadingAsync(token, "LOC-001", "2026-02-15", 2000);
        await ImportReadingAsync(token, "LOC-001", "2026-03-15", 3000);
        await ImportReadingAsync(token, "LOC-001", "2026-04-15", 4000);

        var created = await ReadBodyAsync(await PostReadingAsync(token, locationId, new DateOnly(2026, 5, 15), 7000));

        Assert.Equal("suspect", created.Status);
        Assert.Equal(3000m, created.Usage);
        var warning = Assert.Single(created.Warnings);
        Assert.Equal("high", warning.Code);
        Assert.Contains("recent high of 1,000", warning.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task CreateReading_WhenTheRegisterRollsOver_SavesTheWrappedUsage()
    {
        var (_, token, _) = await SignInAsync();
        var locationId = await SaveMeterAsync(token, "LOC-001", "1");
        await ImportReadingAsync(token, "LOC-001", "2026-01-15", 990000);
        await ImportReadingAsync(token, "LOC-001", "2026-02-15", 993000);
        await ImportReadingAsync(token, "LOC-001", "2026-03-15", 996000);
        await ImportReadingAsync(token, "LOC-001", "2026-04-15", 999000);

        var created = await ReadBodyAsync(await PostReadingAsync(token, locationId, new DateOnly(2026, 5, 15), 2000));

        Assert.Equal("valid", created.Status);
        Assert.True(created.Rollover);
        Assert.Equal(3000m, created.Usage);
        Assert.Empty(created.Warnings);
    }

    [Fact]
    public async Task CreateReading_OnADayThatAlreadyHasOne_IsRejected()
    {
        var (_, token, _) = await SignInAsync();
        var locationId = await SaveMeterAsync(token, "LOC-001", "1");
        var day = new DateOnly(2026, 5, 15);
        Assert.Equal(HttpStatusCode.OK, (await PostReadingAsync(token, locationId, day, 10)).StatusCode);

        var second = await PostReadingAsync(token, locationId, day, 11);

        Assert.Equal(HttpStatusCode.Conflict, second.StatusCode);
        Assert.Equal("reading_exists", await ReadErrorAsync(second));
    }

    [Fact]
    public async Task CreateReading_InTheFuture_IsRejected()
    {
        var (_, token, _) = await SignInAsync();
        var locationId = await SaveMeterAsync(token, "LOC-001", "1");
        var today = await TodayAsync(token);

        var response = await PostReadingAsync(token, locationId, today.AddDays(1), 10);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("read_date_future", await ReadErrorAsync(response));
    }

    [Fact]
    public async Task CreateReading_WithoutAMeter_IsRejected()
    {
        var (_, token, _) = await SignInAsync();
        await UploadAsync(token, "/imports/service-locations", LocationHeader + "\n1,LOC-001,1 Main,apn,Gilroy,California,95020,house,Active\n");
        var locationId = await LocationIdAsync(token, "LOC-001");

        var response = await PostReadingAsync(token, locationId, new DateOnly(2026, 5, 15), 10);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("meter_not_installed", await ReadErrorAsync(response));
    }

    [Fact]
    public async Task RouteWalk_OrdersTheStopsAndShowsTheLastReading()
    {
        var (tenantId, token, _) = await SignInAsync();
        var second = await SaveMeterAsync(token, "LOC-002", "1");
        var first = await SaveMeterAsync(token, "LOC-001", "1");
        await SaveMeterAsync(token, "LOC-003", "2");
        await ImportReadingAsync(token, "LOC-001", "2026-11-15", 55060);
        await using (var scope = _factory.Services.CreateAsyncScope())
        {
            var current = scope.ServiceProvider.GetRequiredService<CurrentTenant>();
            var db = scope.ServiceProvider.GetRequiredService<WaterFlowDbContext>();
            current.Id = tenantId;
            (await db.ServiceLocations.SingleAsync(location => location.LocationCode == "LOC-002")).ReadSequence = 1;
            (await db.ServiceLocations.SingleAsync(location => location.LocationCode == "LOC-001")).ReadSequence = 2;
            await db.SaveChangesAsync();
        }

        var request = Authorized(token, HttpMethod.Get, "/route-walk?route=1");
        var response = await _client.SendAsync(request);
        var walk = await response.Content.ReadFromJsonAsync<RouteWalkResponse>();

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.NotNull(walk);
        Assert.Equal("1", walk.Route);
        Assert.Equal(["1", "2"], walk.Routes);
        Assert.Equal(2, walk.Stops.Count);
        Assert.Equal(second, walk.Stops[0].ServiceLocationId);
        Assert.Equal("install", walk.Stops[0].LastKind);
        Assert.Equal(0m, walk.Stops[0].LastRegister);
        Assert.Equal(first, walk.Stops[1].ServiceLocationId);
        Assert.Equal("reading", walk.Stops[1].LastKind);
        Assert.Equal(55060m, walk.Stops[1].LastRegister);
        Assert.Equal("2026-11-15", walk.Stops[1].LastReadAt);
        Assert.Equal("cubic feet", walk.Stops[1].MeterUnit);
        Assert.Equal(6, walk.Stops[1].RegisterDigits);
        Assert.Null(walk.Stops[1].EnteredToday);
    }

    [Fact]
    public async Task ReadingHistory_KeepsTheLastThreeMonths()
    {
        var (_, token, _) = await SignInAsync();
        await SaveMeterAsync(token, "LOC-001", "1");
        await SaveMeterAsync(token, "LOC-002", "1");
        var today = await TodayAsync(token);
        var inside = today.AddMonths(-3);
        var outside = inside.AddDays(-1);
        await ImportReadingAsync(token, "LOC-001", outside.ToString("yyyy-MM-dd"), 100);
        await ImportReadingAsync(token, "LOC-001", inside.ToString("yyyy-MM-dd"), 200);
        await ImportReadingAsync(token, "LOC-002", today.ToString("yyyy-MM-dd"), 300, "check the dial");

        var all = await HistoryAsync(token, null);
        Assert.Equal(2, all.Count);
        Assert.Equal("LOC-002", all[0].LocationCode);
        Assert.Equal(300m, all[0].RegisterValue);
        Assert.Equal("check the dial", all[0].ReaderNote);
        Assert.Equal(today.ToString("yyyy-MM-dd"), all[0].ReadDate);
        Assert.Equal("LOC-001", all[1].LocationCode);
        Assert.Equal(200m, all[1].RegisterValue);

        var found = await HistoryAsync(token, "loc-002");
        var only = Assert.Single(found);
        Assert.Equal("EX-LOC-002", only.SerialNo);

        var none = await HistoryAsync(token, "missing");
        Assert.Empty(none);

        var (_, reader, _) = await SignInAsync(MemberRole.Homeowner);
        var allowed = await _client.SendAsync(Authorized(reader, HttpMethod.Get, "/readings"));
        Assert.Equal(HttpStatusCode.OK, allowed.StatusCode);
    }

    [Fact]
    public async Task CycleList_ShowsOneRowPerMeterWithUsageAndUnread()
    {
        var (_, token, _) = await SignInAsync();
        await SaveMeterAsync(token, "LOC-001", "1");
        await SaveMeterAsync(token, "LOC-002", "1");
        var today = await TodayAsync(token);
        var thisMonth = new DateOnly(today.Year, today.Month, 1);
        await ImportReadingAsync(token, "LOC-001", thisMonth.AddMonths(-2).ToString("yyyy-MM-dd"), 100);
        await ImportReadingAsync(token, "LOC-001", thisMonth.AddMonths(-1).ToString("yyyy-MM-dd"), 140);
        await ImportReadingAsync(token, "LOC-001", today.ToString("yyyy-MM-dd"), 175);

        var response = await _client.SendAsync(Authorized(token, HttpMethod.Get, "/readings/cycle"));
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<ReadingCycleResponse>();
        Assert.NotNull(body);
        Assert.Equal(2, body.Rows.Count);

        var read = Assert.Single(body.Rows, row => row.LocationCode == "LOC-001");
        Assert.Equal(100m, read.Previous2Register);
        Assert.Equal(140m, read.Previous1Register);
        Assert.Equal(175m, read.CurrentRegister);
        Assert.Equal(35m, read.Usage);
        Assert.Equal("Import", read.Source);
        Assert.Equal("Read", read.Status);

        var unread = Assert.Single(body.Rows, row => row.LocationCode == "LOC-002");
        Assert.Null(unread.CurrentRegister);
        Assert.Equal("Unread", unread.Status);

        var unreadOnly = await _client.SendAsync(Authorized(token, HttpMethod.Get, "/readings/cycle?status=Unread"));
        var unreadBody = await unreadOnly.Content.ReadFromJsonAsync<ReadingCycleResponse>();
        Assert.NotNull(unreadBody);
        Assert.Equal("LOC-002", Assert.Single(unreadBody.Rows).LocationCode);

        var (_, other, _) = await SignInAsync();
        var isolated = await _client.SendAsync(Authorized(other, HttpMethod.Get, "/readings/cycle"));
        var isolatedBody = await isolated.Content.ReadFromJsonAsync<ReadingCycleResponse>();
        Assert.NotNull(isolatedBody);
        Assert.Empty(isolatedBody.Rows);
    }

    [Fact]
    public async Task CreateReading_NoAccess_DoesNotRequireADialValue()
    {
        var (_, token, _) = await SignInAsync();
        var locationId = await SaveMeterAsync(token, "LOC-001", "1");
        var today = await TodayAsync(token);

        var response = await SendJsonAsync(token, "/readings", new CreateReadingRequest(locationId, today, null, "lid buried", "route", "no_access"));
        var created = await ReadBodyAsync(response);
        Assert.Equal("no_access", created.Status);

        var cycle = await _client.SendAsync(Authorized(token, HttpMethod.Get, "/readings/cycle"));
        var body = await cycle.Content.ReadFromJsonAsync<ReadingCycleResponse>();
        Assert.NotNull(body);
        Assert.Equal("No access", Assert.Single(body.Rows).Status);
    }

    [Fact]
    public async Task RouteWalk_RequiresAWriterToSave()
    {
        var (_, writer, _) = await SignInAsync();
        await SaveMeterAsync(writer, "LOC-001", "1");
        var (_, reader, _) = await SignInAsync(MemberRole.Homeowner);

        var allowed = await _client.SendAsync(Authorized(reader, HttpMethod.Get, "/route-walk"));
        Assert.Equal(HttpStatusCode.OK, allowed.StatusCode);

        var denied = await PostReadingAsync(reader, 1, new DateOnly(2026, 5, 15), 10);
        Assert.Equal(HttpStatusCode.Forbidden, denied.StatusCode);
    }

    private async Task<DateOnly> TodayAsync(string token)
    {
        var response = await _client.SendAsync(Authorized(token, HttpMethod.Get, "/route-walk"));
        var walk = await response.Content.ReadFromJsonAsync<RouteWalkResponse>();
        Assert.NotNull(walk);
        return DateOnly.Parse(walk.ReadDate);
    }

    private async Task<long> SaveMeterAsync(string token, string code, string route)
    {
        var location = LocationHeader + $"\n{route},{code},1 Main,apn,Gilroy,California,95020,house,Active\n";
        Assert.Equal(HttpStatusCode.OK, (await UploadAsync(token, "/imports/service-locations", location)).StatusCode);
        var meter = MeterHeader + $"\nEX-{code},Zenner,ZSUR,5/8 x 3/4 in,ultrasonic,6,cubic feet,1,installed,,{code},2020-01-01,0\n";
        Assert.Equal(HttpStatusCode.OK, (await UploadAsync(token, "/imports/meters", meter)).StatusCode);
        return await LocationIdAsync(token, code);
    }

    private async Task ImportReadingAsync(string token, string code, string date, int register, string note = "")
    {
        var csv = ReadingHeader + $"\n{code},{date},{register},cubic feet,regular,import,valid,,{note}\n";
        Assert.Equal(HttpStatusCode.OK, (await UploadAsync(token, "/imports/readings", csv)).StatusCode);
    }

    private async Task<List<ReadingHistoryItem>> HistoryAsync(string token, string? query)
    {
        var path = string.IsNullOrEmpty(query) ? "/readings" : $"/readings?q={Uri.EscapeDataString(query)}";
        var response = await _client.SendAsync(Authorized(token, HttpMethod.Get, path));
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var rows = await response.Content.ReadFromJsonAsync<List<ReadingHistoryItem>>();
        Assert.NotNull(rows);
        return rows;
    }

    private async Task<long> LocationIdAsync(string token, string code)
    {
        var response = await _client.SendAsync(Authorized(token, HttpMethod.Get, "/service-locations"));
        var locations = await response.Content.ReadFromJsonAsync<List<LocationRow>>();
        Assert.NotNull(locations);
        return locations.Single(location => location.LocationCode == code).Id;
    }

    private Task<HttpResponseMessage> PostReadingAsync(string token, long locationId, DateOnly date, decimal register) =>
        SendJsonAsync(token, "/readings", new CreateReadingRequest(locationId, date, register, null, "screen"));

    private async Task<HttpResponseMessage> SendJsonAsync(string token, string path, object body)
    {
        var request = Authorized(token, HttpMethod.Post, path);
        request.Content = JsonContent.Create(body);
        return await _client.SendAsync(request);
    }

    private HttpRequestMessage Authorized(string token, HttpMethod method, string path) =>
        TestLogin.Authorized(token, method, path, _hosts);

    private async Task<HttpResponseMessage> UploadAsync(string token, string path, string csv)
    {
        var request = Authorized(token, HttpMethod.Post, path);
        var content = new MultipartFormDataContent();
        var file = new ByteArrayContent(Encoding.UTF8.GetBytes(csv));
        file.Headers.ContentType = new MediaTypeHeaderValue("text/csv");
        content.Add(file, "file", "import.csv");
        request.Content = content;
        return await _client.SendAsync(request);
    }

    private static async Task<ReadingCreated> ReadBodyAsync(HttpResponseMessage response)
    {
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<ReadingCreated>();
        Assert.NotNull(body);
        return body;
    }

    private static async Task<string?> ReadErrorAsync(HttpResponseMessage response)
    {
        using var document = await System.Text.Json.JsonDocument.ParseAsync(await response.Content.ReadAsStreamAsync());
        return document.RootElement.GetProperty("error").GetString();
    }

    private async Task<(Guid TenantId, string Token, string Email)> SignInAsync(MemberRole role = MemberRole.BillingClerk)
    {
        var tenantId = Guid.NewGuid();
        var email = $"read-{Guid.NewGuid():N}@example.com";
        await CreateUserAsync(email, role, tenantId, $"Read {tenantId:N}");
        var slug = TestHosts.SlugFor(tenantId);
        var login = await TestLogin.TenantAsync(_client, email, Password, slug);
        Assert.Equal(HttpStatusCode.OK, login.StatusCode);
        var body = await login.Content.ReadFromJsonAsync<LoginResponse>();
        Assert.NotNull(body);
        _hosts.Remember(body.Token, slug);
        return (tenantId, body.Token, email);
    }

    private async Task CreateUserAsync(string email, MemberRole role, Guid tenantId, string tenantName)
    {
        await using var scope = _factory.Services.CreateAsyncScope();
        var users = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        var db = scope.ServiceProvider.GetRequiredService<WaterFlowDbContext>();
        db.Tenants.Add(TestHosts.NewTenant(tenantId, tenantName));
        await db.SaveChangesAsync();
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

    private sealed record LocationRow(long Id, string LocationCode);
}
