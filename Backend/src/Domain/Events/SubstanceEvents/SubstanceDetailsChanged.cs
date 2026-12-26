using SciFiLarpNetwork.Backend.Domain.Substances;

namespace SciFiLarpNetwork.Backend.Domain.Events.SubstanceEvents;

/// <summary>Records every new detail of an edit in one event; the recipe and the image have events of their own.</summary>
/// <param name="RecipeLevel">The level a character needs to make the substance; 0 while it has no recipe.</param>
public sealed record SubstanceDetailsChanged(
    Guid SubstanceId,
    string Name,
    string NormalizedName,
    Guid SubstanceTypeId,
    Guid RarityId,
    string? Description,
    string? Effect,
    int Cost,
    DateOnly? ExpiresOn,
    SubstanceUseMode UseMode,
    int Efficacy,
    int RecipeLevel,
    DateTimeOffset OccurredAtUtc);
