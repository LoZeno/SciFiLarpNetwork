namespace SciFiLarpNetwork.Management.Api.EventPrints;

/// <summary>An event's print list, in its four groups.</summary>
/// <param name="EventStatus">The event's status: <c>open</c> or <c>closed</c>.</param>
internal sealed record EventPrintListProperties(
    Guid EventId,
    int EventNumber,
    string EventName,
    string EventStatus,
    IReadOnlyList<EventPrintGroupProperties> Groups);
