namespace SciFiLarpNetwork.Backend.Application.Substances;

/// <param name="Search">Matches substances whose name, description or effect contains the text, ignoring case; blank
/// matches everything.</param>
/// <param name="SubstanceTypeId">Only substances of this type, or every type when <see langword="null"/>.</param>
/// <param name="PageNumber">The one-based page; pages hold <see cref="PageSize"/> substances ordered by name.</param>
public sealed record SubstanceQuery(string? Search, Guid? SubstanceTypeId, bool IncludeArchived, int PageNumber)
{
    public const int PageSize = 50;
}
