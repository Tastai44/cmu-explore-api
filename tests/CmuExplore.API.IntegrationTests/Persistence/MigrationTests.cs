using CmuExplore.API.IntegrationTests.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace CmuExplore.API.IntegrationTests.Persistence;

[Collection(PostgresCollection.Name)]
public class MigrationTests(PostgresApiFactory factory)
{
    [Fact]
    public async Task AllMigrationsAreApplied_AndTheModelHasNoUnmigratedChanges()
    {
        await using var db = factory.CreateDbContext();

        Assert.Empty(await db.Database.GetPendingMigrationsAsync());
        Assert.False(db.Database.HasPendingModelChanges(), "The model changed without a migration: run dotnet ef migrations add.");
    }
}
