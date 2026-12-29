namespace WaterFlow.Api.Data;

public class SiteDocument : ITenantOwned, IHasCreatedAt, IHasUpdatedAt
{
    public long Id { get; set; }

    public Guid TenantId { get; set; }

    public Tenant Tenant { get; set; } = null!;

    public DocumentCategory Category { get; set; }

    public string Title { get; set; } = "";

    public DateOnly DocumentDate { get; set; }

    public string FileName { get; set; } = "";

    public string ContentType { get; set; } = "";

    public long SizeBytes { get; set; }

    public byte[] Content { get; set; } = [];

    public DateTimeOffset CreatedAt { get; set; }

    public DateTimeOffset UpdatedAt { get; set; }
}
