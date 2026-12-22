using Microsoft.EntityFrameworkCore;
using WaterFlow.Api.Data;

namespace WaterFlow.Api.Auth;

public sealed class HostTenantMiddleware(RequestDelegate next)
{
    public async Task InvokeAsync(HttpContext context, CurrentTenant currentTenant, WaterFlowDbContext db)
    {
        if (IsHealth(context))
        {
            await next(context);
            return;
        }

        var resolution = HostTenant.Parse(context.Request.Host.Host);
        if (resolution.Kind == HostKind.Platform)
        {
            currentTenant.IsPlatform = true;
            await next(context);
            return;
        }

        if (resolution.Kind != HostKind.Tenant || string.IsNullOrWhiteSpace(resolution.Slug))
        {
            await WriteUnknownHost(context);
            return;
        }

        var tenant = await db.Tenants.AsNoTracking()
            .SingleOrDefaultAsync(item => item.Slug == resolution.Slug);
        if (tenant is null)
        {
            await WriteUnknownHost(context);
            return;
        }

        currentTenant.Id = tenant.Id;
        currentTenant.Slug = tenant.Slug;
        currentTenant.Name = tenant.Name;
        await next(context);
    }

    private static bool IsHealth(HttpContext context) =>
        context.Request.Path.Equals("/health", StringComparison.OrdinalIgnoreCase);

    private static async Task WriteUnknownHost(HttpContext context)
    {
        context.Response.StatusCode = StatusCodes.Status404NotFound;
        await context.Response.WriteAsJsonAsync(new ErrorResponse("unknown_host"));
    }
}
