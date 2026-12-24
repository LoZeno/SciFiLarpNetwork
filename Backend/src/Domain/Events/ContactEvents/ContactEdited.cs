namespace SciFiLarpNetwork.Backend.Domain.Events.ContactEvents;

/// <summary>The contact as it is after the edit.</summary>
/// <param name="LinkedInboxId">
/// The inbox the contact still follows; <see langword="null"/> when it was added by hand, or the edit changed its address.
/// </param>
public sealed record ContactEdited(
    Guid ContactListId,
    Guid ContactId,
    string Name,
    string Address,
    string? Notes,
    Guid? LinkedInboxId,
    DateTimeOffset OccurredAtUtc);
