namespace SciFiLarpNetwork.Backend.Infrastructure.Persistence.EventStore;

/// <summary>What the PostgreSQL user of a command must be able to do.</summary>
public enum CommandRight
{
    Connect,
    ChangeSchema,
    EmptyTables
}
