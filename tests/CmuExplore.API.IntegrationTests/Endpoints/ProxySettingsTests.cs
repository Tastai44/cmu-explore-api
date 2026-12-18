using CmuExplore.API.IntegrationTests.Infrastructure;
using Microsoft.AspNetCore.Hosting;

namespace CmuExplore.API.IntegrationTests.Endpoints;

/// <summary>Deployment behind a TLS-terminating proxy (ASPNETCORE_FORWARDEDHEADERS_ENABLED, see .env.example).</summary>
[Collection(PostgresCollection.Name)]
public class ProxySettingsTests(PostgresApiFactory factory)
{
    [Fact]
    public async Task WithForwardedHeadersEnabled_ImageLinksUseTheProxysScheme()
    {
        using var behindProxy = factory.WithWebHostBuilder(b => b.UseSetting("FORWARDEDHEADERS_ENABLED", "true"));
        using var client = PostgresApiFactory.WithToken(behindProxy.CreateClient(), TestTokens.Supabase("seed-alice", "alice@example.com"));
        client.DefaultRequestHeaders.Add("X-Forwarded-Proto", "https");
        client.DefaultRequestHeaders.Add("X-Forwarded-Host", "api.example.com");

        var urls = (await client.GetJsonAsync("/api/files")).Strings();
        Assert.NotEmpty(urls);
        Assert.All(urls, url => Assert.StartsWith("https://", url));
    }

    [Fact]
    public async Task WithoutIt_ForwardedHeadersAreIgnored()
    {
        using var client = factory.CreateClientFor("seed-alice");
        client.DefaultRequestHeaders.Add("X-Forwarded-Proto", "https");

        var urls = (await client.GetJsonAsync("/api/files")).Strings();
        Assert.All(urls, url => Assert.StartsWith("http://", url));
    }
}
