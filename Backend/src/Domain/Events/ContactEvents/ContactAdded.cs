namespace SciFiLarpNetwork.Backend.Domain.Events.ContactEvents;

/// <summary>A contact added by hand.</summary>
public sealed record ContactAdded(
    Guid ContactListId,
    Guid InboxId,
    Guid ContactId,
    string Name,
    string Address,
    string? Notes,
    DateTimeOffset OccurredAtUtc);
