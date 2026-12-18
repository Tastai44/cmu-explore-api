using CmuExplore.Application.Common.Access;
using CmuExplore.Application.Common.Exceptions;
using CmuExplore.Application.Common.Interfaces;
using CmuExplore.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace CmuExplore.Application.Files;

/// <summary>Where image bytes are kept (a local folder in development; cloud storage later, phase 8).</summary>
public interface IFileStorage
{
    /// <summary>
    /// Stores the bytes under <paramref name="name"/>, replacing any earlier ones. <paramref name="contentType"/> is the
    /// sniffed image type (object storage keeps it; a bucket may accept only image types).
    /// </summary>
    Task WriteAsync(string name, Stream content, string contentType, CancellationToken cancellationToken);

    /// <summary>The stored bytes, or null when there are none.</summary>
    Task<Stream?> OpenReadAsync(string name, CancellationToken cancellationToken);

    Task<bool> ExistsAsync(string name, CancellationToken cancellationToken);
}

public sealed record FileContent(Stream Content, string ContentType, long SizeBytes, DateTime LastModifiedUtc);

public interface IFileService
{
    /// <summary>
    /// <c>POST /api/files</c>: stores an image under <paramref name="name"/> (the frontend's <c>upload(name, blob)</c>).
    /// Replacing a name is allowed for whoever uploaded it, or an admin.
    /// </summary>
    Task UploadAsync(string? name, Stream content, CancellationToken cancellationToken);

    /// <summary>Names of every stored file, oldest first.</summary>
    Task<IReadOnlyList<string>> ListNamesAsync(CancellationToken cancellationToken);

    /// <summary>The file, or null when there is none (served without a token so <c>&lt;img&gt;</c> works).</summary>
    Task<FileContent?> OpenAsync(string name, CancellationToken cancellationToken);
}

public sealed class FileService(IApplicationDbContext db, IViewerContext viewers, IFileStorage storage, TimeProvider clock) : IFileService
{
    public async Task UploadAsync(string? name, Stream content, CancellationToken cancellationToken)
    {
        var viewer = await viewers.GetAsync(cancellationToken);
        viewer.RequireProfile();
        if (!StoredFile.IsValidName(name))
            throw QueryValidation.Invalid("name",
                "name must be 1-255 characters: letters, digits and . _ - ( ) ~ +, starting with a letter or digit.");

        // Buffer (at most 10 MB) so the type can be checked from the bytes before anything is stored.
        using var buffer = new MemoryStream();
        await CopyAtMostAsync(content, buffer, StoredFile.MaxBytes, cancellationToken);
        var contentType = ImageTypes.Sniff(buffer.GetBuffer().AsSpan(0, (int)Math.Min(buffer.Length, 64)))
            ?? throw QueryValidation.Invalid("file", $"Only images are accepted: {ImageTypes.Accepted}.");

        var now = clock.GetUtcNow().UtcDateTime;
        var file = await db.Files.SingleOrDefaultAsync(f => f.Name == name, cancellationToken);
        if (file is null)
        {
            file = StoredFile.Create(name!, contentType, buffer.Length, viewer.UserId, now);
            db.Files.Add(file);
        }
        else if (file.UploadedById != viewer.UserId && !viewer.IsAdmin)
        {
            throw new ForbiddenException($"'{name}' belongs to someone else. Upload under another name.");
        }
        else
        {
            file.Replace(contentType, buffer.Length, now);
        }

        buffer.Position = 0;
        await storage.WriteAsync(file.Name, buffer, contentType, cancellationToken);
        await db.SaveChangesAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<string>> ListNamesAsync(CancellationToken cancellationToken)
    {
        await viewers.GetAsync(cancellationToken);
        return await db.Files.AsNoTracking().OrderBy(f => f.CreatedAtUtc).ThenBy(f => f.Name).Select(f => f.Name).ToListAsync(cancellationToken);
    }

    public async Task<FileContent?> OpenAsync(string name, CancellationToken cancellationToken)
    {
        if (!StoredFile.IsValidName(name))
            return null;
        var file = await db.Files.AsNoTracking().SingleOrDefaultAsync(f => f.Name == name, cancellationToken);
        if (file is null)
            return null;
        var stream = await storage.OpenReadAsync(name, cancellationToken);
        return stream is null ? null : new FileContent(stream, file.ContentType, file.SizeBytes, file.LastModifiedUtc);
    }

    private static async Task CopyAtMostAsync(Stream source, Stream target, long maxBytes, CancellationToken cancellationToken)
    {
        var chunk = new byte[81920];
        int read;
        while ((read = await source.ReadAsync(chunk, cancellationToken)) > 0)
        {
            if (target.Length + read > maxBytes)
                throw QueryValidation.Invalid("file", "A file can be at most 10 MB.");
            await target.WriteAsync(chunk.AsMemory(0, read), cancellationToken);
        }

        if (target.Length == 0)
            throw QueryValidation.Invalid("file", "The file is empty.");
    }
}

/// <summary>Recognises the accepted image formats from their first bytes; the declared type isn't trusted.</summary>
public static class ImageTypes
{
    public const string Accepted = "JPEG, PNG, GIF, WebP, HEIC/HEIF";

    private static readonly string[] HeifBrands = ["heic", "heix", "hevc", "hevx", "heim", "heis", "mif1", "msf1"];

    /// <summary>
    /// The content type, or null when the bytes aren't an accepted image. SVG is not accepted from uploads: it can
    /// carry scripts.
    /// </summary>
    public static string? Sniff(ReadOnlySpan<byte> head)
    {
        if (head.StartsWith((ReadOnlySpan<byte>)[0xFF, 0xD8, 0xFF]))
            return "image/jpeg";
        if (head.StartsWith((ReadOnlySpan<byte>)[0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A]))
            return "image/png";
        if (head.StartsWith("GIF87a"u8) || head.StartsWith("GIF89a"u8))
            return "image/gif";
        if (head.Length >= 12 && head.StartsWith("RIFF"u8) && head[8..12].SequenceEqual("WEBP"u8))
            return "image/webp";
        if (head.Length >= 12 && head[4..8].SequenceEqual("ftyp"u8))
        {
            var brand = System.Text.Encoding.ASCII.GetString(head[8..12]);
            if (HeifBrands.Contains(brand))
                return brand is "heic" or "heix" or "hevc" or "hevx" ? "image/heic" : "image/heif";
        }

        return null;
    }
}
