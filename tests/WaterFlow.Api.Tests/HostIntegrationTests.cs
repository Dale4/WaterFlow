using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using WaterFlow.Api.Auth;
using WaterFlow.Api.Data;
using WaterFlow.Api.Identity;

namespace WaterFlow.Api.Tests;

public class HostIntegrationTests : IClassFixture<WaterFlowApiFactory>
{
    private const string Password = "Test-pass-1";

    private readonly WaterFlowApiFactory _factory;
    private readonly HttpClient _client;

    public HostIntegrationTests(WaterFlowApiFactory factory)
    {
        _factory = factory;
        _client = factory.CreateClient();
    }

    [Theory]
    [InlineData("waterflowsys.com", HostKind.Platform, null)]
    [InlineData("www.waterflowsys.com", HostKind.Platform, null)]
    [InlineData("dev.waterflowsys.com", HostKind.Platform, null)]
    [InlineData("waterflowsys.localhost", HostKind.Platform, null)]
    [InlineData("localhost", HostKind.Platform, null)]
    [InlineData("newave.waterflowsys.com", HostKind.Tenant, "newave")]
    [InlineData("newave.dev.waterflowsys.com", HostKind.Tenant, "newave")]
    [InlineData("newave.localhost", HostKind.Tenant, "newave")]
    [InlineData("unknown.example.com", HostKind.Unknown, null)]
    public void Parse_ReadsPlatformAndTenantHosts(string host, HostKind kind, string? slug)
    {
        var resolution = HostTenant.Parse(host);
        Assert.Equal(kind, resolution.Kind);
        Assert.Equal(slug, resolution.Slug);
    }

    [Fact]
    public async Task UnknownHost_ReturnsNotFound()
    {
        var request = new HttpRequestMessage(HttpMethod.Get, "/hello");
        request.Headers.Host = "missing.localhost";
        var response = await _client.SendAsync(request);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task TenantLogin_OnMatchingHost_Succeeds()
    {
        var email = $"host-{Guid.NewGuid():N}@example.com";
        await CreateUserAsync(email, TenantIds.NewAvenue, "New Avenue", TestHosts.NewAvenueSlug);

        var login = await TestLogin.TenantAsync(_client, email, Password, TestHosts.NewAvenueSlug);
        Assert.Equal(HttpStatusCode.OK, login.StatusCode);
        var body = await login.Content.ReadFromJsonAsync<LoginResponse>();
        Assert.Equal(TenantIds.NewAvenue, body!.TenantId);

        var tenant = new HttpRequestMessage(HttpMethod.Get, "/tenant");
        tenant.Headers.Host = TestHosts.Tenant(TestHosts.NewAvenueSlug);
        var tenantResponse = await _client.SendAsync(tenant);
        Assert.Equal(HttpStatusCode.OK, tenantResponse.StatusCode);
        var hostTenant = await tenantResponse.Content.ReadFromJsonAsync<HostTenantResponse>();
        Assert.Equal("New Avenue", hostTenant!.Name);
        Assert.Equal(TestHosts.NewAvenueSlug, hostTenant.Slug);
    }

    [Fact]
    public async Task TenantLogin_OnAnotherTenantHost_IsRejected()
    {
        var email = $"host-{Guid.NewGuid():N}@example.com";
        var otherId = Guid.NewGuid();
        var otherSlug = TestHosts.SlugFor(otherId);
        await CreateUserAsync(email, TenantIds.NewAvenue, "New Avenue", TestHosts.NewAvenueSlug);
        await EnsureTenantAsync(otherId, $"Other {otherId:N}", otherSlug);

        var login = await TestLogin.TenantAsync(_client, email, Password, otherSlug);
        Assert.Equal(HttpStatusCode.Unauthorized, login.StatusCode);
    }

    [Fact]
    public async Task TenantToken_OnAnotherTenantHost_IsRejected()
    {
        var email = $"host-{Guid.NewGuid():N}@example.com";
        var otherId = Guid.NewGuid();
        var otherSlug = TestHosts.SlugFor(otherId);
        await CreateUserAsync(email, TenantIds.NewAvenue, "New Avenue", TestHosts.NewAvenueSlug);
        await EnsureTenantAsync(otherId, $"Other {otherId:N}", otherSlug);

        var login = await TestLogin.TenantAsync(_client, email, Password, TestHosts.NewAvenueSlug);
        var body = await login.Content.ReadFromJsonAsync<LoginResponse>();
        Assert.NotNull(body);

        var me = new HttpRequestMessage(HttpMethod.Get, "/auth/me");
        me.Headers.Authorization = new AuthenticationHeaderValue("Bearer", body.Token);
        me.Headers.Host = TestHosts.Tenant(otherSlug);
        var response = await _client.SendAsync(me);
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task PlatformLogin_IsRejectedOnTenantHost()
    {
        var email = $"platform-{Guid.NewGuid():N}@example.com";
        await CreatePlatformAdminAsync(email);
        await EnsureTenantAsync(TenantIds.NewAvenue, "New Avenue", TestHosts.NewAvenueSlug);

        var tenantHost = await TestLogin.TenantAsync(_client, email, Password, TestHosts.NewAvenueSlug);
        Assert.Equal(HttpStatusCode.Unauthorized, tenantHost.StatusCode);

        var platform = await TestLogin.PlatformAsync(_client, email, Password);
        Assert.Equal(HttpStatusCode.OK, platform.StatusCode);
    }

    private async Task CreateUserAsync(string email, Guid tenantId, string tenantName, string slug)
    {
        await EnsureTenantAsync(tenantId, tenantName, slug);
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
            Role = MemberRole.Operator
        });
        await db.SaveChangesAsync();
    }

    private async Task EnsureTenantAsync(Guid tenantId, string name, string slug)
    {
        await using var scope = _factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<WaterFlowDbContext>();
        if (await db.Tenants.AnyAsync(item => item.Id == tenantId))
            return;

        db.Tenants.Add(new Tenant { Id = tenantId, Name = name, Slug = slug });
        await db.SaveChangesAsync();
    }

    private async Task CreatePlatformAdminAsync(string email)
    {
        await using var scope = _factory.Services.CreateAsyncScope();
        var users = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        var db = scope.ServiceProvider.GetRequiredService<WaterFlowDbContext>();
        var user = new ApplicationUser { UserName = email, Email = email, EmailConfirmed = true };
        var created = await users.CreateAsync(user, Password);
        Assert.True(created.Succeeded, string.Join(" ", created.Errors.Select(error => error.Description)));
        db.PlatformAdmins.Add(new PlatformAdmin { UserId = user.Id });
        await db.SaveChangesAsync();
    }
}
