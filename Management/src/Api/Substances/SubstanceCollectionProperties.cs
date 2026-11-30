namespace SciFiLarpNetwork.Management.Api.Substances;

/// <param name="UseModes">Every use mode, in display order.</param>
internal sealed record SubstanceCollectionProperties(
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
    int MaximumCopiesPerSubstance,
    int MaximumCards,
    int MaximumImageByteCount,
    IReadOnlyList<string> UseModes);
