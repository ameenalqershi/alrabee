using System.Buffers;
using System.Security.Claims;
using AlRabee.Api.Authentication;
using AlRabee.Api.Configuration;
using AlRabee.Application.Candidates;
using AlRabee.Domain.Authorization;
using AlRabee.Domain.Candidates;
using Microsoft.AspNetCore.Antiforgery;
using Microsoft.Extensions.Options;

namespace AlRabee.Api.Endpoints;

internal static class CandidateCvEndpoints
{
    public static IEndpointRouteBuilder MapCandidateCvEndpoints(this IEndpointRouteBuilder endpoints)
    {
        foreach (var web in new[] { false, true })
        {
            var prefix = web ? "/api/v1/web/candidate/cvs" : "/api/v1/candidate/cvs";
            var suffix = web ? "Web" : "";
            var group = endpoints.MapGroup(prefix).WithTags("CandidateCvs").RequireAuthorization(web ? "CandidateWeb" : "CandidateBearer");
            group.MapGet("", List).WithName("List" + suffix + "CandidateCvs").Produces<CvMetadata[]>().ProducesProblem(401).ProducesProblem(403);
            group.MapPost("", Upload).WithName("Upload" + suffix + "CandidateCv").RequireRateLimiting("cv-upload")
                .Accepts<byte[]>("application/pdf").Produces<CvMetadata>(201).ProducesProblem(400).ProducesProblem(401).ProducesProblem(403)
                .ProducesProblem(409).ProducesProblem(413).ProducesProblem(415).ProducesProblem(429).ProducesProblem(503);
            group.MapPut("/{id:guid}", Replace).WithName("Replace" + suffix + "CandidateCv").RequireRateLimiting("cv-upload")
                .Accepts<byte[]>("application/pdf").Produces<CvMetadata>(201).ProducesProblem(400).ProducesProblem(401).ProducesProblem(403)
                .ProducesProblem(404).ProducesProblem(409).ProducesProblem(413).ProducesProblem(415).ProducesProblem(429).ProducesProblem(503);
            group.MapPost("/{id:guid}/rescan", Rescan).WithName("Rescan" + suffix + "CandidateCv").RequireRateLimiting("cv-upload")
                .Produces<CvMetadata>().ProducesProblem(400).ProducesProblem(401).ProducesProblem(403).ProducesProblem(404).ProducesProblem(429).ProducesProblem(503);
            group.MapGet("/{id:guid}/download", Download).WithName("Download" + suffix + "CandidateCv")
                .Produces(200, contentType: "application/pdf").ProducesProblem(401).ProducesProblem(404);
            group.MapDelete("/{id:guid}", Delete).WithName("Delete" + suffix + "CandidateCv").Produces(204)
                .ProducesProblem(400).ProducesProblem(401).ProducesProblem(403).ProducesProblem(404).ProducesProblem(409).ProducesProblem(503);
        }
        endpoints.MapGet("/api/v1/staff/cvs/{id:guid}/download", StaffDownload)
            .WithName("DownloadStaffCv").WithTags("StaffCvs")
            .RequireAuthorization(StaffAuthenticationHandler.PermissionPolicy(StaffPermission.ReadCandidateDocuments), StaffAuthenticationHandler.PermissionPolicy(StaffPermission.ManageApplications))
            .Produces(200, contentType: "application/pdf").ProducesProblem(401).ProducesProblem(403).ProducesProblem(404);
        endpoints.MapGet("/api/v1/staff/web/cvs/{id:guid}/download", StaffDownload)
            .WithName("DownloadStaffWebCv").WithTags("StaffCvs")
            .RequireAuthorization(StaffAuthenticationHandler.PermissionPolicy(StaffPermission.ReadCandidateDocuments, true), StaffAuthenticationHandler.PermissionPolicy(StaffPermission.ManageApplications, true))
            .Produces(200, contentType: "application/pdf").ProducesProblem(401).ProducesProblem(403).ProducesProblem(404);
        return endpoints;
    }

    private static Guid Owner(HttpContext context)
    {
        context.Response.Headers.CacheControl = "no-store";
        return Guid.Parse(context.User.FindFirstValue(ClaimTypes.NameIdentifier)!);
    }

    private static async Task<bool> ValidMutation(HttpContext context, IAntiforgery antiforgery)
    {
        if (!context.Request.IsHttps) return false;
        if (context.User.Identity?.AuthenticationType != PublicSessionAuthentication.WebScheme) return true;
        var options = context.RequestServices.GetRequiredService<IOptions<WebSessionOptions>>().Value;
        if (!options.Enabled || context.Request.Headers.Origin.Count != 1 ||
            !string.Equals(context.Request.Headers.Origin.ToString(), options.Origin, StringComparison.Ordinal) ||
            context.Request.Headers["X-CSRF-TOKEN"].Count != 1) return false;
        try { await antiforgery.ValidateRequestAsync(context); return true; }
        catch (AntiforgeryValidationException) { return false; }
    }

