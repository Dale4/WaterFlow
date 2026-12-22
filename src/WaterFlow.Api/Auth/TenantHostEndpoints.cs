using WaterFlow.Api.Data;

namespace WaterFlow.Api.Auth;

public static class TenantHostEndpoints
{
    public static void MapTenantHostEndpoints(this WebApplication app)
    {
        app.MapGet("/tenant", GetHostTenant);
    }

    private static IResult GetHostTenant(CurrentTenant current)
    {
        if (current.IsPlatform || current.Id == Guid.Empty || current.Slug is null || current.Name is null)
            return Results.NotFound();

        return Results.Ok(new HostTenantResponse(current.Name, current.Slug));
    }
}

public sealed record HostTenantResponse(string Name, string Slug);
