namespace WaterFlow.Api.Data;

public class ServiceLocation : ITenantOwned, IHasCreatedAt, IHasUpdatedAt
{
    public long Id { get; set; }

    public Guid TenantId { get; set; }

    public Tenant Tenant { get; set; } = null!;

    public string LocationCode { get; set; } = "";

    public string LocationType { get; set; } = "";

    public string Status { get; set; } = "";

    public string? StreetAddress { get; set; }

    public string? Unit { get; set; }

    public string? City { get; set; }

    public string? State { get; set; }

    public string? Zip { get; set; }

    public string? Apn { get; set; }

    public decimal? Latitude { get; set; }

    public decimal? Longitude { get; set; }

    public string? ServiceSize { get; set; }

    public string? RateClass { get; set; }

    public string? PressureZone { get; set; }

    public string? Route { get; set; }

    public int? ReadSequence { get; set; }

    public string? ShutoffValveLocation { get; set; }

    public string? MeterBoxLocation { get; set; }

    public string? AccessNotes { get; set; }

    public string? Photo { get; set; }

    public DateOnly? ConnectedDate { get; set; }

    public DateOnly? DisconnectedDate { get; set; }

    public DateTimeOffset CreatedAt { get; set; }

    public DateTimeOffset UpdatedAt { get; set; }

    public ICollection<MeterInstallation> MeterInstallations { get; set; } = [];

    public ICollection<AccountService> AccountServices { get; set; } = [];

    public ICollection<Reading> Readings { get; set; } = [];
}
