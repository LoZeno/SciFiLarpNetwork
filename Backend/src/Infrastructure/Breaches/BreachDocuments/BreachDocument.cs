using System.Text.Json.Serialization;
using SciFiLarpNetwork.Backend.Domain.BreachAlerts;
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
    /// <summary>What alerts need; <see langword="null"/> for a breach stored before SPEC-70, which raises none.</summary>
    public BreachWatch? Watch { get; init; }

    /// <summary>The nodes opened in this breach. A node closed by a raised level and opened again is there twice.</summary>
    public OpenedBreachNode[] OpenedNodes { get; init; } = [];

    /// <summary>The folders, files and messages opened in this breach. An item locked again and hacked again is there twice.</summary>
    public OpenedBreachItem[] OpenedItems { get; init; } = [];

    /// <summary>The news stories whose challenge was won in this breach. A story hacked again after it was made harder is there
    /// twice.</summary>
    public OpenedBreachStory[] OpenedStories { get; init; } = [];

    /// <summary>The won challenge that the hacker can still plant a story with; <see langword="null"/> without one.</summary>
    public WonPlanting? Planting { get; init; }

    /// <summary>The files and messages whose text has already been shown decoding.</summary>
    /// <remarks>Stored under its name from before messages decoded, so that a breach open during that update keeps it.</remarks>
    [JsonPropertyName("DecodedFileIds")]
    public Guid[] DecodedItemIds { get; init; } = [];
}
