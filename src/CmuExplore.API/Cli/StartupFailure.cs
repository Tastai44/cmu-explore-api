using System.Net.Sockets;
using Npgsql;

namespace CmuExplore.API.Cli;

/// <summary>
/// Turns a failure to reach the database at startup into one line saying what to check. The app then exits with code 1:
/// an unhandled exception would crash the Alpine image with exit code 139 (segmentation fault), hiding the cause.
/// </summary>
public static class StartupFailure
{
    public const string Setting = "ConnectionStrings__CmuExploreDb";

    public static string Explain(Exception exception)
    {
        var postgres = Find<PostgresException>(exception);
        if (postgres?.SqlState == PostgresErrorCodes.InvalidPassword)
            return $"The database refused the password. Check Password= in {Setting} (Supabase: Project Settings > Database > Reset database password).";
        if (postgres is not null && postgres.MessageText.Contains("tenant/user", StringComparison.OrdinalIgnoreCase))
            return $"The Supabase pooler doesn't know this user on this host. Check Host= and Username= in {Setting}: copy both from Connect > Session pooler (e.g. aws-0-<region>.pooler.supabase.com and postgres.<project-ref>).";
        if (Find<SocketException>(exception) is not null || exception is NpgsqlException { InnerException: TimeoutException or SocketException })
            return $"The database server couldn't be reached. Check Host= and Port= in {Setting} (Supabase session pooler: port 5432).";
        if (postgres is not null)
            return $"The database answered {postgres.SqlState}: {postgres.MessageText}. Check {Setting}.";
        return $"{exception.GetType().Name}: {exception.Message}. Check {Setting}.";
    }

    private static T? Find<T>(Exception? exception) where T : Exception
    {
        for (; exception is not null; exception = exception.InnerException)
            if (exception is T match)
                return match;
        return null;
    }
}
