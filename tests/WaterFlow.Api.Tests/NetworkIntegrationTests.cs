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

public class NetworkIntegrationTests : IClassFixture<WaterFlowApiFactory>
{
    private const string Password = "Test-pass-1";

    private const string LocationHeader =
        "Route,LocationNumber,StreetAddress,Apn,City,State,ZipCode,LocationType,Status";

    private const string MeterHeader =
        "SerialNo,Make,Model,Size,Type,RegisterDigits,Unit,Multiplier,Status,PurchaseDate,LocationNumber,InstallDate,InstallReading";

    private readonly WaterFlowApiFactory _factory;
    private readonly HttpClient _client;
    private readonly TokenHosts _hosts = new();

    public NetworkIntegrationTests(WaterFlowApiFactory factory)
    {
        _factory = factory;
        _client = factory.CreateClient();
    }

    [Fact]
    public async Task Network_ListsRadiosAndCurrentAssignments()
    {
        var (tenantId, token) = await SignInAsync(MemberRole.Operator);
        await SaveMeterAsync(token, "LOC-001");
        await SeedRadiosAsync(tenantId, "LOC-001");

        var response = await _client.SendAsync(Authorized(token, HttpMethod.Get, "/network"));
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<NetworkResponse>();
        Assert.NotNull(body);
        Assert.Equal(2, body.RadiosRegistered);
        Assert.Equal(1, body.RadiosJoined);
        Assert.Equal(2, body.Radios.Count);

        var joined = Assert.Single(body.Radios, radio => radio.DevEui == "70B3D5E75E00AA01");
        Assert.Equal("LOC-001", joined.LocationCode);
        Assert.Equal("EX-LOC-001", joined.SerialNo);
        Assert.Null(joined.LikelyCause);

        var spare = Assert.Single(body.Radios, radio => radio.DevEui == "70B3D5E75E00AA02");
        Assert.Null(spare.LocationCode);
        Assert.Equal("Unassigned", spare.LikelyCause);

        var (_, board) = await SignInAsync(MemberRole.Board, tenantId);
        Assert.Equal(HttpStatusCode.OK, (await _client.SendAsync(Authorized(board, HttpMethod.Get, "/network"))).StatusCode);

        var (_, clerk) = await SignInAsync(MemberRole.BillingClerk, tenantId);
        Assert.Equal(HttpStatusCode.Forbidden, (await _client.SendAsync(Authorized(clerk, HttpMethod.Get, "/network"))).StatusCode);

        var (_, other) = await SignInAsync(MemberRole.Operator);
        var isolated = await _client.SendAsync(Authorized(other, HttpMethod.Get, "/network"));
        var isolatedBody = await isolated.Content.ReadFromJsonAsync<NetworkResponse>();
        Assert.NotNull(isolatedBody);
        Assert.Equal(0, isolatedBody.RadiosRegistered);
        Assert.Empty(isolatedBody.Radios);
    }

    private async Task SeedRadiosAsync(Guid tenantId, string locationCode)
    {
        await using var scope = _factory.Services.CreateAsyncScope();
        var current = scope.ServiceProvider.GetRequiredService<CurrentTenant>();
        var db = scope.ServiceProvider.GetRequiredService<WaterFlowDbContext>();
        current.Id = tenantId;
        var meter = await db.Meters.SingleAsync(item => item.SerialNo == $"EX-{locationCode}");
        var joined = new Radio
        {
            TenantId = tenantId,
            DevEui = "70B3D5E75E00AA01",
            Status = "joined"
        };
        var spare = new Radio
        {
            TenantId = tenantId,
            DevEui = "70B3D5E75E00AA02",
            Status = "registered"
        };
        db.Radios.AddRange(joined, spare);
        await db.SaveChangesAsync();
        db.RadioAssignments.Add(new RadioAssignment
        {
            TenantId = tenantId,
            MeterId = meter.Id,
            RadioId = joined.Id,
            StartAt = DateTimeOffset.UtcNow
        });
        await db.SaveChangesAsync();
    }

    private async Task SaveMeterAsync(string token, string code)
    {
        var location = LocationHeader + $"\n1,{code},1 Main,apn,Gilroy,California,95020,house,Active\n";
        Assert.Equal(HttpStatusCode.OK, (await UploadAsync(token, "/imports/service-locations", location)).StatusCode);
        var meter = MeterHeader + $"\nEX-{code},Zenner,ZSUR,5/8 x 3/4 in,ultrasonic,6,cubic feet,1,installed,,{code},2020-01-01,0\n";
        Assert.Equal(HttpStatusCode.OK, (await UploadAsync(token, "/imports/meters", meter)).StatusCode);
    }

    private async Task<(Guid TenantId, string Token)> SignInAsync(MemberRole role, Guid? existingTenant = null)
    {
        var tenantId = existingTenant ?? Guid.NewGuid();
        var email = $"net-{Guid.NewGuid():N}@example.com";
        if (existingTenant is null)
            await CreateTenantAsync(tenantId, $"Net {tenantId:N}");
        await CreateUserAsync(email, role, tenantId);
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

    private async Task CreateTenantAsync(Guid tenantId, string tenantName)
    {
        await using var scope = _factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<WaterFlowDbContext>();
        db.Tenants.Add(TestHosts.NewTenant(tenantId, tenantName));
        await db.SaveChangesAsync();
    }

    private async Task CreateUserAsync(string email, MemberRole role, Guid tenantId)
    {
        await using var scope = _factory.Services.CreateAsyncScope();
        var users = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        var db = scope.ServiceProvider.GetRequiredService<WaterFlowDbContext>();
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
