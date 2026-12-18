using CmuExplore.Domain.Enums;
using CmuExplore.Infrastructure.Persistence;

namespace CmuExplore.API.Cli;

/// <summary>
/// One-off commands run with the same image and settings as the API, instead of starting the web server:
/// <code>
/// dotnet CmuExplore.API.dll migrate                     # apply pending migrations (a release / pre-deploy step)
/// dotnet CmuExplore.API.dll grant-admin user@cmu.ac.th  # make an existing profile an admin
/// dotnet CmuExplore.API.dll revoke-admin user@cmu.ac.th
/// </code>
/// In Docker: <c>docker run --rm --env-file prod.env cmu-explore-api migrate</c>.
/// </summary>
public static class MaintenanceCommands
{
    public static readonly string[] Names = ["migrate", "grant-admin", "revoke-admin"];

    public static bool IsCommand(string[] args) => args.Length > 0 && Names.Contains(args[0], StringComparer.OrdinalIgnoreCase);

    /// <returns>The process exit code: 0 done, 1 failed (with the reason written), 2 wrong usage.</returns>
    public static async Task<int> RunAsync(IServiceProvider services, string[] args, TextWriter output)
    {
        try
        {
            return await RunCommandAsync(services, args, output);
        }
        catch (Exception ex)
        {
            // A clean exit with the cause (unhandled, the Alpine image would crash with exit code 139).
            await output.WriteLineAsync($"{args[0]} failed. {StartupFailure.Explain(ex)}");
            return 1;
        }
    }

    private static async Task<int> RunCommandAsync(IServiceProvider services, string[] args, TextWriter output)
    {
        switch (args[0].ToLowerInvariant())
        {
            case "migrate":
                await services.MigrateDatabaseAsync();
                await output.WriteLineAsync("Migrations applied.");
                return 0;

            case "grant-admin" or "revoke-admin" when args.Length == 2:
                var role = args[0].Equals("grant-admin", StringComparison.OrdinalIgnoreCase) ? UserRole.Admin : UserRole.User;
                if (!await services.SetRoleByEmailAsync(args[1], role))
                {
                    await output.WriteLineAsync($"No profile with the email '{args[1]}'. The person must sign in once first.");
                    return 1;
                }
                await output.WriteLineAsync($"{args[1]} is now {(role == UserRole.Admin ? "an admin" : "a regular user")}.");
                return 0;

            default:
                await output.WriteLineAsync($"Usage: {args[0]} <email>");
                return 2;
        }
    }
}
