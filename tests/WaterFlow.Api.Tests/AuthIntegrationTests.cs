using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using WaterFlow.Api.Auth;
using WaterFlow.Api.Data;
using WaterFlow.Api.Identity;

namespace WaterFlow.Api.Tests;

public class AuthIntegrationTests : IClassFixture<WaterFlowApiFactory>
{
    private const string Password = "Test-pass-1";

    private readonly WaterFlowApiFactory _factory;
    private readonly HttpClient _client;

    public AuthIntegrationTests(WaterFlowApiFactory factory)
    {
        _factory = factory;
        _client = factory.CreateClient();
    }

    [Fact]
    public async Task Login_ReturnsJwtAcceptedByMe()
    {
        var email = $"operator-{Guid.NewGuid():N}@example.com";
        await CreateUserAsync(email, Password, MemberRole.Operator, TenantIds.NewAvenue, "New Avenue");

        var login = await _client.PostAsJsonAsync("/auth/login", new LoginRequest(email, Password, null));
        Assert.Equal(HttpStatusCode.OK, login.StatusCode);

        var body = await login.Content.ReadFromJsonAsync<LoginResponse>();
        Assert.NotNull(body);
        Assert.Equal(TenantIds.NewAvenue, body.TenantId);
        Assert.Equal(nameof(MemberRole.Operator), body.Role);
        Assert.False(string.IsNullOrWhiteSpace(body.Token));

        var meRequest = new HttpRequestMessage(HttpMethod.Get, "/auth/me");
        meRequest.Headers.Authorization = new AuthenticationHeaderValue("Bearer", body.Token);
        var me = await _client.SendAsync(meRequest);

        Assert.Equal(HttpStatusCode.OK, me.StatusCode);
        using var document = JsonDocument.Parse(await me.Content.ReadAsStringAsync());
        Assert.Equal("New Avenue", document.RootElement.GetProperty("tenantName").GetString());
        Assert.Equal(nameof(MemberRole.Operator), document.RootElement.GetProperty("role").GetString());
    }

    [Fact]
    public async Task Login_WrongPassword_ReturnsInvalidCredentials()
    {
        var email = $"wrong-{Guid.NewGuid():N}@example.com";
        await CreateUserAsync(email, Password, MemberRole.BillingClerk, TenantIds.NewAvenue, "New Avenue");

        var response = await _client.PostAsJsonAsync("/auth/login", new LoginRequest(email, "Wrong-pass-1", null));

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.Equal("invalid_credentials", await ReadErrorAsync(response));
    }

    [Fact]
    public async Task Login_FifthFailure_LocksTheAccount()
    {
        var email = $"locked-{Guid.NewGuid():N}@example.com";
        await CreateUserAsync(email, Password, MemberRole.Board, TenantIds.NewAvenue, "New Avenue");

        for (var attempt = 0; attempt < 5; attempt++)
        {
            var failed = await _client.PostAsJsonAsync("/auth/login", new LoginRequest(email, "Wrong-pass-1", null));
            Assert.Equal(HttpStatusCode.Unauthorized, failed.StatusCode);
        }

        var locked = await _client.PostAsJsonAsync("/auth/login", new LoginRequest(email, Password, null));
        Assert.Equal(HttpStatusCode.Unauthorized, locked.StatusCode);
        Assert.Equal("locked_out", await ReadErrorAsync(locked));
    }

