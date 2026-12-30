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

public class BillingIntegrationTests : IClassFixture<WaterFlowApiFactory>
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

    public BillingIntegrationTests(WaterFlowApiFactory factory)
    {
        _factory = factory;
        _client = factory.CreateClient();
    }

    [Fact]
    public async Task Cycles_CountLocationsWithReadingsAndStayOpen()
    {
        var (_, token) = await SignInAsync(MemberRole.Operator);
        await SaveMeterAsync(token, "LOC-001");
        await SaveMeterAsync(token, "LOC-002");
        var today = PacificClock.Today();
        var previous = new DateOnly(today.Year, today.Month, 1).AddMonths(-1);
        await ImportReadingAsync(token, "LOC-001", today.ToString("yyyy-MM-dd"), 100);
        await ImportReadingAsync(token, "LOC-002", previous.ToString("yyyy-MM-dd"), 80);

        var cycles = await ReadAsync<BillingCycleResponse[]>(token, "/billing/cycles");
        Assert.Equal(2, cycles.Length);
        Assert.Equal(CycleName(today), cycles[0].Name);
        Assert.Equal("1 of 2", cycles[0].ReadingsReady);
        Assert.Equal("Open", cycles[0].Status);
        Assert.Null(cycles[0].Invoices);
        Assert.Equal(CycleName(previous), cycles[1].Name);
        Assert.Equal("1 of 2", cycles[1].ReadingsReady);

        var invoices = await ReadAsync<object[]>(token, "/billing/invoices");
        var payments = await ReadAsync<object[]>(token, "/billing/payments");
        var delinquencies = await ReadAsync<object[]>(token, "/billing/delinquencies");
        Assert.Empty(invoices);
        Assert.Empty(payments);
        Assert.Empty(delinquencies);

        var (_, other) = await SignInAsync(MemberRole.Operator);
        var isolated = await ReadAsync<BillingCycleResponse[]>(other, "/billing/cycles");
        Assert.Equal(CycleName(today), Assert.Single(isolated).Name);
        Assert.Equal("0 of 0", isolated[0].ReadingsReady);
    }

    [Fact]
    public async Task Rates_AreNewAveOnly_AndRolesAreEnforced()
    {
        var newAve = Guid.NewGuid();
        var (newAveId, operatorToken) = await SignInAsync(MemberRole.Operator, newAve, "newave", "New Avenue");
        var rates = await ReadAsync<BillingRateResponse[]>(operatorToken, "/billing/rates");
        Assert.Equal(
            ["Lot fixed fee", "Special assessment", "Tier One", "Tier Two", "Late fee"],
            rates.Select(rate => rate.Item).ToArray());
        Assert.Equal("$100 per lot per month", rates[0].Amount);
        Assert.Equal("Up to 70 units, $4.50 per unit", rates[2].Amount);
        Assert.Equal("71 units and above, $6.00 per unit", rates[3].Amount);
        Assert.Null(rates[4].Amount);
        Assert.All(rates, rate => Assert.Null(rate.Effective));

        var (_, other) = await SignInAsync(MemberRole.Operator);
        Assert.Empty(await ReadAsync<BillingRateResponse[]>(other, "/billing/rates"));

        var (_, board) = await SignInAsync(MemberRole.Board, newAveId, "newave", "New Avenue");
        Assert.Equal(HttpStatusCode.OK, (await SendAsync(board, HttpMethod.Get, "/billing/cycles")).StatusCode);

        var (_, clerk) = await SignInAsync(MemberRole.BillingClerk, newAveId, "newave", "New Avenue");
        Assert.Equal(HttpStatusCode.OK, (await SendAsync(clerk, HttpMethod.Get, "/billing/invoices")).StatusCode);

        var (_, homeowner) = await SignInAsync(MemberRole.Homeowner);
        Assert.Equal(HttpStatusCode.Forbidden, (await SendAsync(homeowner, HttpMethod.Get, "/billing/cycles")).StatusCode);
    }

    private static string CycleName(DateOnly date) =>
        new DateOnly(date.Year, date.Month, 1).ToString("MMMM yyyy", System.Globalization.CultureInfo.GetCultureInfo("en-US"));

    private async Task<T> ReadAsync<T>(string token, string path)
    {
        var response = await SendAsync(token, HttpMethod.Get, path);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<T>();
        Assert.NotNull(body);
        return body;
    }

    private async Task SaveMeterAsync(string token, string code)
    {
        var location = LocationHeader + $"\n1,{code},1 Main,apn,Gilroy,California,95020,house,Active\n";
        Assert.Equal(HttpStatusCode.OK, (await UploadAsync(token, "/imports/service-locations", location)).StatusCode);
        var meter = MeterHeader + $"\nEX-{code},Zenner,ZSUR,5/8 x 3/4 in,ultrasonic,6,cubic feet,1,installed,,{code},2020-01-01,0\n";
        Assert.Equal(HttpStatusCode.OK, (await UploadAsync(token, "/imports/meters", meter)).StatusCode);
    }

    private async Task ImportReadingAsync(string token, string code, string date, int register)
    {
        var csv = ReadingHeader + $"\n{code},{date},{register},cubic feet,regular,import,valid,,\n";
        Assert.Equal(HttpStatusCode.OK, (await UploadAsync(token, "/imports/readings", csv)).StatusCode);
    }

    private async Task<(Guid TenantId, string Token)> SignInAsync(
        MemberRole role,
        Guid? tenantId = null,
        string? slug = null,
        string? name = null)
    {
        var id = tenantId ?? Guid.NewGuid();
        var email = $"bill-{Guid.NewGuid():N}@example.com";
        await CreateUserAsync(email, role, id, name ?? $"Billing {id:N}", slug);
        var hostSlug = slug ?? TestHosts.SlugFor(id);
        var login = await TestLogin.TenantAsync(_client, email, Password, hostSlug);
        Assert.Equal(HttpStatusCode.OK, login.StatusCode);
        var body = await login.Content.ReadFromJsonAsync<LoginResponse>();
        Assert.NotNull(body);
        _hosts.Remember(body.Token, hostSlug);
        return (id, body.Token);
    }

    private async Task CreateUserAsync(string email, MemberRole role, Guid tenantId, string tenantName, string? slug)
    {
        await using var scope = _factory.Services.CreateAsyncScope();
        var users = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        var db = scope.ServiceProvider.GetRequiredService<WaterFlowDbContext>();
        if (!await db.Tenants.AnyAsync(tenant => tenant.Id == tenantId))
        {
            db.Tenants.Add(TestHosts.NewTenant(tenantId, tenantName, slug));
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

    private Task<HttpResponseMessage> SendAsync(string token, HttpMethod method, string path) =>
        _client.SendAsync(TestLogin.Authorized(token, method, path, _hosts));

    private async Task<HttpResponseMessage> UploadAsync(string token, string path, string csv)
    {
        var request = TestLogin.Authorized(token, HttpMethod.Post, path, _hosts);
        var content = new MultipartFormDataContent();
        var file = new ByteArrayContent(Encoding.UTF8.GetBytes(csv));
        file.Headers.ContentType = new MediaTypeHeaderValue("text/csv");
        content.Add(file, "file", "import.csv");
        request.Content = content;
        return await _client.SendAsync(request);
    }
}
