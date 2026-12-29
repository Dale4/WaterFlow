using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using WaterFlow.Api.Auth;
using WaterFlow.Api.Data;
using WaterFlow.Api.Documents;
using WaterFlow.Api.Identity;

namespace WaterFlow.Api.Tests;

public class DocumentIntegrationTests : IClassFixture<WaterFlowApiFactory>
{
    private const string Password = "Test-pass-1";

    private readonly WaterFlowApiFactory _factory;
    private readonly HttpClient _client;
    private readonly TokenHosts _hosts = new();

    public DocumentIntegrationTests(WaterFlowApiFactory factory)
    {
        _factory = factory;
        _client = factory.CreateClient();
    }

    [Fact]
    public async Task ListAndDownload_ArePublicOnTheTenantHost()
    {
        var (tenantId, token, slug) = await SignInAsync();
        var uploaded = await UploadAsync(token, "BoardMeetingMinutes", "November 2024 minutes", "2024-11-21", "minutes.pdf", "November minutes");

        var list = await SendPublicAsync(HttpMethod.Get, "/documents", slug);
        Assert.Equal(HttpStatusCode.OK, list.StatusCode);
        var rows = await list.Content.ReadFromJsonAsync<DocumentListItem[]>();
        Assert.NotNull(rows);
        var row = Assert.Single(rows);
        Assert.Equal(uploaded.Id, row.Id);
        Assert.Equal("BoardMeetingMinutes", row.Category);
        Assert.Equal("November 2024 minutes", row.Title);
        Assert.Equal(new DateOnly(2024, 11, 21), row.DocumentDate);
        Assert.Equal("minutes.pdf", row.FileName);

        var download = await SendPublicAsync(HttpMethod.Get, $"/documents/{uploaded.Id}/file", slug);
        Assert.Equal(HttpStatusCode.OK, download.StatusCode);
        Assert.Equal("application/pdf", download.Content.Headers.ContentType?.MediaType);
        Assert.Equal("November minutes", Encoding.UTF8.GetString(await download.Content.ReadAsByteArrayAsync()));
        Assert.Equal("attachment", download.Content.Headers.ContentDisposition?.DispositionType);
        Assert.Equal(tenantId, (await FindAsync(tenantId, uploaded.Id)).TenantId);
    }

    [Fact]
    public async Task Download_InlineModeOmitsTheAttachmentName()
    {
        var (_, token, slug) = await SignInAsync();
        var uploaded = await UploadAsync(token, "WaterQuality", "2024 CCR", "2024-06-01", "ccr.pdf", "ccr-bytes");

        var inline = await SendPublicAsync(HttpMethod.Get, $"/documents/{uploaded.Id}/file?mode=inline", slug);
        Assert.Equal(HttpStatusCode.OK, inline.StatusCode);
        Assert.Equal("application/pdf", inline.Content.Headers.ContentType?.MediaType);
        Assert.Equal("ccr-bytes", Encoding.UTF8.GetString(await inline.Content.ReadAsByteArrayAsync()));
        Assert.NotEqual("attachment", inline.Content.Headers.ContentDisposition?.DispositionType);

        var attachment = await SendPublicAsync(HttpMethod.Get, $"/documents/{uploaded.Id}/file?mode=attachment", slug);
        Assert.Equal(HttpStatusCode.OK, attachment.StatusCode);
        Assert.Equal("attachment", attachment.Content.Headers.ContentDisposition?.DispositionType);
        Assert.Equal("ccr.pdf", attachment.Content.Headers.ContentDisposition?.FileName?.Trim('"'));
    }

    [Fact]
    public async Task List_ReturnsNewestDocumentsFirst()
    {
        var (_, token, slug) = await SignInAsync();
        await UploadAsync(token, "BoardMeetingMinutes", "December 2013", "2013-12-19", "old.pdf", "old");
        await UploadAsync(token, "BoardMeetingMinutes", "November 2024", "2024-11-21", "new.pdf", "new");
        await UploadAsync(token, "Notices", "Rate notice", "2024-06-01", "notice.pdf", "notice");

        var list = await SendPublicAsync(HttpMethod.Get, "/documents", slug);
        var rows = await list.Content.ReadFromJsonAsync<DocumentListItem[]>();
        Assert.NotNull(rows);
        Assert.Equal(["November 2024", "Rate notice", "December 2013"], rows.Select(row => row.Title).ToArray());
    }

