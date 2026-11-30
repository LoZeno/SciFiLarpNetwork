using SciFiLarpNetwork.Backend.Domain.Substances;

namespace SciFiLarpNetwork.Backend.Application.Substances;

/// <param name="Search">Matches substances whose name, description or effect contains the text, ignoring case; blank
/// matches everything.</param>
/// <param name="SubstanceTypeId">Only substances of this type, or every type when <see langword="null"/>.</param>
/// <param name="PageNumber">The one-based page; pages hold <see cref="PageSize"/> substances ordered by name.</param>
/// <param name="Role">Only substances of this role, or every role when <see langword="null"/>. The recipe dialog asks
/// for ingredients, so its list is never cut short by substances it would not offer.</param>
public sealed record SubstanceQuery(string? Search, Guid? SubstanceTypeId, bool IncludeArchived, int PageNumber,
    SubstanceRole? Role = null)
{
    public const int PageSize = 50;
}
