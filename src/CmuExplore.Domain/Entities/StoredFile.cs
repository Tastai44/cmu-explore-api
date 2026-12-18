using System.Text.RegularExpressions;
using CmuExplore.Domain.Common;

namespace CmuExplore.Domain.Entities;

/// <summary>
/// An image in file storage, found by its name (what posts, events, groups and profiles store). The bytes live in
/// file storage; this row records the type, the size and who uploaded it (null for the seed images).
/// </summary>
public partial class StoredFile
{
    /// <summary>Images up to 10 MB (BACKEND_PLAN.md phase 5).</summary>
    public const long MaxBytes = 10 * 1024 * 1024;
    public const int MaxNameLength = 255;

    public string Name { get; private set; } = null!;
    public string ContentType { get; private set; } = null!;
    public long SizeBytes { get; private set; }
    public string? UploadedById { get; private set; }
    public DateTime CreatedAtUtc { get; private set; }
    public DateTime? UpdatedAtUtc { get; private set; }

    private StoredFile() { } // EF Core

    public static StoredFile Create(string name, string contentType, long sizeBytes, string? uploadedById, DateTime atUtc)
    {
        var file = new StoredFile
        {
            Name = IsValidName(name) ? name : throw new DomainException($"'{name}' is not a valid file name."),
            UploadedById = Guard.OptionalId(uploadedById, nameof(UploadedById)),
            CreatedAtUtc = Guard.Utc(atUtc),
        };
        file.Apply(contentType, sizeBytes);
        return file;
    }

    /// <summary>The same name uploaded again: new bytes, type and size.</summary>
    public void Replace(string contentType, long sizeBytes, DateTime atUtc)
    {
        Apply(contentType, sizeBytes);
        UpdatedAtUtc = Guard.Utc(atUtc);
    }

    public DateTime LastModifiedUtc => UpdatedAtUtc ?? CreatedAtUtc;

    /// <summary>
    /// Names go into URLs unencoded (the frontend finds images with <c>url.includes(name)</c>), so only URL-safe
    /// characters, starting with a letter or digit, and no "..".
    /// </summary>
    public static bool IsValidName(string? name) => name is not null && NamePattern().IsMatch(name) && !name.Contains("..");

    private void Apply(string contentType, long sizeBytes)
    {
        ContentType = Guard.Required(contentType, nameof(ContentType), 100);
        SizeBytes = sizeBytes is >= 0 and <= MaxBytes ? sizeBytes : throw new DomainException("A file can be at most 10 MB.");
    }

    [GeneratedRegex(@"^[A-Za-z0-9][A-Za-z0-9._()~+-]{0,254}$")]
    private static partial Regex NamePattern();
}
