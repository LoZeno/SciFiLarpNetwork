namespace SciFiLarpNetwork.Backend.Domain.Events.RegistrationCodeEvents;

public sealed record RegistrationCodeUsed(Guid CodeId, Guid DeviceId, DateTimeOffset OccurredAtUtc);
