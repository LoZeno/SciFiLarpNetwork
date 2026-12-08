namespace SciFiLarpNetwork.Backend.Domain.Events.SpeciesEvents;

/// <summary>Changes no character: characters keep the baseline talent stored when the entry was picked.</summary>
public sealed record SpeciesDetailsChanged(
    Guid SpeciesId,
    string Name,
    string NormalizedName,
    int? TalentLimit,
    Guid? BaselineTalentId,
    DateTimeOffset OccurredAtUtc);
