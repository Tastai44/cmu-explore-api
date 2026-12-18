using System.Net;
using System.Text.Json;
using CmuExplore.API.IntegrationTests.Infrastructure;
using Microsoft.AspNetCore.Hosting;

namespace CmuExplore.API.IntegrationTests.Endpoints;

/// <summary>The cross-cutting setup: problem details errors, CORS, and OpenAPI in Development only.</summary>
[Collection(PostgresCollection.Name)]
public class ScaffoldTests(PostgresApiFactory factory)
{
    private const string FrontendOrigin = "http://localhost:5173";

    [Fact]
    public async Task UnknownRoute_Returns404ProblemDetails_ToASignedInCaller()
    {
        using var client = factory.CreateClientFor("seed-alice");

        var response = await client.GetAsync("/api/nothing-here");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        using var problem = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        Assert.Equal(404, problem.RootElement.GetProperty("status").GetInt32());
        Assert.False(string.IsNullOrWhiteSpace(problem.RootElement.GetProperty("title").GetString()));
        Assert.False(string.IsNullOrWhiteSpace(problem.RootElement.GetProperty("traceId").GetString()));
    }

    [Fact]
    public async Task UnknownRoute_Returns401_ToAnAnonymousCaller()
    {
        using var client = factory.CreateClient();

        var response = await client.GetAsync("/api/nothing-here");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode); // routes aren't revealed to strangers
    }

    [Theory]
    [InlineData(FrontendOrigin, true)]
    [InlineData("http://evil.example", false)]
    public async Task CorsPreflight_AllowsOnlyTheFrontendOrigin(string origin, bool allowed)
    {
        using var client = factory.CreateClient();
        using var request = new HttpRequestMessage(HttpMethod.Options, "/api/users/me");
        request.Headers.Add("Origin", origin);
        request.Headers.Add("Access-Control-Request-Method", "PATCH");
        request.Headers.Add("Access-Control-Request-Headers", "authorization,content-type");

        var response = await client.SendAsync(request);

        Assert.Equal(allowed, response.Headers.TryGetValues("Access-Control-Allow-Origin", out var values));
        if (allowed)
            Assert.Equal(origin, Assert.Single(values!));
    }

    [Theory]
    [InlineData("Development", HttpStatusCode.OK)]
    [InlineData("Production", HttpStatusCode.NotFound)]
    public async Task OpenApiDocument_IsServedInDevelopmentOnly(string environment, HttpStatusCode expected)
    {
        using var host = factory.WithWebHostBuilder(b => b.UseEnvironment(environment));
        using var client = PostgresApiFactory.WithToken(host.CreateClient(), TestTokens.Supabase("seed-alice", "alice@example.com"));

        var response = await client.GetAsync("/openapi/v1.json");

        Assert.Equal(expected, response.StatusCode);
    }
}
