namespace WaterFlow.Api.Data;

public class Reading : ITenantOwned
{
    public long Id { get; set; }

    public Guid TenantId { get; set; }

    public Tenant Tenant { get; set; } = null!;

    public long ServiceLocationId { get; set; }

    public ServiceLocation ServiceLocation { get; set; } = null!;

    public long MeterId { get; set; }

    public Meter Meter { get; set; } = null!;

    public DateTimeOffset ReadAt { get; set; }

    public decimal RegisterValue { get; set; }

    public string? Unit { get; set; }

    public decimal? Multiplier { get; set; }

    public string Source { get; set; } = "";

    public string ReadType { get; set; } = "";

    public string? EnteredBy { get; set; }

    public DateTimeOffset EnteredAt { get; set; }

    public string? ReaderNote { get; set; }

    public string? Photo { get; set; }

    public string Status { get; set; } = "";

    public long? ReplacedByReadingId { get; set; }

    public Reading? ReplacedBy { get; set; }

    public bool Estimated { get; set; }

    public string? EstMethod { get; set; }

    public string? ImportBatchId { get; set; }
}
