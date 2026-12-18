using System.Net.Sockets;
using CmuExplore.API.Cli;
using CmuExplore.API.IntegrationTests.Infrastructure;
using Microsoft.AspNetCore.Hosting;
using Npgsql;

namespace CmuExplore.API.IntegrationTests.Endpoints;

/// <summary>
/// Database failures at startup end with a hint and exit code 1, not an unhandled exception (which crashes the Alpine
/// image with exit code 139, as seen on the first Render deploy).
/// </summary>
[Collection(PostgresCollection.Name)]
public class StartupFailureTests(PostgresApiFactory factory)
{
    [Fact]
    public void Explain_NamesWhatToCheck_ForEachSupabaseConnectionFailure()
    {
        Assert.Contains("refused the password",
            StartupFailure.Explain(new PostgresException("password authentication failed", "FATAL", "FATAL", PostgresErrorCodes.InvalidPassword)));
        Assert.Contains("Check Host= and Username=",
            StartupFailure.Explain(new PostgresException("(ENOTFOUND) tenant/user postgres.x not found", "FATAL", "FATAL", "XX000")));
        Assert.Contains("couldn't be reached",
            StartupFailure.Explain(new NpgsqlException("Failed to connect", new SocketException((int)SocketError.ConnectionRefused))));
        Assert.Contains(StartupFailure.Setting, StartupFailure.Explain(new InvalidOperationException("other")));
    }

    [Fact]
    public async Task Migrate_AgainstAnUnreachableDatabase_ExitsWithOneAndAHint()
    {
        using var unreachable = factory.WithWebHostBuilder(b => b
            .UseSetting("ConnectionStrings:CmuExploreDb", "Host=127.0.0.1;Port=1;Database=x;Username=x;Password=x;Timeout=3")
            .UseSetting("Database:MigrateOnStartup", "false")
            .UseSetting("Database:SeedOnStartup", "false"));
        var output = new StringWriter();

        Assert.Equal(1, await MaintenanceCommands.RunAsync(unreachable.Services, ["migrate"], output));
        Assert.Contains("couldn't be reached", output.ToString());
    }
}
