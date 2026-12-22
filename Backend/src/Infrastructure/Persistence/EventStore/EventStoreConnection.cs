using System.Globalization;
using Microsoft.Extensions.Configuration;
using Npgsql;

namespace SciFiLarpNetwork.Backend.Infrastructure.Persistence.EventStore;

/// <summary>
/// The event store's connection string, with a bounded lock wait, so a stream lock held too long fails the waiting
/// statement with <c>55P03</c>, which Marten throws as <c>StreamLockedException</c>, instead of holding the request.
/// </summary>
internal static class EventStoreConnection
{
    public const string LockTimeoutSetting = "EventStore:LockTimeoutMilliseconds";
    private const int DefaultLockTimeoutMilliseconds = 5000;

    /// <summary>Reads <c>EventStore:LockTimeoutMilliseconds</c>; a value that is not a positive whole number stops the server at start-up.</summary>
    public static string WithLockTimeout(string connectionString, IConfiguration configuration)
    {
        var builder = new NpgsqlConnectionStringBuilder(connectionString);
        builder.Options = $"{builder.Options} -c lock_timeout={ReadLockTimeout(configuration)}".TrimStart();
        return builder.ConnectionString;
    }

    private static int ReadLockTimeout(IConfiguration configuration)
    {
        var value = configuration[LockTimeoutSetting];
        if (string.IsNullOrWhiteSpace(value))
        {
            return DefaultLockTimeoutMilliseconds;
        }

        return int.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out var milliseconds) && milliseconds > 0
            ? milliseconds
            : throw new InvalidOperationException(
                $"The setting {LockTimeoutSetting} must be a whole number of milliseconds above 0; it is '{value}'.");
    }
}
