using SciFiLarpNetwork.Backend.Domain.CharacterCategories;

namespace SciFiLarpNetwork.Backend.Domain.Events.SpeciesEvents;

/// <summary>Changes no character: characters keep the baseline skills stored when the species was picked.</summary>
public sealed record SpeciesDetailsChanged(
    Guid SpeciesId,
    string Name,
    string NormalizedName,
    BaselineSkill[] BaselineSkills,
    DateTimeOffset OccurredAtUtc);
