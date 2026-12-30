using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using WaterFlow.Api.Audit;
using WaterFlow.Api.Auth;
using WaterFlow.Api.Data;
using WaterFlow.Api.Directory;
using WaterFlow.Api.Identity;

namespace WaterFlow.Api.Tests;

public class AuditIntegrationTests : IClassFixture<WaterFlowApiFactory>
{
    private const string Password = "Test-pass-1";

    private readonly WaterFlowApiFactory _factory;
    private readonly HttpClient _client;
    private readonly TokenHosts _hosts = new();

    public AuditIntegrationTests(WaterFlowApiFactory factory)
    {
        _factory = factory;
        _client = factory.CreateClient();
    }

    [Fact]
    public async Task Writes_AppearForSignInAndAccountCreate()
    {
        var (tenantId, token, email) = await SignInAsync(MemberRole.Operator);
        var created = await SendAsync(HttpMethod.Post, "/accounts", token, SampleAccount("AU-1", "Ada"));
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        var account = await created.Content.ReadFromJsonAsync<AccountDetailResponse>();
        Assert.NotNull(account);

        var blank = await SendAsync(HttpMethod.Post, "/accounts", token, SampleAccount(" ", " "));
        Assert.Equal(HttpStatusCode.BadRequest, blank.StatusCode);

        var body = await ReadAuditAsync(token);
        Assert.Contains(body.Items, row => row.Action == "Signed in" && row.UserEmail == email);
        var createdRow = Assert.Single(body.Items, row => row.Action == "Account created");
        Assert.Equal(email, createdRow.UserEmail);
        Assert.Equal("account", createdRow.RecordType);
        Assert.Equal(account.Id.ToString(), createdRow.RecordId);
        Assert.Equal("AU-1 Ada", createdRow.RecordLabel);
        Assert.False(string.IsNullOrWhiteSpace(createdRow.CorrelationId));
        Assert.DoesNotContain(body.Items, row => row.Action == "Account created" && row.RecordLabel.Contains("  "));
        Assert.Contains(email, body.Users);
        Assert.Contains("Account created", body.Actions);
        Assert.Contains("Signed in", body.Actions);

        var forAccount = await ReadAuditAsync(token, $"/audit?accountId={account.Id}");
        Assert.Contains(forAccount.Items, row => row.Action == "Account created");
        Assert.DoesNotContain(forAccount.Items, row => row.Action == "Signed in");

        var locationCreated = await SendAsync(
            HttpMethod.Post,
            "/service-locations",
            token,
            new UpdateServiceLocationRequest("LOC-A", "house", "Active", "10 River", null, "Gilroy", "California", "95020", null, "1"));
        Assert.Equal(HttpStatusCode.Created, locationCreated.StatusCode);
        var location = await locationCreated.Content.ReadFromJsonAsync<ServiceLocationDetailResponse>();
        Assert.NotNull(location);

        var forLocation = await ReadAuditAsync(token, $"/audit?serviceLocationId={location.Id}");
        Assert.Contains(forLocation.Items, row => row.Action == "Location created" && row.RecordLabel == "LOC-A");

        await using var scope = _factory.Services.CreateAsyncScope();
        var current = scope.ServiceProvider.GetRequiredService<CurrentTenant>();
        var db = scope.ServiceProvider.GetRequiredService<WaterFlowDbContext>();
        current.Id = tenantId;
        Assert.True(await db.AuditEvents.AnyAsync(row => row.Action == "Account created"));
    }

