using SciFiLarpNetwork.Backend.Domain.Substances;

namespace SciFiLarpNetwork.Backend.Domain.Events.SubstanceEvents;

/// <summary>Records the substance's whole new recipe after an addition, a quantity change or a removal. An empty recipe resets the recipe level to 0.</summary>
public sealed record SubstanceRecipeChanged(
    Guid SubstanceId,
    SubstanceIngredient[] Ingredients,
    string RecipeKey,
    DateTimeOffset OccurredAtUtc);
