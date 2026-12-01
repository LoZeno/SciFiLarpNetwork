namespace SciFiLarpNetwork.Backend.Domain.Substances;

/// <summary>One ingredient of a recipe: an ingredient substance, and how many of it the recipe needs.</summary>
public sealed record SubstanceIngredient(Guid SubstanceId, int Quantity);
