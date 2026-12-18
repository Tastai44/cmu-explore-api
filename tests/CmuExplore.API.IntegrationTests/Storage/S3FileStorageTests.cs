using System.Net;
using System.Net.Http.Headers;
using Amazon.S3;
using Amazon.S3.Model;
using CmuExplore.API.IntegrationTests.Endpoints;
using CmuExplore.API.IntegrationTests.Infrastructure;
using CmuExplore.Infrastructure.Storage;
using System.Text;
using DotNet.Testcontainers.Builders;
using DotNet.Testcontainers.Containers;
using Microsoft.AspNetCore.Hosting;

namespace CmuExplore.API.IntegrationTests.Storage;

/// <summary>
/// An S3-compatible server standing in for Supabase Storage, with one empty bucket. SeaweedFS (MinIO no longer publishes
/// images), with an access key configured, so request signatures are checked as Supabase checks them.
/// </summary>
public sealed class S3ServerFixture : IAsyncLifetime
{
    public const string Bucket = "cmu-explore-files";
    private const int S3Port = 8333;
    private const string AccessKey = "test-access-key";   // test-only
    private const string SecretKey = "test-secret-key-0123456789"; // test-only

    private static readonly string S3Config = $$"""
        {"identities":[{"name":"tests","credentials":[{"accessKey":"{{AccessKey}}","secretKey":"{{SecretKey}}"}],
          "actions":["Admin","Read","Write","List","Tagging"]}]}
        """;

    private readonly IContainer _server = new ContainerBuilder()
        .WithImage("chrislusf/seaweedfs:4.58")
        .WithResourceMapping(Encoding.UTF8.GetBytes(S3Config), "/etc/seaweedfs/s3.json")
        .WithCommand("server", "-s3", "-s3.port=8333", "-s3.config=/etc/seaweedfs/s3.json", "-dir=/data", "-ip.bind=0.0.0.0")
        .WithPortBinding(S3Port, assignRandomHostPort: true)
        .WithWaitStrategy(Wait.ForUnixContainer().UntilInternalTcpPortIsAvailable(S3Port))
        .Build();

    public S3StorageOptions Options { get; private set; } = new();
    public IAmazonS3 Client { get; private set; } = null!;

    public async Task InitializeAsync()
    {
        await _server.StartAsync();
        Options = new S3StorageOptions
        {
            ServiceUrl = $"http://{_server.Hostname}:{_server.GetMappedPublicPort(S3Port)}",
            Region = "us-east-1",
            Bucket = Bucket,
            AccessKeyId = AccessKey,
            SecretAccessKey = SecretKey,
        };
        Client = new AmazonS3Client(Options.AccessKeyId, Options.SecretAccessKey, Options.ClientConfig());

        // The S3 port opens before the filer behind it is ready: retry the bucket for up to 30 s.
        for (var attempt = 0; ; attempt++)
        {
            try
            {
                await Client.PutBucketAsync(Bucket);
                return;
            }
            catch (Exception) when (attempt < 60)
            {
                await Task.Delay(500);
            }
        }
    }

    public async Task DisposeAsync()
    {
        Client.Dispose();
        await _server.DisposeAsync();
    }
}

