using SciFiLarpNetwork.Backend.Infrastructure.Datapads;

namespace SciFiLarpNetwork.Backend.Infrastructure.Breaches.BreachDocuments;

/// <summary>A character's latest breach of a network, open or ended.</summary>
/// <param name="Id">The stream, made from the character and the network (see <c>BreachRules.StreamId</c>).</param>
/// <param name="SessionId">The hacking session the breach was made in.</param>
/// <param name="CopyDatapad">The datapad chosen for copies, if any.</param>
public sealed record BreachDocument(
    Guid Id,
    Guid BreachId,
    Guid CharacterId,
    Guid NetworkId,
    string NetworkName,
    Guid DeviceId,
    Guid SessionId,
    DateTimeOffset StartedAtUtc,
    DateTimeOffset? EndedAtUtc = null,
    DatapadKey? CopyDatapad = null)
{
    /// <summary>The nodes opened in this breach, each once.</summary>
    public OpenedBreachNode[] OpenedNodes { get; init; } = [];
}