    [Fact]
    public async Task Filters_ByUserActionAndPacificDate()
    {
        var (tenantId, token, email) = await SignInAsync(MemberRole.Operator);
        Assert.Equal(HttpStatusCode.Created, (await SendAsync(HttpMethod.Post, "/accounts", token, SampleAccount("AU-2", "Bea"))).StatusCode);

        var otherEmail = $"audit-other-{Guid.NewGuid():N}@example.com";
        await CreateUserAsync(otherEmail, MemberRole.Operator, tenantId, $"Audit {tenantId:N}");
        var otherLogin = await TestLogin.TenantAsync(_client, otherEmail, Password, await SlugAsync(tenantId));
        Assert.Equal(HttpStatusCode.OK, otherLogin.StatusCode);
        var otherBody = await otherLogin.Content.ReadFromJsonAsync<LoginResponse>();
        Assert.NotNull(otherBody);
        _hosts.Remember(otherBody.Token, await SlugAsync(tenantId));
        Assert.Equal(HttpStatusCode.Created, (await SendAsync(HttpMethod.Post, "/accounts", otherBody.Token, SampleAccount("AU-3", "Cal"))).StatusCode);

        var byUser = await ReadAuditAsync(token, $"/audit?user={Uri.EscapeDataString(email)}");
        Assert.All(byUser.Items, row => Assert.Equal(email, row.UserEmail));
        Assert.Contains(byUser.Items, row => row.Action == "Account created" && row.RecordLabel == "AU-2 Bea");
        Assert.DoesNotContain(byUser.Items, row => row.RecordLabel == "AU-3 Cal");

        var byAction = await ReadAuditAsync(token, "/audit?action=Account%20created");
        Assert.All(byAction.Items, row => Assert.Equal("Account created", row.Action));
        Assert.Equal(2, byAction.Items.Count);

        var today = PacificClock.DayText(PacificClock.Today());
        var tomorrow = PacificClock.DayText(PacificClock.Today().AddDays(1));
        var todayRows = await ReadAuditAsync(token, $"/audit?from={today}&to={today}");
        Assert.NotEmpty(todayRows.Items);
        var future = await ReadAuditAsync(token, $"/audit?from={tomorrow}&to={tomorrow}");
        Assert.Empty(future.Items);
    }

    [Fact]
    public async Task TenantIsolation_AndRoleAccess()
    {
        var (_, token, _) = await SignInAsync(MemberRole.Operator);
        Assert.Equal(HttpStatusCode.Created, (await SendAsync(HttpMethod.Post, "/accounts", token, SampleAccount("AU-4", "Dee"))).StatusCode);

        var (otherTenant, otherToken, _) = await SignInAsync(MemberRole.Operator);
        var isolated = await ReadAuditAsync(otherToken);
        Assert.DoesNotContain(isolated.Items, row => row.RecordLabel == "AU-4 Dee");
        Assert.All(isolated.Items, row => Assert.Equal("Signed in", row.Action));

        var (_, board, _) = await SignInAsync(MemberRole.Board, otherTenant);
        Assert.Equal(HttpStatusCode.OK, (await SendAsync(HttpMethod.Get, "/audit", board)).StatusCode);

        var (_, clerk, _) = await SignInAsync(MemberRole.BillingClerk, otherTenant);
        Assert.Equal(HttpStatusCode.Forbidden, (await SendAsync(HttpMethod.Get, "/audit", clerk)).StatusCode);
    }

    private async Task<AuditListResponse> ReadAuditAsync(string token, string path = "/audit")
    {
        var response = await SendAsync(HttpMethod.Get, path, token);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<AuditListResponse>();
        Assert.NotNull(body);
        return body;
    }

    private async Task<(Guid TenantId, string Token, string Email)> SignInAsync(
        MemberRole role,
        Guid? existingTenant = null)
    {
        var tenantId = existingTenant ?? Guid.NewGuid();
        var email = $"audit-{Guid.NewGuid():N}@example.com";
        await CreateUserAsync(email, role, tenantId, $"Audit {tenantId:N}");
        var slug = await SlugAsync(tenantId);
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

    private async Task<string> SlugAsync(Guid tenantId)
    {
        await using var scope = _factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<WaterFlowDbContext>();
        return (await db.Tenants.SingleAsync(tenant => tenant.Id == tenantId)).Slug;
    }

    private static UpdateAccountRequest SampleAccount(string number, string name) =>
        new(number, name, null, "1 Main", "Gilroy", "California", "95020", null, null, null, "Active", null, null);
}
