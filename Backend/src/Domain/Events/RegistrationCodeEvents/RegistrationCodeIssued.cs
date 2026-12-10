namespace SciFiLarpNetwork.Backend.Domain.Events.RegistrationCodeEvents;

/// <remarks>Holds neither the code nor its hash: the audit trail never carries either.</remarks>
public sealed record RegistrationCodeIssued(
    Guid CodeId,
    IReadOnlyList<Guid> NetworkIds,
    DateTimeOffset ExpiresAtUtc,
    DateTimeOffset OccurredAtUtc);
