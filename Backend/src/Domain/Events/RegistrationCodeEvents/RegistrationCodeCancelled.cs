namespace SciFiLarpNetwork.Backend.Domain.Events.RegistrationCodeEvents;

public sealed record RegistrationCodeCancelled(Guid CodeId, DateTimeOffset OccurredAtUtc);
