using Npgsql;

namespace SciFiLarpNetwork.Backend.Tests.Integration.Api.Fixtures;

/// <summary>What a save throws when the database fails, for <see cref="NextCommitHook.FailNextSaveOf{T}"/>.</summary>
internal static class DatabaseFailures
{
    /// <summary>PostgreSQL answered that it refused the save, so nothing was written.</summary>
    public static PostgresException Refusal() =>
        new("The test made the database refuse the save.", "ERROR", "ERROR", PostgresErrorCodes.DiskFull);

    /// <summary>No answer came, so the save may or may not have been committed.</summary>
    public static NpgsqlException LostConnection() => new("The test made the connection fail.");
}
