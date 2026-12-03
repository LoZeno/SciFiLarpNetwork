namespace SciFiLarpNetwork.Management.ViewModels.Datapads;

/// <param name="DisplayName">The name and access code, with a localized tag for archived datapads.</param>
public sealed record DatapadListItem(Guid DatapadId, string Name, bool IsArchived, string Href, string DisplayName);
