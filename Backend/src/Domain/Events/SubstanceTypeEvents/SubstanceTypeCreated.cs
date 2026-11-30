using SciFiLarpNetwork.Backend.Domain.Substances;

namespace SciFiLarpNetwork.Backend.Domain.Events.SubstanceTypeEvents;

/// <param name="Role">The type's role, which never changes.</param>
public sealed record SubstanceTypeCreated(
    Guid SubstanceTypeId,
    string Name,
    string NormalizedName,
    SubstanceRole Role,
    DateTimeOffset OccurredAtUtc);