    [Fact]
    public async Task UploadAndDelete_RequireAnOperator()
    {
        var anonymous = await _client.PostAsync("/documents", new MultipartFormDataContent());
        Assert.Equal(HttpStatusCode.Unauthorized, anonymous.StatusCode);

        var (_, operatorToken, slug) = await SignInAsync();
        var uploaded = await UploadAsync(operatorToken, "WaterQuality", "2024 CCR", "2025-05-07", "ccr.pdf", "ccr");

        var (_, homeownerToken, _) = await SignInAsync(MemberRole.Homeowner, slug);
        var forbiddenUpload = await UploadResponseAsync(homeownerToken, "WaterQuality", "Nope", "2025-01-01", "ccr.pdf", "ccr");
        Assert.Equal(HttpStatusCode.Forbidden, forbiddenUpload.StatusCode);

        var forbiddenDelete = await SendAsync(HttpMethod.Delete, $"/documents/{uploaded.Id}", homeownerToken);
        Assert.Equal(HttpStatusCode.Forbidden, forbiddenDelete.StatusCode);

        var (_, clerkToken, _) = await SignInAsync(MemberRole.BillingClerk, slug);
        var clerkUpload = await UploadResponseAsync(clerkToken, "WaterQuality", "Nope", "2025-01-01", "ccr.pdf", "ccr");
        Assert.Equal(HttpStatusCode.Forbidden, clerkUpload.StatusCode);

        var clerkDelete = await SendAsync(HttpMethod.Delete, $"/documents/{uploaded.Id}", clerkToken);
        Assert.Equal(HttpStatusCode.Forbidden, clerkDelete.StatusCode);

        var (_, boardToken, _) = await SignInAsync(MemberRole.Board, slug);
        var boardUpload = await UploadResponseAsync(boardToken, "WaterQuality", "Nope", "2025-01-01", "ccr.pdf", "ccr");
        Assert.Equal(HttpStatusCode.Forbidden, boardUpload.StatusCode);

        var deleted = await SendAsync(HttpMethod.Delete, $"/documents/{uploaded.Id}", operatorToken);
        Assert.Equal(HttpStatusCode.NoContent, deleted.StatusCode);

        var list = await SendPublicAsync(HttpMethod.Get, "/documents", slug);
        var rows = await list.Content.ReadFromJsonAsync<DocumentListItem[]>();
        Assert.NotNull(rows);
        Assert.Empty(rows);
    }

    [Fact]
    public async Task Documents_StayInsideTheTenant()
    {
        var (_, firstToken, firstSlug) = await SignInAsync();
        var uploaded = await UploadAsync(firstToken, "BylawsAndCompanyInfo", "ByLaws", "2020-01-01", "bylaws.pdf", "bylaws");

        var (_, otherToken, otherSlug) = await SignInAsync();
        var otherList = await SendPublicAsync(HttpMethod.Get, "/documents", otherSlug);
        var otherRows = await otherList.Content.ReadFromJsonAsync<DocumentListItem[]>();
        Assert.NotNull(otherRows);
        Assert.Empty(otherRows);

        var otherDownload = await SendPublicAsync(HttpMethod.Get, $"/documents/{uploaded.Id}/file", otherSlug);
        Assert.Equal(HttpStatusCode.NotFound, otherDownload.StatusCode);

        var otherDelete = await SendAsync(HttpMethod.Delete, $"/documents/{uploaded.Id}", otherToken);
        Assert.Equal(HttpStatusCode.NotFound, otherDelete.StatusCode);

        var firstList = await SendPublicAsync(HttpMethod.Get, "/documents", firstSlug);
        var firstRows = await firstList.Content.ReadFromJsonAsync<DocumentListItem[]>();
        Assert.NotNull(firstRows);
        Assert.Single(firstRows);
    }

