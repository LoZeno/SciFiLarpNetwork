namespace SciFiLarpNetwork.Backend.Application.Substances;

/// <param name="Name">The ingredient's current name.</param>
/// <param name="IsArchived">Whether the ingredient has been archived since it was added.</param>
public sealed record SubstanceIngredientSummary(Guid SubstanceId, string Name, int Quantity, bool IsArchived);
