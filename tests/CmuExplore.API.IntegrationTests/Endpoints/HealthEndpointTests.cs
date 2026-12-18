using System.Net;
using CmuExplore.API.IntegrationTests.Infrastructure;

namespace CmuExplore.API.IntegrationTests.Endpoints;

/// <summary>Smoke test: the API starts against a real PostgreSQL and reports itself healthy.</summary>
[Collection(PostgresCollection.Name)]
public class HealthEndpointTests(PostgresApiFactory factory)
{
    [Fact]
    public async Task Health_IsPublic_AndReportsHealthyWhenTheDatabaseAnswers()
    {
        using var client = factory.CreateClient();

        var response = await client.GetAsync("/health");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("Healthy", await response.Content.ReadAsStringAsync());
    }
}