    [Fact]
    public async Task Upload_RejectsMissingFieldsAndUnsupportedFiles()
    {
        var (_, token, _) = await SignInAsync();

        var missingTitle = await UploadResponseAsync(token, "Notices", " ", "2024-01-01", "notice.pdf", "notice");
        Assert.Equal(HttpStatusCode.BadRequest, missingTitle.StatusCode);
        Assert.Equal("title_required", await ReadErrorAsync(missingTitle));

        var badCategory = await UploadResponseAsync(token, "Unknown", "Notice", "2024-01-01", "notice.pdf", "notice");
        Assert.Equal(HttpStatusCode.BadRequest, badCategory.StatusCode);
        Assert.Equal("invalid_category", await ReadErrorAsync(badCategory));

        var badDate = await UploadResponseAsync(token, "Notices", "Notice", "not-a-date", "notice.pdf", "notice");
        Assert.Equal(HttpStatusCode.BadRequest, badDate.StatusCode);
        Assert.Equal("invalid_document_date", await ReadErrorAsync(badDate));

        var badType = await UploadResponseAsync(token, "Notices", "Notice", "2024-01-01", "notice.exe", "notice");
        Assert.Equal(HttpStatusCode.BadRequest, badType.StatusCode);
        Assert.Equal("invalid_file_type", await ReadErrorAsync(badType));
    }

    private async Task<DocumentListItem> UploadAsync(
        string token,
        string category,
        string title,
        string documentDate,
        string fileName,
        string content)
    {
        var response = await UploadResponseAsync(token, category, title, documentDate, fileName, content);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<DocumentListItem>();
        Assert.NotNull(body);
        return body;
    }

    private async Task<HttpResponseMessage> UploadResponseAsync(
        string token,
        string category,
        string title,
        string documentDate,
        string fileName,
        string content)
    {
        var request = TestLogin.Authorized(token, HttpMethod.Post, "/documents", _hosts);
        var form = new MultipartFormDataContent();
        form.Add(new StringContent(title), "title");
        form.Add(new StringContent(category), "category");
        form.Add(new StringContent(documentDate), "documentDate");
        var file = new ByteArrayContent(Encoding.UTF8.GetBytes(content));
        file.Headers.ContentType = new MediaTypeHeaderValue("application/pdf");
        form.Add(file, "file", fileName);
        request.Content = form;
        return await _client.SendAsync(request);
    }

    private async Task<(Guid TenantId, string Token, string Slug)> SignInAsync(
        MemberRole role = MemberRole.Operator,
        string? existingSlug = null)
    {
        var tenantId = Guid.NewGuid();
        var email = $"documents-{Guid.NewGuid():N}@example.com";
        var slug = existingSlug ?? TestHosts.SlugFor(tenantId);
        tenantId = await CreateUserAsync(email, role, tenantId, $"Documents {tenantId:N}", slug);

        var login = await TestLogin.TenantAsync(_client, email, Password, slug);
        Assert.Equal(HttpStatusCode.OK, login.StatusCode);
        var body = await login.Content.ReadFromJsonAsync<LoginResponse>();
        Assert.NotNull(body);
        _hosts.Remember(body.Token, slug);
        return (tenantId, body.Token, slug);
    }

    private async Task<Guid> CreateUserAsync(string email, MemberRole role, Guid tenantId, string tenantName, string slug)
    {
        await using var scope = _factory.Services.CreateAsyncScope();
        var users = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        var db = scope.ServiceProvider.GetRequiredService<WaterFlowDbContext>();
        var existing = await db.Tenants.SingleOrDefaultAsync(tenant => tenant.Slug == slug);
        if (existing is null)
        {
            db.Tenants.Add(TestHosts.NewTenant(tenantId, tenantName, slug));
            await db.SaveChangesAsync();
        }
        else
        {
            tenantId = existing.Id;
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
        return tenantId;
    }

    private async Task<HttpResponseMessage> SendPublicAsync(HttpMethod method, string path, string slug)
    {
        var request = new HttpRequestMessage(method, path);
        request.Headers.Host = TestHosts.Tenant(slug);
        return await _client.SendAsync(request);
    }

    private async Task<HttpResponseMessage> SendAsync(HttpMethod method, string path, string token)
    {
        var request = TestLogin.Authorized(token, method, path, _hosts);
        return await _client.SendAsync(request);
    }

    private async Task<SiteDocument> FindAsync(Guid tenantId, long id)
    {
        await using var scope = _factory.Services.CreateAsyncScope();
        var current = scope.ServiceProvider.GetRequiredService<CurrentTenant>();
        var db = scope.ServiceProvider.GetRequiredService<WaterFlowDbContext>();
        current.Id = tenantId;
        return await db.SiteDocuments.SingleAsync(document => document.Id == id);
    }

    private static async Task<string?> ReadErrorAsync(HttpResponseMessage response)
    {
        using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        return document.RootElement.GetProperty("error").GetString();
    }
}
