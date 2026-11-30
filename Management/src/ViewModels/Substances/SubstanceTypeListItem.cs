namespace SciFiLarpNetwork.Management.ViewModels.Substances;

/// <param name="DisplayName">“Name (Role)”, with a localized tag for archived types.</param>
public sealed record SubstanceTypeListItem(Guid Id, string Name, bool IsArchived, string Href, string DisplayName);
