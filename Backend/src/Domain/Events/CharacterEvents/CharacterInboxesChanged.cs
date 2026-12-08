namespace SciFiLarpNetwork.Backend.Domain.Events.CharacterEvents;

/// <summary>
/// Records on the character stream that some of its inboxes opened, closed, reopened, or were renamed; the changes
/// themselves are on the inbox streams. It moves the character version, so a stale edit of the inboxes is rejected.
/// </summary>
public sealed record CharacterInboxesChanged(Guid CharacterId, IReadOnlyList<Guid> InboxIds, DateTimeOffset OccurredAtUtc);
