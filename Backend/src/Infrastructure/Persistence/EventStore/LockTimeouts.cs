using JasperFx.Events;
using Npgsql;

namespace SciFiLarpNetwork.Backend.Infrastructure.Persistence.EventStore;

/// <summary>
/// Tells a save that waited longer than <c>EventStore:LockTimeoutMilliseconds</c> for another save's lock. PostgreSQL
/// aborted its transaction, so nothing was written. Marten throws it as <see cref="StreamLockedException"/>, or, once
/// the session holds a transaction, wraps PostgreSQL's <c>55P03</c> in another exception.
/// </summary>
public static class LockTimeouts
{
    public static bool IsLockTimeout(this Exception exception) =>
        exception is StreamLockedException or PostgresException { SqlState: PostgresErrorCodes.LockNotAvailable }
        || exception.InnerException?.IsLockTimeout() == true;
}
