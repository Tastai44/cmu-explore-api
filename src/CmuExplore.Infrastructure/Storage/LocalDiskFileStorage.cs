using CmuExplore.Application.Files;
using Microsoft.Extensions.Options;

namespace CmuExplore.Infrastructure.Storage;

public sealed class StorageOptions
{
    public const string SectionName = "Storage";

    /// <summary>Folder for uploaded images; relative paths are under the app's content root. A Docker volume in compose.</summary>
    public string LocalPath { get; set; } = "data/files";
}

/// <summary>Keeps images as files in one folder. Names are checked by <c>StoredFile.IsValidName</c> before they get here.</summary>
public sealed class LocalDiskFileStorage(IOptions<StorageOptions> options) : IFileStorage
{
    private readonly string _root = Directory.CreateDirectory(options.Value.LocalPath).FullName;

    public async Task WriteAsync(string name, Stream content, string contentType, CancellationToken cancellationToken)
    {
        var path = PathFor(name);
        // Write next to the target, then swap, so readers never see a half-written image.
        var temp = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            await using (var file = new FileStream(temp, FileMode.CreateNew, FileAccess.Write, FileShare.None, 81920, useAsync: true))
                await content.CopyToAsync(file, cancellationToken);
            File.Move(temp, path, overwrite: true);
        }
        finally
        {
            File.Delete(temp);
        }
    }

    public Task<Stream?> OpenReadAsync(string name, CancellationToken cancellationToken)
    {
        var path = PathFor(name);
        Stream? stream = File.Exists(path)
            ? new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete, 81920, useAsync: true)
            : null;
        return Task.FromResult(stream);
    }

    public Task<bool> ExistsAsync(string name, CancellationToken cancellationToken) => Task.FromResult(File.Exists(PathFor(name)));

    private string PathFor(string name)
    {
        var path = Path.GetFullPath(Path.Combine(_root, name));
        // Defence in depth against path traversal.
        if (!string.Equals(Path.GetDirectoryName(path), _root.TrimEnd(Path.DirectorySeparatorChar), StringComparison.Ordinal))
            throw new ArgumentException($"'{name}' is not a plain file name.", nameof(name));
        return path;
    }
}
