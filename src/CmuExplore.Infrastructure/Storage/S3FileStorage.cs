using System.Net;
using Amazon.Runtime;
using Amazon.S3;
using Amazon.S3.Model;
using CmuExplore.Application.Files;

namespace CmuExplore.Infrastructure.Storage;

/// <summary>
/// <c>Storage:S3</c>: an S3-compatible bucket. Built for Supabase Storage's S3 endpoint
/// (<c>https://&lt;ref&gt;.storage.supabase.co/storage/v1/s3</c>); also works with AWS S3, Cloudflare R2 and MinIO.
/// </summary>
public sealed class S3StorageOptions
{
    public const string SectionName = "Storage:S3";

    /// <summary>The S3 endpoint URL (Supabase: Storage &gt; Settings &gt; S3 Connection &gt; Endpoint).</summary>
    public string ServiceUrl { get; set; } = "";

    /// <summary>The region shown next to the endpoint, e.g. ap-southeast-1.</summary>
    public string Region { get; set; } = "";

    public string Bucket { get; set; } = "";
    public string AccessKeyId { get; set; } = "";
    public string SecretAccessKey { get; set; } = "";

    /// <summary>Names of the settings that are empty, as environment variables.</summary>
    public IReadOnlyList<string> Missing() =>
        new (string Name, string Value)[]
            {
                ("Storage__S3__ServiceUrl", ServiceUrl), ("Storage__S3__Region", Region), ("Storage__S3__Bucket", Bucket),
                ("Storage__S3__AccessKeyId", AccessKeyId), ("Storage__S3__SecretAccessKey", SecretAccessKey),
            }
            .Where(s => string.IsNullOrWhiteSpace(s.Value)).Select(s => s.Name).ToList();

    public AmazonS3Config ClientConfig() => new()
    {
        ServiceURL = ServiceUrl,
        AuthenticationRegion = Region,
        // Supabase and MinIO address buckets by path (endpoint/bucket/key), not by subdomain.
        ForcePathStyle = true,
        // Newer AWS SDKs add CRC checksums to every request by default; S3-compatible services don't all accept them.
        RequestChecksumCalculation = RequestChecksumCalculation.WHEN_REQUIRED,
        ResponseChecksumValidation = ResponseChecksumValidation.WHEN_REQUIRED,
    };
}

/// <summary>
/// Keeps images as objects in one private bucket, keyed by file name (checked by <c>StoredFile.IsValidName</c>).
/// The API still serves them at <c>/api/files/{name}</c>, so the bucket never has to be public.
/// </summary>
public sealed class S3FileStorage(IAmazonS3 s3, S3StorageOptions options) : IFileStorage
{
    public async Task WriteAsync(string name, Stream content, string contentType, CancellationToken cancellationToken)
    {
        // The signature covers the body, so it must be seekable (uploads are already buffered, at most 10 MB).
        var body = content;
        if (!content.CanSeek)
        {
            body = new MemoryStream();
            await content.CopyToAsync(body, cancellationToken);
            body.Position = 0;
        }

        try
        {
            await s3.PutObjectAsync(new PutObjectRequest
            {
                BucketName = options.Bucket,
                Key = name,
                InputStream = body,
                ContentType = contentType,
                AutoCloseStream = false,
                // Plain (not aws-chunked) uploads: what every S3-compatible service accepts.
                UseChunkEncoding = false,
            }, cancellationToken);
        }
        finally
        {
            if (!ReferenceEquals(body, content))
                await body.DisposeAsync();
        }
    }

    public async Task<Stream?> OpenReadAsync(string name, CancellationToken cancellationToken)
    {
        try
        {
            // The response stream reads straight from the HTTP response; disposing it ends the request.
            var response = await s3.GetObjectAsync(options.Bucket, name, cancellationToken);
            return response.ResponseStream;
        }
        catch (AmazonS3Exception ex) when (IsNotFound(ex))
        {
            return null;
        }
    }

    public async Task<bool> ExistsAsync(string name, CancellationToken cancellationToken)
    {
        try
        {
            await s3.GetObjectMetadataAsync(options.Bucket, name, cancellationToken);
            return true;
        }
        catch (AmazonS3Exception ex) when (IsNotFound(ex))
        {
            return false;
        }
    }

    private static bool IsNotFound(AmazonS3Exception ex) =>
        ex.StatusCode == HttpStatusCode.NotFound || ex.ErrorCode is "NoSuchKey" or "NotFound";
}
