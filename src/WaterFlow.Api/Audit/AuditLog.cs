using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using WaterFlow.Api.Data;

namespace WaterFlow.Api.Audit;

public static class AuditLog
{
    public static Task WriteAsync(
        WaterFlowDbContext db,
        CurrentTenant current,
        HttpContext http,
        string action,
        string recordType,
        string recordId,
        string recordLabel,
        string? detail,
        CancellationToken cancellationToken,
        long? accountId = null,
        long? serviceLocationId = null)
    {
        var userId = http.User.FindFirst(JwtRegisteredClaimNames.Sub)?.Value
            ?? http.User.FindFirst(ClaimTypes.NameIdentifier)?.Value
            ?? "";
        var email = http.User.FindFirst(JwtRegisteredClaimNames.Email)?.Value
            ?? http.User.FindFirst(ClaimTypes.Email)?.Value
            ?? "";
        return WriteAsync(
            db,
            current.Id,
            userId,
            email,
            http.TraceIdentifier,
            action,
            recordType,
            recordId,
            recordLabel,
            detail,
            cancellationToken,
            accountId,
            serviceLocationId);
    }

    public static async Task WriteAsync(
        WaterFlowDbContext db,
        Guid tenantId,
        string userId,
        string userEmail,
        string correlationId,
        string action,
        string recordType,
        string recordId,
        string recordLabel,
        string? detail,
        CancellationToken cancellationToken,
        long? accountId = null,
        long? serviceLocationId = null)
    {
        if (tenantId == Guid.Empty)
            return;

        db.AuditEvents.Add(new AuditEvent
        {
            TenantId = tenantId,
            OccurredAt = DateTimeOffset.UtcNow,
            UserId = userId,
            UserEmail = userEmail,
            Action = action,
            RecordType = recordType,
            RecordId = recordId,
            RecordLabel = recordLabel,
            Detail = detail,
            CorrelationId = correlationId,
            AccountId = accountId,
            ServiceLocationId = serviceLocationId
        });
        await db.SaveChangesAsync(cancellationToken);
    }
}
