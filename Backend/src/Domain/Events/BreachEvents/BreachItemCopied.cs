using SciFiLarpNetwork.Backend.Domain.Breaches;

namespace SciFiLarpNetwork.Backend.Domain.Events.BreachEvents;

/// <summary>The hacker copied something from the breached network to a datapad.</summary>
/// <param name="DatapadId">The datapad that took the copy.</param>
/// <param name="AttachmentTitle">
/// The title of the attachment that was copied from the message <paramref name="Item"/>; <see langword="null"/> for a copy of
/// the item itself.
/// </param>
public sealed record BreachItemCopied(
    Guid BreachId,
    Guid CharacterId,
    Guid NetworkId,
    Guid DeviceId,
    BreachedItem Item,
    Guid DatapadId,
    DateTimeOffset OccurredAtUtc,
    string? AttachmentTitle = null);
