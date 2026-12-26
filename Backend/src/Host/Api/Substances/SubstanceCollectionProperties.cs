using SciFiLarpNetwork.Backend.Domain.Substances;

namespace SciFiLarpNetwork.Backend.Api.Substances;

/// <summary>A page of substances, with the limits the substance dialogs and printing apply.</summary>
/// <param name="Search">The search text the page matches, or <see langword="null"/> for every substance.</param>
/// <param name="SubstanceTypeId">The type the page is filtered by, or <see langword="null"/> for every type.</param>
/// <param name="UseModes">Every use mode, in display order.</param>
public sealed record SubstanceCollectionProperties(
    string Title,
    string Description,
    string? Search,
    Guid? SubstanceTypeId,
    bool IncludesArchived,
    int PageNumber,
    int PageCount,
    long TotalCount,
    int MaximumNameLength,
    int MaximumTextLength,
    int MaximumCost,
    int MaximumEfficacy,
    int MaximumQuantity,
    int MaximumIngredients,
    int MaximumRecipeLevel,
    int MaximumCopiesPerSubstance,
    int MaximumCards,
    int MaximumImageByteCount,
    IReadOnlyList<SubstanceUseMode> UseModes);
