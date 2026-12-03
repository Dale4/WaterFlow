namespace WaterFlow.Api.Data;

public class RadioAssignment : ITenantOwned, IHasCreatedAt
{
    public long Id { get; set; }

    public Guid TenantId { get; set; }

    public Tenant Tenant { get; set; } = null!;

    public long MeterId { get; set; }

    public Meter Meter { get; set; } = null!;

    public long RadioId { get; set; }

    public Radio Radio { get; set; } = null!;

    public DateTimeOffset StartAt { get; set; }

    public DateTimeOffset? EndAt { get; set; }

    public string? Notes { get; set; }

    public DateTimeOffset CreatedAt { get; set; }
}
