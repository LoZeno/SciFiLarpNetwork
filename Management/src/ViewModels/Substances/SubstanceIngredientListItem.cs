namespace SciFiLarpNetwork.Management.ViewModels.Substances;

/// <param name="DisplayName">The quantity and name, with a localized tag for archived ingredients.</param>
public sealed record SubstanceIngredientListItem(Guid SubstanceId, string Name, int Quantity, bool IsArchived, string DisplayName);
