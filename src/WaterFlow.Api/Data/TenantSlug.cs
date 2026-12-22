using System.Text.RegularExpressions;

namespace WaterFlow.Api.Data;

public static partial class TenantSlug
{
    public const int MaxLength = 63;

    private static readonly HashSet<string> Reserved = new(StringComparer.Ordinal)
    {
        "www",
        "api",
        "admin",
        "app",
        "dev",
        "mail",
        "waterflow",
        "waterflowsys"
    };

    public static bool TryNormalize(string? value, out string slug)
    {
        slug = value?.Trim().ToLowerInvariant() ?? "";
        if (slug.Length is 0 or > MaxLength)
            return false;
        if (Reserved.Contains(slug))
            return false;
        return DnsLabel().IsMatch(slug);
    }

    [GeneratedRegex("^[a-z0-9](?:[a-z0-9-]{0,61}[a-z0-9])?$", RegexOptions.CultureInvariant)]
    private static partial Regex DnsLabel();
}
