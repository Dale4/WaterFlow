using System.Net.Http.Headers;
using System.Net.Http.Json;
using WaterFlow.Api.Auth;
using WaterFlow.Api.Data;

namespace WaterFlow.Api.Tests;

internal static class TestHosts
{
    public const string Platform = "localhost";

    public const string NewAvenueSlug = "newave";

    public static string Tenant(string slug) => $"{slug}.localhost";

    public static string SlugFor(Guid tenantId) => $"t{tenantId:N}";

    public static Tenant NewTenant(Guid id, string name, string? slug = null) =>
        new()
        {
            Id = id,
            Name = name,
            Slug = slug ?? (id == TenantIds.NewAvenue ? NewAvenueSlug : SlugFor(id))
        };
}

internal sealed class TokenHosts
{
    private readonly Dictionary<string, string> _hosts = new(StringComparer.Ordinal);

    public void Remember(string token, string slug) => _hosts[token] = TestHosts.Tenant(slug);

    public void Apply(HttpRequestMessage request, string? token)
    {
        if (token is not null && _hosts.TryGetValue(token, out var host))
            request.Headers.Host = host;
    }
}

internal static class TestLogin
{
    public static async Task<HttpResponseMessage> PostAsync(
        HttpClient client,
        string email,
        string password,
        string host)
    {
        var request = new HttpRequestMessage(HttpMethod.Post, "/auth/login")
        {
            Content = JsonContent.Create(new LoginRequest(email, password))
        };
        request.Headers.Host = host;
        return await client.SendAsync(request);
    }

    public static Task<HttpResponseMessage> PlatformAsync(HttpClient client, string email, string password) =>
        PostAsync(client, email, password, TestHosts.Platform);

    public static Task<HttpResponseMessage> TenantAsync(HttpClient client, string email, string password, string slug) =>
        PostAsync(client, email, password, TestHosts.Tenant(slug));

    public static HttpRequestMessage Authorized(string token, HttpMethod method, string path, TokenHosts hosts, object? body = null)
    {
        var request = new HttpRequestMessage(method, path);
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        hosts.Apply(request, token);
        if (body is not null)
            request.Content = JsonContent.Create(body);
        return request;
    }
}
