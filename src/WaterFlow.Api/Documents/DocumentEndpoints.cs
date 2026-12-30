using Microsoft.EntityFrameworkCore;
using WaterFlow.Api.Audit;
using WaterFlow.Api.Auth;
using WaterFlow.Api.Data;
using WaterFlow.Api.Directory;

namespace WaterFlow.Api.Documents;

public static class DocumentEndpoints
{
    public const long MaxFileBytes = 20 * 1024 * 1024;

    private static readonly HashSet<string> AllowedExtensions = new(StringComparer.OrdinalIgnoreCase)
    {
        ".pdf", ".doc", ".docx", ".ppt", ".pptx", ".xls", ".xlsx",
        ".jpg", ".jpeg", ".png", ".gif", ".webp", ".txt"
    };

    public static void MapDocumentEndpoints(this WebApplication app)
    {
        var group = app.MapGroup("/documents");
        group.MapGet("/", List);
        group.MapGet("/{id:long}/file", Download);
        group.MapPost("/", Upload).RequireAuthorization("Operator").DisableAntiforgery();
        group.MapDelete("/{id:long}", Delete).RequireAuthorization("Operator");
    }

    private static async Task<IResult> List(
        WaterFlowDbContext db,
        CurrentTenant current,
        CancellationToken cancellationToken)
    {
        if (DirectoryText.MissingTenant(current) is { } missing)
            return missing;

        var rows = await db.SiteDocuments.AsNoTracking()
            .OrderByDescending(document => document.DocumentDate)
            .ThenByDescending(document => document.Id)
            .Select(document => new DocumentListItem(
                document.Id,
                document.Category.ToString(),
                document.Title,
                document.DocumentDate,
                document.FileName,
                document.ContentType,
                document.SizeBytes))
            .ToListAsync(cancellationToken);

        return Results.Ok(rows);
    }

    private static async Task<IResult> Download(
        long id,
        string? mode,
        WaterFlowDbContext db,
        CurrentTenant current,
        CancellationToken cancellationToken)
    {
        if (DirectoryText.MissingTenant(current) is { } missing)
            return missing;

        var document = await db.SiteDocuments.AsNoTracking()
            .SingleOrDefaultAsync(item => item.Id == id, cancellationToken);
        if (document is null)
            return Results.NotFound();

        var inline = string.Equals(mode, "inline", StringComparison.OrdinalIgnoreCase);
        return inline
            ? Results.File(document.Content, document.ContentType)
            : Results.File(document.Content, document.ContentType, document.FileName);
    }

    private static async Task<IResult> Upload(
        HttpRequest request,
        WaterFlowDbContext db,
        CurrentTenant current,
        HttpContext http,
        CancellationToken cancellationToken)
    {
        if (DirectoryText.MissingTenant(current) is { } missing)
            return missing;

        var form = await ReadFormAsync(request, cancellationToken);
        if (form.Error is not null)
            return form.Error;

        var title = DirectoryText.Required(form.Form!["title"]);
        if (title.Length == 0)
            return Results.Json(new ErrorResponse("title_required"), statusCode: StatusCodes.Status400BadRequest);
        if (title.Length > 200)
            return Results.Json(new ErrorResponse("title_too_long"), statusCode: StatusCodes.Status400BadRequest);

        if (!DocumentCategories.TryParse(form.Form["category"], out var category))
            return Results.Json(new ErrorResponse("invalid_category"), statusCode: StatusCodes.Status400BadRequest);

        if (!DateOnly.TryParse(form.Form["documentDate"], out var documentDate))
            return Results.Json(new ErrorResponse("invalid_document_date"), statusCode: StatusCodes.Status400BadRequest);

        var file = form.Form.Files.GetFile("file");
        if (file is null || file.Length == 0)
            return Results.Json(new ErrorResponse("file_required"), statusCode: StatusCodes.Status400BadRequest);
        if (file.Length > MaxFileBytes)
            return Results.Json(new ErrorResponse("file_too_large"), statusCode: StatusCodes.Status400BadRequest);

        var fileName = Path.GetFileName(file.FileName);
        var extension = Path.GetExtension(fileName);
        if (fileName.Length == 0 || !AllowedExtensions.Contains(extension))
            return Results.Json(new ErrorResponse("invalid_file_type"), statusCode: StatusCodes.Status400BadRequest);

        await using var stream = file.OpenReadStream();
        using var buffer = new MemoryStream();
        await stream.CopyToAsync(buffer, cancellationToken);
        var content = buffer.ToArray();

        var document = new SiteDocument
        {
            TenantId = current.Id,
            Category = category,
            Title = title,
            DocumentDate = documentDate,
            FileName = fileName,
            ContentType = ContentTypeFor(file, extension),
            SizeBytes = content.LongLength,
            Content = content
        };
        db.SiteDocuments.Add(document);
        await db.SaveChangesAsync(cancellationToken);
        await AuditLog.WriteAsync(
            db,
            current,
            http,
            "Document uploaded",
            "document",
            document.Id.ToString(),
            document.Title,
            document.Category.ToString(),
            cancellationToken);

        return Results.Ok(new DocumentListItem(
            document.Id,
            document.Category.ToString(),
            document.Title,
            document.DocumentDate,
            document.FileName,
            document.ContentType,
            document.SizeBytes));
    }

