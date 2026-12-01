namespace SciFiLarpNetwork.Management.ViewModels.Substances;

/// <summary>The server's recipe limits, which the dialog checks itself because a draft recipe is sent only on save.</summary>
internal sealed record SubstanceRecipeLimits(int MaximumQuantity, int MaximumIngredients);