    private static async Task<IResult> List(HttpContext context, ICandidateDocuments documents, CancellationToken ct)
    {
        var owner = Owner(context);
        if (!context.Request.IsHttps) return Results.Problem(statusCode: 403);
        var list = await documents.ListAsync(owner, ct);
        return list is null ? Results.Problem(statusCode: 403) : Results.Ok(list);
    }

    private static Task<IResult> Upload(HttpContext context, ICandidateDocuments documents, IAntiforgery antiforgery, CancellationToken ct) =>
        Save(null, context, documents, antiforgery, ct);

    private static Task<IResult> Replace(Guid id, HttpContext context, ICandidateDocuments documents, IAntiforgery antiforgery, CancellationToken ct) =>
        Save(id, context, documents, antiforgery, ct);

    private static async Task<IResult> Save(Guid? replaceId, HttpContext context, ICandidateDocuments documents, IAntiforgery antiforgery, CancellationToken ct)
    {
        var owner = Owner(context);
        if (!await ValidMutation(context, antiforgery)) return Results.Problem(statusCode: 400);
        var request = context.Request;
        if (!string.Equals(request.ContentType, "application/pdf", StringComparison.OrdinalIgnoreCase))
            return Results.Problem(statusCode: 415, title: "Only PDF uploads are accepted.");
        if (request.Headers["X-File-Name"].Count != 1 || request.Headers["X-File-Name"].ToString().Length > 1440)
            return Results.Problem(statusCode: 400);
        var name = Uri.UnescapeDataString(request.Headers["X-File-Name"].ToString());
        if (!CvPolicy.ValidName(name)) return Results.Problem(statusCode: 400);
        if (request.ContentLength > CvPolicy.MaximumBytes) return Results.Problem(statusCode: 413);
        using var buffer = new MemoryStream();
        var chunk = ArrayPool<byte>.Shared.Rent(65536);
        try
        {
            int count;
            while ((count = await request.Body.ReadAsync(chunk.AsMemory(0, 65536), ct)) > 0)
            {
                if (buffer.Length + count > CvPolicy.MaximumBytes) return Results.Problem(statusCode: 413);
                await buffer.WriteAsync(chunk.AsMemory(0, count), ct);
            }
        }
        finally { ArrayPool<byte>.Shared.Return(chunk, clearArray: true); }
        var bytes = buffer.ToArray();
        if (!CvPolicy.LooksLikePdf(bytes)) return Results.Problem(statusCode: 400, title: "Invalid PDF content.");
        var result = replaceId is { } id ? await documents.ReplaceAsync(owner, id, name, bytes, ct) :
            await documents.UploadAsync(owner, name, bytes, ct);
        return result.Outcome == CvWriteOutcome.Saved
            ? Results.Json(result.Document, statusCode: 201) : Failure(result.Outcome);
    }

    private static async Task<IResult> Rescan(Guid id, HttpContext context, ICandidateDocuments documents, IAntiforgery antiforgery, CancellationToken ct)
    {
        var owner = Owner(context);
        if (!await ValidMutation(context, antiforgery)) return Results.Problem(statusCode: 400);
        var result = await documents.RescanAsync(owner, id, ct);
        return result.Outcome == CvWriteOutcome.Saved ? Results.Ok(result.Document) : Failure(result.Outcome);
    }

    private static async Task<IResult> Download(Guid id, HttpContext context, ICandidateDocuments documents, CancellationToken ct)
    {
        var owner = Owner(context);
        if (!context.Request.IsHttps) return Results.Problem(statusCode: 403);
        return File(context, await documents.DownloadAsync(owner, id, ct));
    }

    private static async Task<IResult> StaffDownload(Guid id, HttpContext context, ICandidateDocuments documents, CancellationToken ct)
    {
        var actor = Owner(context);
        var session = Guid.Parse(context.User.FindFirstValue("session_id")!);
        return File(context, await documents.DownloadStaffAsync(actor, session, id, ct));
    }

    private static async Task<IResult> Delete(Guid id, HttpContext context, ICandidateDocuments documents, IAntiforgery antiforgery, CancellationToken ct)
    {
        var owner = Owner(context);
        if (!await ValidMutation(context, antiforgery)) return Results.Problem(statusCode: 400);
        var result = await documents.DeleteAsync(owner, id, ct);
        return result == CvWriteOutcome.Saved ? Results.NoContent() : Failure(result);
    }

    private static IResult File(HttpContext context, CvDownload? file)
    {
        context.Response.Headers["X-Content-Type-Options"] = "nosniff";
        context.Response.Headers["Content-Security-Policy"] = "sandbox";
        return file is null ? Results.Problem(statusCode: 404) :
            Results.File(file.Content, "application/pdf", fileDownloadName: file.Name, enableRangeProcessing: false);
    }

    private static IResult Failure(CvWriteOutcome outcome) => Results.Problem(statusCode: outcome switch
    {
        CvWriteOutcome.Invalid => 400,
        CvWriteOutcome.Forbidden => 403,
        CvWriteOutcome.NotFound => 404,
        CvWriteOutcome.Quota or CvWriteOutcome.InUse => 409,
        _ => 503
    });
}
