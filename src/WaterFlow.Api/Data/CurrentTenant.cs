namespace WaterFlow.Api.Data;

public sealed class CurrentTenant
{
    public Guid Id { get; set; }

    public string? Slug { get; set; }

    public string? Name { get; set; }

    public bool IsPlatform { get; set; }
}
