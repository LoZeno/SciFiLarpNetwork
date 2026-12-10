using SciFiLarpNetwork.Backend.Domain.CharacterCategories;

namespace SciFiLarpNetwork.Backend.Domain.Events.SpeciesEvents;

/// <param name="BaselineSkills">The skills a character receives, free and without a talent, when this species is picked.</param>
public sealed record SpeciesCreated(
    Guid SpeciesId,
    string Name,
    string NormalizedName,
    BaselineSkill[] BaselineSkills,
    DateTimeOffset OccurredAtUtc);
