namespace SciFiLarpNetwork.Backend.Infrastructure.EventPrints.EventPrintDocuments;

/// <summary>An event's print list, in its own stream whose identifier is made from the event's.</summary>
public sealed record EventPrintListDocument(Guid Id, Guid LarpEventId, EventPrintListEntry[] Entries)
{
    /// <summary>The print list stream version, set by Marten for aggregate projection documents.</summary>
    public long Version { get; set; }
}