    [Fact]
    public async Task Me_WithoutToken_ReturnsUnauthorized()
    {
        var response = await _client.GetAsync("/auth/me");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Login_OtherTenant_CannotActAsNewAvenue()
    {
        var avenueEmail = $"avenue-{Guid.NewGuid():N}@example.com";
        var otherEmail = $"other-{Guid.NewGuid():N}@example.com";
        var otherTenantId = Guid.NewGuid();
        var avenueUserId = await CreateUserAsync(avenueEmail, Password, MemberRole.Homeowner, TenantIds.NewAvenue, "New Avenue");
        await CreateUserAsync(otherEmail, Password, MemberRole.Operator, otherTenantId, "Other Mutual");

        var asAvenue = await _client.PostAsJsonAsync("/auth/login", new LoginRequest(otherEmail, Password, "New Avenue"));
        Assert.Equal(HttpStatusCode.Unauthorized, asAvenue.StatusCode);
        Assert.Equal("invalid_credentials", await ReadErrorAsync(asAvenue));

        var login = await _client.PostAsJsonAsync("/auth/login", new LoginRequest(otherEmail, Password, null));
        var body = await login.Content.ReadFromJsonAsync<LoginResponse>();
        Assert.NotNull(body);
        Assert.Equal(otherTenantId, body.TenantId);

        var meRequest = new HttpRequestMessage(HttpMethod.Get, "/auth/me");
        meRequest.Headers.Authorization = new AuthenticationHeaderValue("Bearer", body.Token);
        var me = await _client.SendAsync(meRequest);
        using var document = JsonDocument.Parse(await me.Content.ReadAsStringAsync());
        Assert.Equal("Other Mutual", document.RootElement.GetProperty("tenantName").GetString());

        var reset = new HttpRequestMessage(HttpMethod.Post, $"/auth/users/{avenueUserId}/password")
        {
            Content = JsonContent.Create(new SetPasswordRequest("Other-pass-1"))
        };
        reset.Headers.Authorization = new AuthenticationHeaderValue("Bearer", body.Token);
        var resetResponse = await _client.SendAsync(reset);
        Assert.Equal(HttpStatusCode.NotFound, resetResponse.StatusCode);
    }

    [Fact]
    public async Task Login_PlatformAdminWithoutTenant_ReturnsPlatformToken()
    {
        var email = $"platform-{Guid.NewGuid():N}@example.com";
        await CreatePlatformAdminAsync(email, Password);

        var login = await _client.PostAsJsonAsync("/auth/login", new LoginRequest(email, Password, null));
        Assert.Equal(HttpStatusCode.OK, login.StatusCode);

        var body = await login.Content.ReadFromJsonAsync<LoginResponse>();
        Assert.NotNull(body);
        Assert.Null(body.TenantId);
        Assert.Null(body.Role);
        Assert.Equal(AuthClaimTypes.PlatformAdmin, body.PlatformRole);

        var me = await SendAsync(HttpMethod.Get, "/auth/me", body.Token);
        Assert.Equal(HttpStatusCode.OK, me.StatusCode);
        using var document = JsonDocument.Parse(await me.Content.ReadAsStringAsync());
        Assert.Equal(AuthClaimTypes.PlatformAdmin, document.RootElement.GetProperty("platformRole").GetString());
        Assert.Equal(JsonValueKind.Null, document.RootElement.GetProperty("tenantId").ValueKind);

        var changed = await SendAsync(
            HttpMethod.Post,
            "/auth/change-password",
            body.Token,
            new ChangePasswordRequest(Password, "Test-pass-2"));
        Assert.Equal(HttpStatusCode.NoContent, changed.StatusCode);
    }

    [Fact]
    public async Task Login_PlatformAdminWithTenantName_ReturnsThatMembership()
    {
        var email = $"both-{Guid.NewGuid():N}@example.com";
        var userId = await CreatePlatformAdminAsync(email, Password);
        var tenantId = Guid.NewGuid();
        var tenantName = $"Both {Guid.NewGuid():N}";
        await AddMembershipAsync(userId, tenantId, tenantName, MemberRole.Operator);

        var asTenant = await _client.PostAsJsonAsync("/auth/login", new LoginRequest(email, Password, tenantName));
        Assert.Equal(HttpStatusCode.OK, asTenant.StatusCode);
        var tenantBody = await asTenant.Content.ReadFromJsonAsync<LoginResponse>();
        Assert.NotNull(tenantBody);
        Assert.Equal(tenantId, tenantBody.TenantId);
        Assert.Equal(nameof(MemberRole.Operator), tenantBody.Role);
        Assert.Null(tenantBody.PlatformRole);

        var asPlatform = await _client.PostAsJsonAsync("/auth/login", new LoginRequest(email, Password, null));
        var platformBody = await asPlatform.Content.ReadFromJsonAsync<LoginResponse>();
        Assert.NotNull(platformBody);
        Assert.Equal(AuthClaimTypes.PlatformAdmin, platformBody.PlatformRole);
        Assert.Null(platformBody.TenantId);
    }

    [Fact]
    public async Task CreateTenant_OperatorCanLogIn_AndAnotherOperatorCanBeAdded()
    {
        var adminEmail = $"admin-{Guid.NewGuid():N}@example.com";
        await CreatePlatformAdminAsync(adminEmail, Password);
        var adminLogin = await _client.PostAsJsonAsync("/auth/login", new LoginRequest(adminEmail, Password, null));
        var admin = await adminLogin.Content.ReadFromJsonAsync<LoginResponse>();
        Assert.NotNull(admin);

        var tenantName = $"New Avenue {Guid.NewGuid():N}";
        var operatorName = $"op-{Guid.NewGuid():N}@example.com";
        var create = await SendAsync(
            HttpMethod.Post,
            "/tenants",
            admin.Token,
            new CreateTenantRequest(tenantName, operatorName, Password));
        Assert.Equal(HttpStatusCode.Created, create.StatusCode);
        var created = await create.Content.ReadFromJsonAsync<CreatedTenantResponse>();
        Assert.NotNull(created);
        Assert.Equal(tenantName, created.Name);

        var operatorLogin = await _client.PostAsJsonAsync("/auth/login", new LoginRequest(operatorName, Password, null));
        Assert.Equal(HttpStatusCode.OK, operatorLogin.StatusCode);
        var op = await operatorLogin.Content.ReadFromJsonAsync<LoginResponse>();
        Assert.NotNull(op);
        Assert.Equal(created.TenantId, op.TenantId);
        Assert.Equal(nameof(MemberRole.Operator), op.Role);

        var duplicate = await SendAsync(
            HttpMethod.Post,
            "/tenants",
            admin.Token,
            new CreateTenantRequest(tenantName, $"other-{Guid.NewGuid():N}@example.com", Password));
        Assert.Equal(HttpStatusCode.Conflict, duplicate.StatusCode);
        Assert.Equal("tenant_name_in_use", await ReadErrorAsync(duplicate));

        var denied = await SendAsync(
            HttpMethod.Post,
            "/tenants",
            op.Token,
            new CreateTenantRequest($"Other {Guid.NewGuid():N}", $"nope-{Guid.NewGuid():N}@example.com", Password));
        Assert.Equal(HttpStatusCode.Forbidden, denied.StatusCode);

        var secondName = $"second-{Guid.NewGuid():N}@example.com";
        var add = await SendAsync(
            HttpMethod.Post,
            $"/tenants/{created.TenantId}/operators",
            admin.Token,
            new AddOperatorRequest(secondName, Password));
        Assert.Equal(HttpStatusCode.Created, add.StatusCode);

        var secondLogin = await _client.PostAsJsonAsync("/auth/login", new LoginRequest(secondName, Password, tenantName));
        Assert.Equal(HttpStatusCode.OK, secondLogin.StatusCode);

        var existing = $"existing-{Guid.NewGuid():N}@example.com";
        await CreateUserAsync(existing, Password, MemberRole.Homeowner, Guid.NewGuid(), $"Elsewhere {Guid.NewGuid():N}");
        var linked = await SendAsync(
            HttpMethod.Post,
            $"/tenants/{created.TenantId}/operators",
            admin.Token,
            new AddOperatorRequest(existing, "Different-pass-1"));
        Assert.Equal(HttpStatusCode.Created, linked.StatusCode);

        var unchanged = await _client.PostAsJsonAsync("/auth/login", new LoginRequest(existing, Password, tenantName));
        Assert.Equal(HttpStatusCode.OK, unchanged.StatusCode);
        var rejected = await _client.PostAsJsonAsync("/auth/login", new LoginRequest(existing, "Different-pass-1", tenantName));
        Assert.Equal(HttpStatusCode.Unauthorized, rejected.StatusCode);
    }

    [Fact]
    public async Task PlatformAdmin_CanAddAnother_AndCannotDeleteTheLast()
    {
        var adminEmail = $"keeper-{Guid.NewGuid():N}@example.com";
        await CreatePlatformAdminAsync(adminEmail, Password);
        var adminLogin = await _client.PostAsJsonAsync("/auth/login", new LoginRequest(adminEmail, Password, null));
        var admin = await adminLogin.Content.ReadFromJsonAsync<LoginResponse>();
        Assert.NotNull(admin);

        var createdEmail = $"added-{Guid.NewGuid():N}@example.com";
        var create = await SendAsync(
            HttpMethod.Post,
            "/platform-admins",
            admin.Token,
            new CreatePlatformAdminRequest(createdEmail, Password));
        Assert.Equal(HttpStatusCode.Created, create.StatusCode);
        var created = await create.Content.ReadFromJsonAsync<CreatedPlatformAdminResponse>();
        Assert.NotNull(created);

        var createdLogin = await _client.PostAsJsonAsync("/auth/login", new LoginRequest(createdEmail, Password, null));
        var createdBody = await createdLogin.Content.ReadFromJsonAsync<LoginResponse>();
        Assert.NotNull(createdBody);
        Assert.Equal(AuthClaimTypes.PlatformAdmin, createdBody.PlatformRole);

        var duplicate = await SendAsync(
            HttpMethod.Post,
            "/platform-admins",
            admin.Token,
            new CreatePlatformAdminRequest(createdEmail, "Different-pass-1"));
        Assert.Equal(HttpStatusCode.Conflict, duplicate.StatusCode);
        Assert.Equal("already_platform_admin", await ReadErrorAsync(duplicate));

        var memberEmail = $"member-{Guid.NewGuid():N}@example.com";
        var tenantId = Guid.NewGuid();
        var memberTenant = $"Mutual {Guid.NewGuid():N}";
        var memberId = await CreateUserAsync(memberEmail, Password, MemberRole.Operator, tenantId, memberTenant);
        var promoted = await SendAsync(
            HttpMethod.Post,
            "/platform-admins",
            admin.Token,
            new CreatePlatformAdminRequest(memberEmail, "Different-pass-1"));
        Assert.Equal(HttpStatusCode.Created, promoted.StatusCode);
        var samePassword = await _client.PostAsJsonAsync("/auth/login", new LoginRequest(memberEmail, Password, null));
        var promotedBody = await samePassword.Content.ReadFromJsonAsync<LoginResponse>();
        Assert.NotNull(promotedBody);
        Assert.Equal(AuthClaimTypes.PlatformAdmin, promotedBody.PlatformRole);

        var asOperator = await _client.PostAsJsonAsync("/auth/login", new LoginRequest(memberEmail, Password, memberTenant));
        var operatorBody = await asOperator.Content.ReadFromJsonAsync<LoginResponse>();
        Assert.NotNull(operatorBody);
        var forbidden = await SendAsync(
            HttpMethod.Post,
            "/platform-admins",
            operatorBody.Token,
            new CreatePlatformAdminRequest($"nope-{Guid.NewGuid():N}@example.com", Password));
        Assert.Equal(HttpStatusCode.Forbidden, forbidden.StatusCode);

        var removedMember = await SendAsync(HttpMethod.Delete, $"/platform-admins/{memberId}", admin.Token);
        Assert.Equal(HttpStatusCode.NoContent, removedMember.StatusCode);
        var stillMember = await _client.PostAsJsonAsync("/auth/login", new LoginRequest(memberEmail, Password, memberTenant));
        Assert.Equal(HttpStatusCode.OK, stillMember.StatusCode);
        var noPlatform = await _client.PostAsJsonAsync("/auth/login", new LoginRequest(memberEmail, Password, null));
        var noPlatformBody = await noPlatform.Content.ReadFromJsonAsync<LoginResponse>();
        Assert.NotNull(noPlatformBody);
        Assert.Null(noPlatformBody.PlatformRole);
        Assert.Equal(tenantId, noPlatformBody.TenantId);

        var missing = await SendAsync(HttpMethod.Delete, $"/platform-admins/{Guid.NewGuid()}", admin.Token);
        Assert.Equal(HttpStatusCode.NotFound, missing.StatusCode);

        var removed = await SendAsync(HttpMethod.Delete, $"/platform-admins/{created.UserId}", admin.Token);
        Assert.Equal(HttpStatusCode.NoContent, removed.StatusCode);
        var gone = await _client.PostAsJsonAsync("/auth/login", new LoginRequest(createdEmail, Password, null));
        Assert.Equal(HttpStatusCode.Unauthorized, gone.StatusCode);
    }

    [Fact]
    public async Task PlatformAdmin_CanListUpdateAndDeleteTenantsAndMembers()
    {
        var adminEmail = $"directory-{Guid.NewGuid():N}@example.com";
        var adminId = await CreatePlatformAdminAsync(adminEmail, Password);
        var adminLogin = await _client.PostAsJsonAsync("/auth/login", new LoginRequest(adminEmail, Password, null));
        var admin = await adminLogin.Content.ReadFromJsonAsync<LoginResponse>();
        Assert.NotNull(admin);

        var listedAdmins = await SendAsync(HttpMethod.Get, "/platform-admins", admin.Token);
        Assert.Equal(HttpStatusCode.OK, listedAdmins.StatusCode);
        var admins = await listedAdmins.Content.ReadFromJsonAsync<List<PlatformAdminResponse>>();
        Assert.Contains(admins!, item => item.UserId == adminId && item.Email == adminEmail);

        var renamedEmail = $"renamed-{Guid.NewGuid():N}@example.com";
        var otherEmail = $"other-admin-{Guid.NewGuid():N}@example.com";
        await CreatePlatformAdminAsync(otherEmail, Password);
        var duplicateEmail = await SendAsync(
            HttpMethod.Patch,
            $"/platform-admins/{adminId}",
            admin.Token,
            new UpdatePlatformAdminRequest(otherEmail, null));
        Assert.Equal(HttpStatusCode.Conflict, duplicateEmail.StatusCode);
        Assert.Equal("email_in_use", await ReadErrorAsync(duplicateEmail));

        var renamed = await SendAsync(
            HttpMethod.Patch,
            $"/platform-admins/{adminId}",
            admin.Token,
            new UpdatePlatformAdminRequest(renamedEmail, "Next-pass-1"));
        Assert.Equal(HttpStatusCode.OK, renamed.StatusCode);
        var renamedLogin = await _client.PostAsJsonAsync("/auth/login", new LoginRequest(renamedEmail, "Next-pass-1", null));
        var renamedBody = await renamedLogin.Content.ReadFromJsonAsync<LoginResponse>();
        Assert.NotNull(renamedBody);
        Assert.Equal(AuthClaimTypes.PlatformAdmin, renamedBody.PlatformRole);

        var tenantName = $"Cedar {Guid.NewGuid():N}";
        var operatorEmail = $"cedar-op-{Guid.NewGuid():N}@example.com";
        var create = await SendAsync(
            HttpMethod.Post,
            "/tenants",
            renamedBody.Token,
            new CreateTenantRequest(tenantName, operatorEmail, Password));
        var created = await create.Content.ReadFromJsonAsync<CreatedTenantResponse>();
        Assert.NotNull(created);

        var secondName = $"Maple {Guid.NewGuid():N}";
        var secondOperator = $"maple-op-{Guid.NewGuid():N}@example.com";
        var second = await SendAsync(
            HttpMethod.Post,
            "/tenants",
            renamedBody.Token,
            new CreateTenantRequest(secondName, secondOperator, Password));
        var secondTenant = await second.Content.ReadFromJsonAsync<CreatedTenantResponse>();
        Assert.NotNull(secondTenant);

        var sharedEmail = $"shared-{Guid.NewGuid():N}@example.com";
        var shared = await SendAsync(
            HttpMethod.Post,
            $"/tenants/{secondTenant.TenantId}/users",
            renamedBody.Token,
            new CreateTenantUserRequest(sharedEmail, Password, nameof(MemberRole.Board)));
        Assert.Equal(HttpStatusCode.Created, shared.StatusCode);
        var sharedBody = await shared.Content.ReadFromJsonAsync<CreatedMemberResponse>();
        Assert.NotNull(sharedBody);
        await AddMembershipAsync(sharedBody.UserId, created.TenantId, tenantName, MemberRole.Homeowner);

        var takenName = await SendAsync(
            HttpMethod.Patch,
            $"/tenants/{created.TenantId}",
            renamedBody.Token,
            new RenameTenantRequest(secondName));
        Assert.Equal(HttpStatusCode.Conflict, takenName.StatusCode);
        Assert.Equal("tenant_name_in_use", await ReadErrorAsync(takenName));

        var nextName = $"Cedar West {Guid.NewGuid():N}";
        var rename = await SendAsync(
            HttpMethod.Patch,
            $"/tenants/{created.TenantId}",
            renamedBody.Token,
            new RenameTenantRequest(nextName));
        Assert.Equal(HttpStatusCode.OK, rename.StatusCode);

        var membershipsResponse = await SendAsync(HttpMethod.Get, "/memberships", renamedBody.Token);
        var memberships = await membershipsResponse.Content.ReadFromJsonAsync<List<MembershipResponse>>();
        Assert.Equal(2, memberships!.Count(item => item.UserId == sharedBody.UserId));

        var roleChange = await SendAsync(
            HttpMethod.Patch,
            $"/tenants/{secondTenant.TenantId}/users/{sharedBody.UserId}",
            renamedBody.Token,
            new UpdateMembershipRequest(nameof(MemberRole.BillingClerk)));
        Assert.Equal(HttpStatusCode.NoContent, roleChange.StatusCode);
        var asClerk = await _client.PostAsJsonAsync("/auth/login", new LoginRequest(sharedEmail, Password, secondName));
        var clerk = await asClerk.Content.ReadFromJsonAsync<LoginResponse>();
        Assert.Equal(nameof(MemberRole.BillingClerk), clerk!.Role);

        var removedMembership = await SendAsync(
            HttpMethod.Delete,
            $"/tenants/{secondTenant.TenantId}/users/{sharedBody.UserId}",
            renamedBody.Token);
        Assert.Equal(HttpStatusCode.NoContent, removedMembership.StatusCode);
        var stillShared = await _client.PostAsJsonAsync("/auth/login", new LoginRequest(sharedEmail, Password, nextName));
        Assert.Equal(HttpStatusCode.OK, stillShared.StatusCode);

        await AddMembershipAsync(adminId, created.TenantId, nextName, MemberRole.Operator);
        var deleted = await SendAsync(HttpMethod.Delete, $"/tenants/{created.TenantId}", renamedBody.Token);
        Assert.Equal(HttpStatusCode.NoContent, deleted.StatusCode);

        var adminRemains = await _client.PostAsJsonAsync("/auth/login", new LoginRequest(renamedEmail, "Next-pass-1", null));
        Assert.Equal(HttpStatusCode.OK, adminRemains.StatusCode);
        var operatorGone = await _client.PostAsJsonAsync("/auth/login", new LoginRequest(operatorEmail, Password, null));
        Assert.Equal(HttpStatusCode.Unauthorized, operatorGone.StatusCode);
        var sharedGone = await _client.PostAsJsonAsync("/auth/login", new LoginRequest(sharedEmail, Password, null));
        Assert.Equal(HttpStatusCode.Unauthorized, sharedGone.StatusCode);
        var secondRemains = await _client.PostAsJsonAsync("/auth/login", new LoginRequest(secondOperator, Password, null));
        Assert.Equal(HttpStatusCode.OK, secondRemains.StatusCode);
    }

    private async Task<HttpResponseMessage> SendAsync(HttpMethod method, string path, string token, object? body = null)
    {
        var request = new HttpRequestMessage(method, path);
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        if (body is not null)
            request.Content = JsonContent.Create(body);
        return await _client.SendAsync(request);
    }

    private async Task<string> CreatePlatformAdminAsync(string email, string password)
    {
        await using var scope = _factory.Services.CreateAsyncScope();
        var users = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        var db = scope.ServiceProvider.GetRequiredService<WaterFlowDbContext>();

        var user = new ApplicationUser { UserName = email, Email = email, EmailConfirmed = true };
        var created = await users.CreateAsync(user, password);
        Assert.True(created.Succeeded, string.Join(" ", created.Errors.Select(error => error.Description)));

        db.PlatformAdmins.Add(new PlatformAdmin { UserId = user.Id });
        await db.SaveChangesAsync();
        return user.Id;
    }

    private async Task AddMembershipAsync(string userId, Guid tenantId, string tenantName, MemberRole role)
    {
        await using var scope = _factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<WaterFlowDbContext>();
        if (!await db.Tenants.AnyAsync(item => item.Id == tenantId))
            db.Tenants.Add(new Tenant { Id = tenantId, Name = tenantName });
        db.Memberships.Add(new Membership
        {
            Id = Guid.NewGuid(),
            UserId = userId,
            TenantId = tenantId,
            Role = role
        });
        await db.SaveChangesAsync();
    }

    private async Task<string> CreateUserAsync(string email, string password, MemberRole role, Guid tenantId, string tenantName)
    {
        await using var scope = _factory.Services.CreateAsyncScope();
        var users = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        var db = scope.ServiceProvider.GetRequiredService<WaterFlowDbContext>();

        var tenant = await db.Tenants.SingleOrDefaultAsync(item => item.Id == tenantId);
        if (tenant is null)
        {
            db.Tenants.Add(new Tenant { Id = tenantId, Name = tenantName });
            await db.SaveChangesAsync();
        }

        var user = new ApplicationUser { UserName = email, Email = email, EmailConfirmed = true };
        var created = await users.CreateAsync(user, password);
        Assert.True(created.Succeeded, string.Join(" ", created.Errors.Select(error => error.Description)));

        db.Memberships.Add(new Membership
        {
            Id = Guid.NewGuid(),
            UserId = user.Id,
            TenantId = tenantId,
            Role = role
        });
        await db.SaveChangesAsync();
        return user.Id;
    }

    private static async Task<string?> ReadErrorAsync(HttpResponseMessage response)
    {
        using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        return document.RootElement.GetProperty("error").GetString();
    }
}
