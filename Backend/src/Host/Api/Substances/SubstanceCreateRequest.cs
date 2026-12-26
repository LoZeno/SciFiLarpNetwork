using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;
using SciFiLarpNetwork.Backend.Application.Substances;
using SciFiLarpNetwork.Backend.Domain.Substances;

namespace SciFiLarpNetwork.Backend.Api.Substances;

/// <param name="Ingredients">The new substance's recipe; none when omitted. Ingredients have no recipe.</param>
/// <param name="ClonedFromSubstanceId">The substance being cloned; the new substance also gets its current picture.</param>
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record SubstanceCreateRequest(
    [Required] string Name,
    [property: JsonRequired] Guid SubstanceTypeId,
    [property: JsonRequired] Guid RarityId,
    string? Description,
    string? Effect,
    [property: JsonRequired] int Cost,
    DateOnly? ExpiresOn,
    [property: JsonRequired] SubstanceUseMode UseMode,
    [property: JsonRequired] int Efficacy,
    [property: JsonRequired] int RecipeLevel,
    IReadOnlyList<SubstanceIngredientRequest>? Ingredients,
    Guid? ClonedFromSubstanceId)
{
    public SubstanceCreation ToCreation() =>
        new(
            new SubstanceDefinition(Name, SubstanceTypeId, RarityId, Description, Effect, Cost, ExpiresOn, UseMode, Efficacy, RecipeLevel),
            [.. (Ingredients ?? []).Select(ingredient => new SubstanceIngredient(ingredient.SubstanceId, ingredient.Quantity))],
            ClonedFromSubstanceId);
}
