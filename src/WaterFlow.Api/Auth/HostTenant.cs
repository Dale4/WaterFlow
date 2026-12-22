namespace WaterFlow.Api.Auth;

public enum HostKind
{
    Unknown,
    Platform,
    Tenant
}

public readonly record struct HostResolution(HostKind Kind, string? Slug)
{
    public static HostResolution Unknown { get; } = new(HostKind.Unknown, null);

    public static HostResolution Platform { get; } = new(HostKind.Platform, null);

    public static HostResolution Tenant(string slug) => new(HostKind.Tenant, slug);
}

public static class HostTenant
{
    public static HostResolution Parse(string? host)
    {
        var value = host?.Trim().TrimEnd('.').ToLowerInvariant() ?? "";
        if (value.Length == 0)
            return HostResolution.Unknown;

        if (IsPlatform(value))
            return HostResolution.Platform;

        if (TryTenantSlug(value, ".dev.waterflowsys.com", out var slug)
            || TryTenantSlug(value, ".waterflowsys.com", out slug)
            || TryTenantSlug(value, ".localhost", out slug))
        {
            return HostResolution.Tenant(slug);
        }

        return HostResolution.Unknown;
    }

    private static bool IsPlatform(string host) =>
        host is "waterflowsys.com"
            or "www.waterflowsys.com"
            or "dev.waterflowsys.com"
            or "waterflowsys.localhost"
            or "localhost";

    private static bool TryTenantSlug(string host, string suffix, out string slug)
    {
        slug = "";
        if (!host.EndsWith(suffix, StringComparison.Ordinal))
            return false;

        slug = host[..^suffix.Length];
        return slug.Length > 0 && !slug.Contains('.');
    }
}
