namespace SciFiLarpNetwork.Backend.Domain.Events.ContactEvents;

public sealed record ContactRemoved(Guid ContactListId, Guid ContactId, DateTimeOffset OccurredAtUtc);
