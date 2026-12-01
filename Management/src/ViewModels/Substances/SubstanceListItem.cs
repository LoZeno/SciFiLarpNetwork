namespace SciFiLarpNetwork.Management.ViewModels.Substances;

/// <param name="Role">The substance's role, which picks its card.</param>
/// <param name="DisplayName">The name and type, with a localized tag for archived substances.</param>
public sealed record SubstanceListItem(Guid SubstanceId, string Name, string Role, bool IsArchived, string Href, string DisplayName);
