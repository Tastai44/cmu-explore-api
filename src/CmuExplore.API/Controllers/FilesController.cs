using CmuExplore.Application.Files;
using CmuExplore.Domain.Entities;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Net.Http.Headers;

namespace CmuExplore.API.Controllers;

/// <summary>
/// Images. Uploading and listing need a token; reading one doesn't, so <c>&lt;img src&gt;</c> works. Each URL ends with
/// the file's name, unencoded, so the frontend can keep matching with <c>urls.find(u =&gt; u.includes(fileName))</c>.
/// </summary>
[ApiController]
[Route("api/files")]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
public sealed class FilesController(IFileService files, IConfiguration configuration) : ControllerBase
{
    // Room for the multipart envelope around a 10 MB image.
    private const long RequestLimit = StoredFile.MaxBytes + 64 * 1024;

    /// <summary>
    /// Stores an image under <c>name</c> (multipart form fields <c>name</c> and <c>file</c>), replacing your own earlier
    /// upload of that name. JPEG, PNG, GIF, WebP or HEIC/HEIF, at most 10 MB, checked from the bytes.
    /// </summary>
    [HttpPost]
    [Consumes("multipart/form-data")]
    [RequestSizeLimit(RequestLimit)]
    [RequestFormLimits(MultipartBodyLengthLimit = RequestLimit)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> Upload([FromForm] string? name, IFormFile? file, CancellationToken cancellationToken)
    {
        if (file is null)
            throw Application.Common.Access.QueryValidation.Invalid("file", "Send the image as the 'file' form field.");
        await using var content = file.OpenReadStream();
        await files.UploadAsync(string.IsNullOrWhiteSpace(name) ? file.FileName : name, content, cancellationToken);
        return NoContent();
    }

    /// <summary>The URLs of every stored image, oldest first.</summary>
    [HttpGet]
    [Produces("application/json")]
    [ProducesResponseType<IReadOnlyList<string>>(StatusCodes.Status200OK)]
    public async Task<IReadOnlyList<string>> List(CancellationToken cancellationToken)
    {
        var baseUrl = (configuration["Storage:PublicBaseUrl"] is { Length: > 0 } configured
            ? configured
            : $"{Request.Scheme}://{Request.Host}{Request.PathBase}").TrimEnd('/');
        var names = await files.ListNamesAsync(cancellationToken);
        return names.Select(n => $"{baseUrl}/api/files/{n}").ToList();
    }

    /// <summary>The image itself. Public, with caching validators; 404 when there is no such file.</summary>
    [HttpGet("{name}")]
    [AllowAnonymous]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Get(string name, CancellationToken cancellationToken)
    {
        var file = await files.OpenAsync(name, cancellationToken);
        if (file is null)
            return NotFound();

        var headers = Response.Headers;
        headers[HeaderNames.XContentTypeOptions] = "nosniff";
        // Images are shown by the frontend on another origin; an SVG opened directly can't run scripts.
        headers["Cross-Origin-Resource-Policy"] = "cross-origin";
        headers[HeaderNames.ContentSecurityPolicy] = "default-src 'none'; style-src 'unsafe-inline'; sandbox";
        // Names can be uploaded again, so revalidate rather than cache forever.
        headers[HeaderNames.CacheControl] = "public, max-age=60, must-revalidate";

        var lastModified = new DateTimeOffset(DateTime.SpecifyKind(file.LastModifiedUtc, DateTimeKind.Utc));
        var etag = new EntityTagHeaderValue($"\"{file.SizeBytes:x}-{lastModified.UtcTicks:x}\"");
        return File(file.Content, file.ContentType, lastModified, etag, enableRangeProcessing: true);
    }
}
