using WaterFlow.Api.Auth;
using WaterFlow.Api.Data;

namespace WaterFlow.Api.Directory;

internal static class DirectoryText
{
    public static IResult? MissingTenant(CurrentTenant current)
    {
        if (current.Id != Guid.Empty)
            return null;

        return Results.Json(new ErrorResponse("tenant_required"), statusCode: StatusCodes.Status400BadRequest);
    }

    public static string Required(string? value) => value?.Trim() ?? "";

    public static string? Optional(string? value)
    {
        var trimmed = value?.Trim() ?? "";
        return trimmed.Length == 0 ? null : trimmed;
    }
}
