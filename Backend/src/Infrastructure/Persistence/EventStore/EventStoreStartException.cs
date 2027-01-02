namespace SciFiLarpNetwork.Backend.Infrastructure.Persistence.EventStore;

/// <summary>The backend or the database program cannot work with the database or its settings as they are. The message is for the operator and holds
/// no connection details, so the database's own error is not kept.</summary>
public sealed class EventStoreStartException : Exception
{
    internal EventStoreStartException(string message, bool serverIsUnavailable = false) : base(message) =>
        ServerIsUnavailable = serverIsUnavailable;

    /// <summary>The database server cannot be reached or is still starting, so a later attempt may work.</summary>
    internal bool ServerIsUnavailable { get; }
}
