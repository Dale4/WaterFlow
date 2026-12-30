using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using WaterFlow.Api.Auth;
using WaterFlow.Api.Data;
using WaterFlow.Api.Identity;

namespace WaterFlow.Api.Tests;

public class SettingsUsersIntegrationTests : IClassFixture<WaterFlowApiFactory>
{
    private const string Password = "Test-pass-1";

    private readonly WaterFlowApiFactory _factory;
    private readonly HttpClient _client;
    private readonly TokenHosts _hosts = new();

    public SettingsUsersIntegrationTests(WaterFlowApiFactory factory)
    {
        _factory = factory;
        _client = factory.CreateClient();
    }

    [Fact]
    public async Task ListUsers_ReturnsStaffLastSignInAndSkipsHomeowner()
    {
        var tenantId = Guid.NewGuid();
        var operatorEmail = $"settings-op-{Guid.NewGuid():N}@example.com";
        var boardEmail = $"settings-board-{Guid.NewGuid():N}@example.com";
        var clerkEmail = $"settings-clerk-{Guid.NewGuid():N}@example.com";
        var homeEmail = $"settings-home-{Guid.NewGuid():N}@example.com";
        await CreateUserAsync(operatorEmail, MemberRole.Operator, tenantId);
        await CreateUserAsync(boardEmail, MemberRole.Board, tenantId);
        await CreateUserAsync(clerkEmail, MemberRole.BillingClerk, tenantId);
        await CreateUserAsync(homeEmail, MemberRole.Homeowner, tenantId);

        var token = await SignInAsync(operatorEmail, tenantId);
        var before = await ReadUsersAsync(token);
        Assert.Equal(3, before.Length);
        Assert.DoesNotContain(before, row => row.Email == homeEmail);
        Assert.Contains(before, row => row.Email == operatorEmail && row.Role == nameof(MemberRole.Operator) && row.Status == "Active");
        Assert.Contains(before, row => row.Email == boardEmail && row.Role == nameof(MemberRole.Board));
        Assert.Contains(before, row => row.Email == clerkEmail && row.Role == nameof(MemberRole.BillingClerk));

        var signedIn = Assert.Single(before, row => row.Email == operatorEmail);
        Assert.NotNull(signedIn.LastSignedInAt);
        Assert.Null(Assert.Single(before, row => row.Email == boardEmail).LastSignedInAt);

        var (_, boardToken) = await SignInRoleAsync(boardEmail, tenantId);
        Assert.Equal(HttpStatusCode.Forbidden, (await SendAsync(HttpMethod.Get, "/auth/users", boardToken)).StatusCode);

        var clerkToken = await SignInAsync(clerkEmail, tenantId);
        Assert.Equal(HttpStatusCode.Forbidden, (await SendAsync(HttpMethod.Get, "/auth/users", clerkToken)).StatusCode);
    }

    [Fact]
    public async Task ListUsers_IsTenantScoped_AndShowsLocked()
    {
        var tenantId = Guid.NewGuid();
        var operatorEmail = $"settings-lock-{Guid.NewGuid():N}@example.com";
        var lockedEmail = $"settings-locked-{Guid.NewGuid():N}@example.com";
        await CreateUserAsync(operatorEmail, MemberRole.Operator, tenantId);
        await CreateUserAsync(lockedEmail, MemberRole.Board, tenantId);

        var otherTenant = Guid.NewGuid();
        var otherEmail = $"settings-other-{Guid.NewGuid():N}@example.com";
        await CreateUserAsync(otherEmail, MemberRole.Operator, otherTenant);

        await LockUserAsync(lockedEmail);
        var token = await SignInAsync(operatorEmail, tenantId);
        var rows = await ReadUsersAsync(token);
        Assert.DoesNotContain(rows, row => row.Email == otherEmail);
        Assert.Equal("Locked", Assert.Single(rows, row => row.Email == lockedEmail).Status);

        var otherToken = await SignInAsync(otherEmail, otherTenant);
        var isolated = await ReadUsersAsync(otherToken);
        Assert.Equal(otherEmail, Assert.Single(isolated).Email);
    }

    private async Task<TenantUserResponse[]> ReadUsersAsync(string token)
    {
        var response = await SendAsync(HttpMethod.Get, "/auth/users", token);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<TenantUserResponse[]>();
        Assert.NotNull(body);
        return body;
    }

    private async Task<string> SignInAsync(string email, Guid tenantId)
    {
        var slug = await SlugAsync(tenantId);
        var login = await TestLogin.TenantAsync(_client, email, Password, slug);
        Assert.Equal(HttpStatusCode.OK, login.StatusCode);
        var body = await login.Content.ReadFromJsonAsync<LoginResponse>();
        Assert.NotNull(body);
        _hosts.Remember(body.Token, slug);
        return body.Token;
    }

    private async Task<(string Email, string Token)> SignInRoleAsync(string email, Guid tenantId)
    {
        return (email, await SignInAsync(email, tenantId));
    }

    private async Task CreateUserAsync(string email, MemberRole role, Guid tenantId)
    {
        await using var scope = _factory.Services.CreateAsyncScope();
        var users = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        var db = scope.ServiceProvider.GetRequiredService<WaterFlowDbContext>();
        if (!await db.Tenants.AnyAsync(tenant => tenant.Id == tenantId))
        {
            db.Tenants.Add(TestHosts.NewTenant(tenantId, $"Settings {tenantId:N}"));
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

    private async Task LockUserAsync(string email)
    {
        await using var scope = _factory.Services.CreateAsyncScope();
        var users = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        var user = await users.FindByEmailAsync(email);
        Assert.NotNull(user);
        await users.SetLockoutEnabledAsync(user, true);
        await users.SetLockoutEndDateAsync(user, DateTimeOffset.UtcNow.AddMinutes(15));
    }

    private async Task<HttpResponseMessage> SendAsync(HttpMethod method, string path, string token)
    {
        var request = TestLogin.Authorized(token, method, path, _hosts);
        return await _client.SendAsync(request);
    }

    private async Task<string> SlugAsync(Guid tenantId)
    {
        await using var scope = _factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<WaterFlowDbContext>();
        return (await db.Tenants.SingleAsync(tenant => tenant.Id == tenantId)).Slug;
    }
}
