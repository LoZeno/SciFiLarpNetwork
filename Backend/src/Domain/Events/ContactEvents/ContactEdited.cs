namespace SciFiLarpNetwork.Backend.Domain.Events.ContactEvents;

/// <summary>The contact as it is after the edit.</summary>
public sealed record ContactEdited(
    Guid ContactListId,
    Guid ContactId,
    string Name,
    string Address,
    string? Notes,
    DateTimeOffset OccurredAtUtc);
