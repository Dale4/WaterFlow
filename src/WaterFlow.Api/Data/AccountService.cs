namespace WaterFlow.Api.Data;

public class AccountService : ITenantOwned, IHasCreatedAt
{
    public long Id { get; set; }

    public Guid TenantId { get; set; }

    public Tenant Tenant { get; set; } = null!;

    public long ServiceLocationId { get; set; }

    public ServiceLocation ServiceLocation { get; set; } = null!;

    public long AccountId { get; set; }

    public Account Account { get; set; } = null!;

    public DateTimeOffset StartAt { get; set; }

    public decimal? StartReading { get; set; }

    public DateTimeOffset? EndAt { get; set; }

    public decimal? EndReading { get; set; }

    public string? Notes { get; set; }

    public DateTimeOffset CreatedAt { get; set; }
}
