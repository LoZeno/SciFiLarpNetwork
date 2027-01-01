namespace SciFiLarpNetwork.Backend.Infrastructure.Persistence.EventStore;

/// <summary>The PostgreSQL user the event store connects with.</summary>
public enum EventStoreConnection
{
    /// <summary><c>ConnectionStrings:EventStore</c>, for the running backend.</summary>
    Runtime,

    /// <summary>
    /// <c>ConnectionStrings:EventStoreMaintenance</c>, or <c>ConnectionStrings:EventStore</c> without it, for the commands
    /// that read or change the schema.
    /// </summary>
    Maintenance
}
