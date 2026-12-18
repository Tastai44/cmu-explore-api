using System.Net;
using System.Net.Http.Headers;
using CmuExplore.API.IntegrationTests.Infrastructure;

namespace CmuExplore.API.IntegrationTests.Endpoints;

/// <summary>Phase 5: uploading, listing and serving images.</summary>
[Collection(PostgresCollection.Name)]
public class FileTests(PostgresApiFactory factory) : WriteTestBase(factory)
{
    private static readonly byte[] Png = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, .. new byte[56]];
    private static readonly byte[] Jpeg = [0xFF, 0xD8, 0xFF, 0xE0, .. new byte[60]];
    private static readonly byte[] Heic = [0, 0, 0, 0x18, .. "ftypheic"u8.ToArray(), .. new byte[52]];

    private static MultipartFormDataContent Form(string? name, byte[] bytes, string declaredType = "image/png", string fileName = "upload.png")
    {
        var form = new MultipartFormDataContent();
        if (name is not null)
            form.Add(new StringContent(name), "name");
        var file = new ByteArrayContent(bytes);
        file.Headers.ContentType = new MediaTypeHeaderValue(declaredType);
        form.Add(file, "file", fileName);
        return form;
    }

    private string NameFor(string suffix) => $"post_{Owner.Id}{suffix}";

    [Fact]
    public async Task SeedImages_AreListedAndServedWithoutAToken()
    {
        using var owner = As(Owner);
        var urls = (await owner.GetJsonAsync("/api/files")).Strings();
        Assert.Contains(urls, u => u.EndsWith("/api/files/seed-alice_avatar.svg"));
        Assert.Contains(urls, u => u.EndsWith("/api/files/post_seed_sunset.svg"));

        using var anonymous = Factory.CreateClient();
        var response = await anonymous.GetAsync("/api/files/seed_cover.svg");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("image/svg+xml", response.Content.Headers.ContentType?.MediaType);
        Assert.Contains("CMU Explore", await response.Content.ReadAsStringAsync());
        Assert.Equal("nosniff", response.Headers.GetValues("X-Content-Type-Options").Single());
        Assert.Contains("sandbox", response.Headers.GetValues("Content-Security-Policy").Single());

        Assert.Equal(HttpStatusCode.Unauthorized, (await anonymous.GetAsync("/api/files")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await anonymous.GetAsync("/api/files/no-such-file.png")).StatusCode);
    }

    [Fact]
    public async Task Upload_StoresTheImage_WithTheTypeFromItsBytes()
    {
        using var owner = As(Owner);
        var name = NameFor("photo.png");

        await owner.PostAsync("/api/files", Form(name, Png, declaredType: "text/html")).Is(HttpStatusCode.NoContent);

        var urls = (await owner.GetJsonAsync("/api/files")).Strings();
        var url = Assert.Single(urls, u => u.Contains(name));
        using var anonymous = Factory.CreateClient();
        var response = await anonymous.GetAsync(new Uri(url).PathAndQuery);
        Assert.Equal("image/png", response.Content.Headers.ContentType?.MediaType);
        Assert.Equal(Png, await response.Content.ReadAsByteArrayAsync());

        // Caching validators: an unchanged file answers 304.
        var conditional = new HttpRequestMessage(HttpMethod.Get, new Uri(url).PathAndQuery);
        conditional.Headers.IfNoneMatch.Add(response.Headers.ETag!);
        Assert.Equal(HttpStatusCode.NotModified, (await anonymous.SendAsync(conditional)).StatusCode);

        await owner.PostAsync("/api/files", Form(NameFor("phone.heic"), Heic, fileName: "phone.heic")).Is(HttpStatusCode.NoContent);
        Assert.Equal("image/heic", (await anonymous.GetAsync($"/api/files/{NameFor("phone.heic")}")).Content.Headers.ContentType?.MediaType);
    }

    [Theory]
    [InlineData("../escape.png")]
    [InlineData("has space.png")]
    [InlineData(".hidden.png")]
    [InlineData("ใบหน้า.png")]
    public async Task Upload_RefusesNamesThatArentUrlSafe(string name)
    {
        using var owner = As(Owner);

        await owner.PostAsync("/api/files", Form(name, Png)).Is(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task Upload_RefusesWhatIsntAnAcceptedImage()
    {
        using var owner = As(Owner);
        var svg = "<svg xmlns=\"http://www.w3.org/2000/svg\"><script>alert(1)</script></svg>"u8.ToArray();

        await owner.PostAsync("/api/files", Form(NameFor("x.svg"), svg, "image/svg+xml")).Is(HttpStatusCode.BadRequest);
        await owner.PostAsync("/api/files", Form(NameFor("x.png"), "just text"u8.ToArray())).Is(HttpStatusCode.BadRequest);
        await owner.PostAsync("/api/files", Form(NameFor("empty.png"), [])).Is(HttpStatusCode.BadRequest);

        var tooBig = new byte[10 * 1024 * 1024 + 1];
        Png.CopyTo(tooBig, 0);
        using var response = await owner.PostAsync("/api/files", Form(NameFor("big.png"), tooBig));
        Assert.Contains(response.StatusCode, new[] { HttpStatusCode.BadRequest, HttpStatusCode.RequestEntityTooLarge });
    }

    [Fact]
    public async Task Replacing_IsForTheUploaderOrAnAdmin()
    {
        using var owner = As(Owner);
        var name = NameFor("avatar.png");
        await owner.PostAsync("/api/files", Form(name, Png)).Is(HttpStatusCode.NoContent);

        using var stranger = As(Stranger);
        await stranger.PostAsync("/api/files", Form(name, Jpeg)).Is(HttpStatusCode.Forbidden);
        await stranger.PostAsync("/api/files", Form("seed_cover.svg", Png)).Is(HttpStatusCode.Forbidden);

        await owner.PostAsync("/api/files", Form(name, Jpeg)).Is(HttpStatusCode.NoContent);
        using var anonymous = Factory.CreateClient();
        Assert.Equal("image/jpeg", (await anonymous.GetAsync($"/api/files/{name}")).Content.Headers.ContentType?.MediaType);

        using var admin = As(Admin);
        await admin.PostAsync("/api/files", Form(name, Png)).Is(HttpStatusCode.NoContent);
    }

    [Fact]
    public async Task Upload_NeedsATokenAndAProfile()
    {
        using var anonymous = Factory.CreateClient();
        await anonymous.PostAsync("/api/files", Form("anon.png", Png)).Is(HttpStatusCode.Unauthorized);

        using var ghost = Factory.CreateClientFor(TestData.Id("ghost"));
        await ghost.PostAsync("/api/files", Form("ghost.png", Png)).Is(HttpStatusCode.Forbidden);
    }
}
