namespace SciFiLarpNetwork.Backend.Infrastructure.Persistence.EventStore;

/// <summary>Who changes the database schema, from <c>EventStore:SchemaChanges</c>.</summary>
internal enum SchemaChanges
{
    /// <summary>The backend creates and updates the schema when it starts.</summary>
    Automatic,

    /// <summary>An operator applies schema changes with <c>SciFiLarpNetwork.Database apply</c>; the running backend only checks them.</summary>
    Manual
}
