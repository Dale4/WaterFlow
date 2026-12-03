namespace WaterFlow.Api.Data;

public class Account : ITenantOwned, IHasCreatedAt, IHasUpdatedAt
{
    public long Id { get; set; }

    public Guid TenantId { get; set; }

    public Tenant Tenant { get; set; } = null!;

    public string AccountNumber { get; set; } = "";

    public string Name { get; set; } = "";

    public string? AccountType { get; set; }

    public string? MailingAddress { get; set; }

    public string? MailingCity { get; set; }

    public string? MailingState { get; set; }

    public string? MailingZip { get; set; }

    public string? Phone { get; set; }

    public string? Email { get; set; }

    public string? BillingPreference { get; set; }

    public string Status { get; set; } = "";

    public DateOnly? OpenedDate { get; set; }

    public DateOnly? ClosedDate { get; set; }

    public DateTimeOffset CreatedAt { get; set; }

    public DateTimeOffset UpdatedAt { get; set; }

    public ICollection<AccountService> AccountServices { get; set; } = [];
}
