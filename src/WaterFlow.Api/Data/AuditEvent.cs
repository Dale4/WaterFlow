namespace WaterFlow.Api.Data;

public class AuditEvent : ITenantOwned
{
    public long Id { get; set; }

    public Guid TenantId { get; set; }

    public Tenant Tenant { get; set; } = null!;

    public DateTimeOffset OccurredAt { get; set; }

    public string UserId { get; set; } = "";

    public string UserEmail { get; set; } = "";

    public string Action { get; set; } = "";

    public string RecordType { get; set; } = "";

    public string RecordId { get; set; } = "";

    public string RecordLabel { get; set; } = "";

    public string? Detail { get; set; }

    public string CorrelationId { get; set; } = "";

    public long? AccountId { get; set; }

    public long? ServiceLocationId { get; set; }
}
