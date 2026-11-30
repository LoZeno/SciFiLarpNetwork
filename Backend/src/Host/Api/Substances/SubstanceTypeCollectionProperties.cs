using SciFiLarpNetwork.Backend.Domain.Substances;

namespace SciFiLarpNetwork.Backend.Api.Substances;

/// <param name="Roles">Every role a new type can have, in display order.</param>
public sealed record SubstanceTypeCollectionProperties(
    string Title,
    string Description,
    bool IncludesArchived,
    int MaximumNameLength,
    IReadOnlyList<SubstanceRole> Roles);