[Collection(PostgresCollection.Name)]
public class S3FileStorageTests(PostgresApiFactory factory, S3ServerFixture s3) : WriteTestBase(factory), IClassFixture<S3ServerFixture>
{
    private static readonly byte[] Png = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, .. new byte[56]];

    private S3FileStorage Storage => new(s3.Client, s3.Options);

    private static string NewName(string extension = "png") => $"{TestData.Id("s3")}.{extension}";

    [Fact]
    public async Task Write_ThenRead_RoundTripsTheBytes_AndKeepsTheContentType()
    {
        var name = NewName();
        await Storage.WriteAsync(name, new MemoryStream(Png), "image/png", default);

        Assert.True(await Storage.ExistsAsync(name, default));
        await using (var stream = await Storage.OpenReadAsync(name, default))
        {
            Assert.NotNull(stream);
            using var copy = new MemoryStream();
            await stream.CopyToAsync(copy);
            Assert.Equal(Png, copy.ToArray());
        }
        var metadata = await s3.Client.GetObjectMetadataAsync(S3ServerFixture.Bucket, name);
        Assert.Equal("image/png", metadata.Headers.ContentType);
    }

    [Fact]
    public async Task Write_ReplacesEarlierBytes_AndAcceptsAStreamThatCannotSeek()
    {
        var name = NewName("jpg");
        await Storage.WriteAsync(name, new MemoryStream(Png), "image/png", default);
        byte[] jpeg = [0xFF, 0xD8, 0xFF, 0xE0, .. new byte[60]];
        await Storage.WriteAsync(name, new ForwardOnlyStream(jpeg), "image/jpeg", default);

        await using var stream = await Storage.OpenReadAsync(name, default);
        using var copy = new MemoryStream();
        await stream!.CopyToAsync(copy);
        Assert.Equal(jpeg, copy.ToArray());
    }


    [Fact]
    public async Task AWrongSecretKey_IsRefused_SoTheServerReallyChecksSignatures()
    {
        var wrong = new S3StorageOptions
        {
            ServiceUrl = s3.Options.ServiceUrl, Region = s3.Options.Region, Bucket = S3ServerFixture.Bucket,
            AccessKeyId = s3.Options.AccessKeyId, SecretAccessKey = "not-the-secret",
        };
        using var client = new AmazonS3Client(wrong.AccessKeyId, wrong.SecretAccessKey, wrong.ClientConfig());
        await Assert.ThrowsAsync<AmazonS3Exception>(() =>
            new S3FileStorage(client, wrong).WriteAsync(NewName(), new MemoryStream(Png), "image/png", default));
    }
    [Fact]
    public async Task MissingFile_IsNullAndDoesNotExist()
    {
        Assert.Null(await Storage.OpenReadAsync(NewName(), default));
        Assert.False(await Storage.ExistsAsync(NewName(), default));
    }

    [Fact]
    public async Task TheApi_WithStorageProviderS3_UploadsToTheBucket_AndServesFromIt()
    {
        using var api = Factory.WithWebHostBuilder(b => b
            .UseSetting("Storage:Provider", "S3")
            .UseSetting("Storage:S3:ServiceUrl", s3.Options.ServiceUrl)
            .UseSetting("Storage:S3:Region", s3.Options.Region)
            .UseSetting("Storage:S3:Bucket", S3ServerFixture.Bucket)
            .UseSetting("Storage:S3:AccessKeyId", s3.Options.AccessKeyId)
            .UseSetting("Storage:S3:SecretAccessKey", s3.Options.SecretAccessKey));
        using var owner = PostgresApiFactory.WithToken(api.CreateClient(), TestTokens.Supabase(Owner.Id, Owner.Email));
        var name = NewName();

        using var form = new MultipartFormDataContent();
        form.Add(new StringContent(name), "name");
        var file = new ByteArrayContent(Png);
        file.Headers.ContentType = new MediaTypeHeaderValue("image/png");
        form.Add(file, "file", "upload.png");
        await owner.PostAsync("/api/files", form).Is(HttpStatusCode.NoContent);

        // Stored in the bucket, with its type…
        var stored = await s3.Client.GetObjectMetadataAsync(S3ServerFixture.Bucket, name);
        Assert.Equal("image/png", stored.Headers.ContentType);
        // …and served by the API from there, without a token.
        using var response = await api.CreateClient().GetAsync($"/api/files/{name}");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("image/png", response.Content.Headers.ContentType?.MediaType);
        Assert.Equal(Png, await response.Content.ReadAsByteArrayAsync());
    }

    [Theory]
    [InlineData("S3", "Storage__S3__ServiceUrl")]
    [InlineData("Dropbox", "must be Local or S3")]
    public void MisconfiguredStorage_StopsTheAppAtStartup(string provider, string expectedMessage)
    {
        using var api = Factory.WithWebHostBuilder(b => b.UseSetting("Storage:Provider", provider));
        var error = Assert.ThrowsAny<Exception>(() => api.CreateClient());
        Assert.Contains(expectedMessage, error.ToString());
    }

    /// <summary>A body like a raw request stream: readable once, not seekable.</summary>
    private sealed class ForwardOnlyStream(byte[] bytes) : MemoryStream(bytes)
    {
        public override bool CanSeek => false;
        public override long Length => throw new NotSupportedException();
        public override long Position { get => base.Position; set => throw new NotSupportedException(); }
        public override long Seek(long offset, SeekOrigin loc) => throw new NotSupportedException();
    }
}