    private static async Task<IResult> Delete(
        long id,
        WaterFlowDbContext db,
        CurrentTenant current,
        HttpContext http,
        CancellationToken cancellationToken)
    {
        if (DirectoryText.MissingTenant(current) is { } missing)
            return missing;

        var document = await db.SiteDocuments.SingleOrDefaultAsync(item => item.Id == id, cancellationToken);
        if (document is null)
            return Results.NotFound();

        var title = document.Title;
        var documentId = document.Id;
        db.SiteDocuments.Remove(document);
        await db.SaveChangesAsync(cancellationToken);
        await AuditLog.WriteAsync(
            db,
            current,
            http,
            "Document removed",
            "document",
            documentId.ToString(),
            title,
            null,
            cancellationToken);
        return Results.NoContent();
    }

    private static async Task<FormRead> ReadFormAsync(HttpRequest request, CancellationToken cancellationToken)
    {
        if (!request.HasFormContentType)
            return FormRead.Fail(Results.Json(new ErrorResponse("file_required"), statusCode: StatusCodes.Status400BadRequest));

        try
        {
            return new FormRead(null, await request.ReadFormAsync(cancellationToken));
        }
        catch (InvalidDataException)
        {
            return FormRead.Fail(Results.Json(new ErrorResponse("file_required"), statusCode: StatusCodes.Status400BadRequest));
        }
        catch (BadHttpRequestException)
        {
            return FormRead.Fail(Results.Json(new ErrorResponse("file_required"), statusCode: StatusCodes.Status400BadRequest));
        }
    }

    private static string ContentTypeFor(IFormFile file, string extension)
    {
        if (!string.IsNullOrWhiteSpace(file.ContentType)
            && !string.Equals(file.ContentType, "application/octet-stream", StringComparison.OrdinalIgnoreCase))
        {
            return file.ContentType;
        }

        return extension.ToLowerInvariant() switch
        {
            ".pdf" => "application/pdf",
            ".doc" => "application/msword",
            ".docx" => "application/vnd.openxmlformats-officedocument.wordprocessingml.document",
            ".ppt" => "application/vnd.ms-powerpoint",
            ".pptx" => "application/vnd.openxmlformats-officedocument.presentationml.presentation",
            ".xls" => "application/vnd.ms-excel",
            ".xlsx" => "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
            ".jpg" or ".jpeg" => "image/jpeg",
            ".png" => "image/png",
            ".gif" => "image/gif",
            ".webp" => "image/webp",
            ".txt" => "text/plain",
            _ => "application/octet-stream"
        };
    }

    private sealed record FormRead(IResult? Error, IFormCollection? Form)
    {
        public static FormRead Fail(IResult error) => new(error, null);
    }
}

public sealed record DocumentListItem(
    long Id,
    string Category,
    string Title,
    DateOnly DocumentDate,
    string FileName,
    string ContentType,
    long SizeBytes);
