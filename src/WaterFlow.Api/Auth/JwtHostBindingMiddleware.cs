using WaterFlow.Api.Data;

namespace WaterFlow.Api.Auth;

public sealed class JwtHostBindingMiddleware(RequestDelegate next)
{
    public async Task InvokeAsync(HttpContext context, CurrentTenant currentTenant)
    {
        if (context.User.Identity?.IsAuthenticated == true)
        {
            var tenantClaim = context.User.FindFirst(AuthClaimTypes.TenantId)?.Value;
            var platformRole = context.User.FindFirst(AuthClaimTypes.PlatformRole)?.Value;
            var hasTenant = Guid.TryParse(tenantClaim, out var tokenTenantId);

            if (currentTenant.IsPlatform)
            {
                if (hasTenant || platformRole != AuthClaimTypes.PlatformAdmin)
                {
                    context.Response.StatusCode = StatusCodes.Status401Unauthorized;
                    return;
                }
            }
            else if (!hasTenant || tokenTenantId != currentTenant.Id)
            {
                context.Response.StatusCode = StatusCodes.Status401Unauthorized;
                return;
            }
        }

        await next(context);
    }
}
