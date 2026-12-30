using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.DependencyInjection;
using WaterFlow.Api.Auth;
using WaterFlow.Api.Data;
using WaterFlow.Api.Directory;
using WaterFlow.Api.Identity;

namespace WaterFlow.Api.Tests;

public class DashboardIntegrationTests : IClassFixture<WaterFlowApiFactory>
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

    public DashboardIntegrationTests(WaterFlowApiFactory factory)
    {
        _factory = factory;
        _client = factory.CreateClient();
    }

    [Fact]
    public async Task Dashboard_CountsTodayStaleSuspectAndSevenDays()
    {
        var (_, token) = await SignInAsync();
        await SaveMeterAsync(token, "LOC-001");
        await SaveMeterAsync(token, "LOC-002");
        await SaveMeterAsync(token, "LOC-003");
        var today = PacificClock.Today();
        await ImportReadingAsync(token, "LOC-001", today.ToString("yyyy-MM-dd"), 100, "lorawan", "valid");
        await ImportReadingAsync(token, "LOC-002", today.AddDays(-10).ToString("yyyy-MM-dd"), 200, "import", "valid");
        await ImportReadingAsync(token, "LOC-003", today.ToString("yyyy-MM-dd"), 50, "import", "suspect");

        var response = await _client.SendAsync(Authorized(token, HttpMethod.Get, "/dashboard"));
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<DashboardResponse>();
        Assert.NotNull(body);
        Assert.Equal(today.ToString("yyyy-MM-dd"), body.Today);
        Assert.Equal(3, body.InstalledMeters);
        Assert.Equal(2, body.ReadingsReceivedToday);
        Assert.Equal(1, body.LorawanToday);
        Assert.Equal(1, body.OtherToday);
        Assert.Equal(1, body.MetersNotReporting);
        Assert.Equal(1, body.LeakAlerts);
        Assert.Contains(body.Attention, item => item.LocationCode == "LOC-002" && item.Tag == "Not reporting");
        Assert.Contains(body.Attention, item => item.LocationCode == "LOC-003" && item.Tag == "Possible leak");
        Assert.Equal(7, body.Days.Count);
        Assert.Equal(today.ToString("yyyy-MM-dd"), body.Days[^1].Date);
        Assert.Equal(2, body.Days[^1].Count);

        var (_, other) = await SignInAsync();
        var isolated = await _client.SendAsync(Authorized(other, HttpMethod.Get, "/dashboard"));
        var isolatedBody = await isolated.Content.ReadFromJsonAsync<DashboardResponse>();
        Assert.NotNull(isolatedBody);
        Assert.Equal(0, isolatedBody.InstalledMeters);
        Assert.Empty(isolatedBody.Attention);
    }

    private async Task SaveMeterAsync(string token, string code)
    {
        var location = LocationHeader + $"\n1,{code},1 Main,apn,Gilroy,California,95020,house,Active\n";
        Assert.Equal(HttpStatusCode.OK, (await UploadAsync(token, "/imports/service-locations", location)).StatusCode);
        var meter = MeterHeader + $"\nEX-{code},Zenner,ZSUR,5/8 x 3/4 in,ultrasonic,6,cubic feet,1,installed,,{code},2020-01-01,0\n";
        Assert.Equal(HttpStatusCode.OK, (await UploadAsync(token, "/imports/meters", meter)).StatusCode);
    }

    private async Task ImportReadingAsync(string token, string code, string date, int register, string source, string status)
    {
        var csv = ReadingHeader + $"\n{code},{date},{register},cubic feet,regular,{source},{status},,\n";
        Assert.Equal(HttpStatusCode.OK, (await UploadAsync(token, "/imports/readings", csv)).StatusCode);
    }

    private async Task<(Guid TenantId, string Token)> SignInAsync()
    {
        var tenantId = Guid.NewGuid();
        var email = $"dash-{Guid.NewGuid():N}@example.com";
        await CreateUserAsync(email, MemberRole.Operator, tenantId, $"Dash {tenantId:N}");
        var slug = TestHosts.SlugFor(tenantId);
        var login = await TestLogin.TenantAsync(_client, email, Password, slug);
        Assert.Equal(HttpStatusCode.OK, login.StatusCode);
        var body = await login.Content.ReadFromJsonAsync<LoginResponse>();
        Assert.NotNull(body);
        _hosts.Remember(body.Token, slug);
        return (tenantId, body.Token);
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
}
