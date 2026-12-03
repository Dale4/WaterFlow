namespace WaterFlow.Api.Data;

public class MeterInstallation : ITenantOwned, IHasCreatedAt
{
    public long Id { get; set; }

    public Guid TenantId { get; set; }

    public Tenant Tenant { get; set; } = null!;

    public long ServiceLocationId { get; set; }

    public ServiceLocation ServiceLocation { get; set; } = null!;

    public long MeterId { get; set; }

    public Meter Meter { get; set; } = null!;

    public DateTimeOffset StartAt { get; set; }

    public DateTimeOffset? EndAt { get; set; }

    public decimal? InstallReading { get; set; }

    public decimal? FinalReading { get; set; }

    public string? Notes { get; set; }

    public DateTimeOffset CreatedAt { get; set; }
}
