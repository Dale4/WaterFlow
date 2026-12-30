using System.Text;
using Microsoft.EntityFrameworkCore;
using WaterFlow.Api.Audit;
using WaterFlow.Api.Auth;
using WaterFlow.Api.Data;

namespace WaterFlow.Api.Import;

public static class ImportEndpoints
{
    public const long MaxFileBytes = 5 * 1024 * 1024;

    public static void MapImportEndpoints(this WebApplication app)
    {
        var group = app.MapGroup("/imports").RequireAuthorization("CanWrite").DisableAntiforgery();
        group.MapGet("/status", Status);
        group.MapPost("/accounts/preview", (HttpRequest request, WaterFlowDbContext db, CurrentTenant current, CancellationToken cancellationToken) =>
            Preview(request, db, current, DataImport.PreviewAccountsAsync, cancellationToken));
        group.MapPost("/accounts", (HttpRequest request, WaterFlowDbContext db, CurrentTenant current, HttpContext http, CancellationToken cancellationToken) =>
            Commit(request, db, current, http, "Accounts", DataImport.CommitAccountsAsync, cancellationToken));
        group.MapPost("/service-locations/preview", (HttpRequest request, WaterFlowDbContext db, CurrentTenant current, CancellationToken cancellationToken) =>
            Preview(request, db, current, DataImport.PreviewServiceLocationsAsync, cancellationToken));
        group.MapPost("/service-locations", (HttpRequest request, WaterFlowDbContext db, CurrentTenant current, HttpContext http, CancellationToken cancellationToken) =>
            Commit(request, db, current, http, "Service locations", DataImport.CommitServiceLocationsAsync, cancellationToken));
        group.MapPost("/account-services/preview", (HttpRequest request, WaterFlowDbContext db, CurrentTenant current, CancellationToken cancellationToken) =>
            Preview(request, db, current, DataImport.PreviewAccountServicesAsync, cancellationToken));
        group.MapPost("/account-services", (HttpRequest request, WaterFlowDbContext db, CurrentTenant current, HttpContext http, CancellationToken cancellationToken) =>
            Commit(request, db, current, http, "Account services", DataImport.CommitAccountServicesAsync, cancellationToken));
        group.MapPost("/meters/preview", (HttpRequest request, WaterFlowDbContext db, CurrentTenant current, CancellationToken cancellationToken) =>
            Preview(request, db, current, DataImport.PreviewMetersAsync, cancellationToken));
        group.MapPost("/meters", (HttpRequest request, WaterFlowDbContext db, CurrentTenant current, HttpContext http, CancellationToken cancellationToken) =>
            Commit(request, db, current, http, "Meters", DataImport.CommitMetersAsync, cancellationToken));
        group.MapPost("/readings/preview", (HttpRequest request, WaterFlowDbContext db, CurrentTenant current, CancellationToken cancellationToken) =>
            Preview(request, db, current, DataImport.PreviewReadingsAsync, cancellationToken));
        group.MapPost("/readings", (HttpRequest request, WaterFlowDbContext db, CurrentTenant current, HttpContext http, CancellationToken cancellationToken) =>
            Commit(request, db, current, http, "Readings", DataImport.CommitReadingsAsync, cancellationToken));
    }

    private static async Task<IResult> Status(WaterFlowDbContext db, CurrentTenant current, CancellationToken cancellationToken)
    {
        if (current.Id == Guid.Empty)
            return Results.Json(new ErrorResponse("tenant_required"), statusCode: StatusCodes.Status400BadRequest);

        var accounts = await db.Accounts.CountAsync(cancellationToken);
        var locations = await db.ServiceLocations.CountAsync(cancellationToken);
        var services = await db.AccountServices.CountAsync(cancellationToken);
        var meters = await db.Meters.CountAsync(cancellationToken);
        var readings = await db.Readings.CountAsync(cancellationToken);
        return Results.Ok(new ImportStatusResponse(accounts, locations, services, meters, readings));
    }

    private static async Task<IResult> Preview(
        HttpRequest request,
        WaterFlowDbContext db,
        CurrentTenant current,
        Func<WaterFlowDbContext, Guid, string, CancellationToken, Task<ImportResult>> preview,
        CancellationToken cancellationToken)
    {
        if (current.Id == Guid.Empty)
            return Results.Json(new ErrorResponse("tenant_required"), statusCode: StatusCodes.Status400BadRequest);

        var csv = await ReadCsvAsync(request, cancellationToken);
        if (csv.Error is not null)
            return csv.Error;

        return Results.Ok(await preview(db, current.Id, csv.Text ?? "", cancellationToken));
    }

    private static async Task<IResult> Commit(
        HttpRequest request,
        WaterFlowDbContext db,
        CurrentTenant current,
        HttpContext http,
        string importKind,
        Func<WaterFlowDbContext, Guid, string, CancellationToken, Task<ImportResult>> commit,
        CancellationToken cancellationToken)
    {
        if (current.Id == Guid.Empty)
            return Results.Json(new ErrorResponse("tenant_required"), statusCode: StatusCodes.Status400BadRequest);

        var csv = await ReadCsvAsync(request, cancellationToken);
        if (csv.Error is not null)
            return csv.Error;

        var result = await commit(db, current.Id, csv.Text ?? "", cancellationToken);
        if (result.ErrorRows > 0)
            return Results.Json(result, statusCode: StatusCodes.Status400BadRequest);

        await AuditLog.WriteAsync(
            db,
            current,
            http,
            "Import saved",
            "import",
            importKind,
            importKind,
            $"{result.SavedRows} saved",
            cancellationToken);
        return Results.Ok(result);
    }

    private static async Task<CsvRead> ReadCsvAsync(HttpRequest request, CancellationToken cancellationToken)
    {
        if (!request.HasFormContentType)
            return CsvRead.Fail(Results.Json(new ErrorResponse("file_required"), statusCode: StatusCodes.Status400BadRequest));

        IFormCollection form;
        try
        {
            form = await request.ReadFormAsync(cancellationToken);
        }
        catch (InvalidDataException)
        {
            return CsvRead.Fail(Results.Json(new ErrorResponse("file_required"), statusCode: StatusCodes.Status400BadRequest));
        }
        catch (BadHttpRequestException)
        {
            return CsvRead.Fail(Results.Json(new ErrorResponse("file_required"), statusCode: StatusCodes.Status400BadRequest));
        }

        var file = form.Files.GetFile("file");
        if (file is null || file.Length == 0)
            return CsvRead.Fail(Results.Json(new ErrorResponse("file_required"), statusCode: StatusCodes.Status400BadRequest));
        if (file.Length > MaxFileBytes)
            return CsvRead.Fail(Results.Json(new ErrorResponse("file_too_large"), statusCode: StatusCodes.Status400BadRequest));

        using var reader = new StreamReader(file.OpenReadStream(), Encoding.UTF8, detectEncodingFromByteOrderMarks: true);
        var text = await reader.ReadToEndAsync(cancellationToken);
        return new CsvRead(null, text);
    }

    private sealed record CsvRead(IResult? Error, string? Text)
    {
        public static CsvRead Fail(IResult error) => new(error, null);
    }
}

public sealed record ImportStatusResponse(
    int AccountCount,
    int ServiceLocationCount,
    int AccountServiceCount,
    int MeterCount,
    int ReadingCount);
