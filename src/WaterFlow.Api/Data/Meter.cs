namespace WaterFlow.Api.Data;

public class Meter : ITenantOwned, IHasCreatedAt, IHasUpdatedAt
{
    public long Id { get; set; }

    public Guid TenantId { get; set; }

    public Tenant Tenant { get; set; } = null!;

    public string Make { get; set; } = "";

    public string? Model { get; set; }

    public string? Size { get; set; }

    public string? Type { get; set; }

    public string SerialNo { get; set; } = "";

    public string SerialNoNormalized { get; set; } = "";

    public int? RegisterDigits { get; set; }

    public string? Unit { get; set; }

    public decimal? Multiplier { get; set; }

    public string Status { get; set; } = "";

    public DateOnly? PurchaseDate { get; set; }

    public DateTimeOffset CreatedAt { get; set; }

    public DateTimeOffset UpdatedAt { get; set; }

    public ICollection<MeterInstallation> Installations { get; set; } = [];

    public ICollection<RadioAssignment> RadioAssignments { get; set; } = [];

    public ICollection<Reading> Readings { get; set; } = [];
}
