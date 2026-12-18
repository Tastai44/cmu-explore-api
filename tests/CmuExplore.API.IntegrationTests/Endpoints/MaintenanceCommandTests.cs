using System.Net;
using CmuExplore.API.Cli;
using CmuExplore.API.IntegrationTests.Infrastructure;
using CmuExplore.Domain.Enums;
using Microsoft.EntityFrameworkCore;

namespace CmuExplore.API.IntegrationTests.Endpoints;

/// <summary>The one-off commands (<c>migrate</c>, <c>grant-admin</c>, <c>revoke-admin</c>) a deployment runs.</summary>
[Collection(PostgresCollection.Name)]
public class MaintenanceCommandTests(PostgresApiFactory factory) : WriteTestBase(factory)
{
    [Fact]
    public async Task GrantAdmin_GivesTheAdminPolicy_AndRevokeAdminTakesItAway()
    {
        var output = new StringWriter();
        Assert.Equal(0, await MaintenanceCommands.RunAsync(Factory.Services, ["grant-admin", Stranger.Email.ToUpperInvariant()], output));
        Assert.Equal(UserRole.Admin, await RoleOf(Stranger.Id));
        // The Admin policy reads the role from the database, so the next request is an admin's (deleting another's report).
        var owner = await SaveAsync(TestData.Post(Owner));
        await As(Stranger).DeleteAsync($"/api/posts/{owner.Id}/reports/none").Is(HttpStatusCode.NotFound);

        Assert.Equal(0, await MaintenanceCommands.RunAsync(Factory.Services, ["revoke-admin", Stranger.Email], output));
        Assert.Equal(UserRole.User, await RoleOf(Stranger.Id));
        await As(Stranger).DeleteAsync($"/api/posts/{owner.Id}/reports/none").Is(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task GrantAdmin_ForAnUnknownEmail_FailsWithoutChangingAnything()
    {
        var output = new StringWriter();
        Assert.Equal(1, await MaintenanceCommands.RunAsync(Factory.Services, ["grant-admin", "nobody-here@example.com"], output));
        Assert.Contains("sign in once", output.ToString());
        Assert.Equal(2, await MaintenanceCommands.RunAsync(Factory.Services, ["grant-admin"], output));
    }

    [Fact]
    public async Task Migrate_OnAnUpToDateDatabase_Succeeds()
    {
        var output = new StringWriter();
        Assert.Equal(0, await MaintenanceCommands.RunAsync(Factory.Services, ["MIGRATE"], output));
        Assert.True(MaintenanceCommands.IsCommand(["grant-admin", "x@example.com"]));
        Assert.False(MaintenanceCommands.IsCommand([]));
        Assert.False(MaintenanceCommands.IsCommand(["--urls", "http://+:8080"]));
    }

    private async Task<UserRole> RoleOf(string userId)
    {
        await using var db = Db();
        return await db.Users.Where(u => u.Id == userId).Select(u => u.Role).SingleAsync();
    }
}
