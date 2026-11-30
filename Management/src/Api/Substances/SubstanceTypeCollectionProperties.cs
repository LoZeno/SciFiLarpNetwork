namespace SciFiLarpNetwork.Management.Api.Substances;

/// <param name="Roles">Every role a new type can have, in display order.</param>
internal sealed record SubstanceTypeCollectionProperties(
    string Title,
    string Description,
    bool IncludesArchived,
    int MaximumNameLength,
    IReadOnlyList<string> Roles);
