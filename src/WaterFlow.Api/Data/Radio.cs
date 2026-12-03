namespace WaterFlow.Api.Data;

public class Radio : ITenantOwned, IHasCreatedAt, IHasUpdatedAt
{
    public long Id { get; set; }

    public Guid TenantId { get; set; }

    public Tenant Tenant { get; set; } = null!;

    public string DevEui { get; set; } = "";

    public string? JoinEui { get; set; }

    public string? Make { get; set; }

    public string? Model { get; set; }

    public string? DeviceClass { get; set; }

    public string Status { get; set; } = "";

    public string? IotCoreDeviceId { get; set; }

    public DateTimeOffset CreatedAt { get; set; }

    public DateTimeOffset UpdatedAt { get; set; }

    public ICollection<RadioAssignment> Assignments { get; set; } = [];
}
