using SciFiLarpNetwork.Backend.Domain.Identifiers;
using SciFiLarpNetwork.Backend.Domain.Items;
using SciFiLarpNetwork.Backend.Domain.Substances;

namespace SciFiLarpNetwork.Backend.Domain.Workbenches;

/// <summary>Rules every workbench shares (WEBFORM-23).</summary>
public static class WorkbenchRules
{
    /// <summary>The most cards a mix can hold: the largest recipe of substances or items there can be.</summary>
    public static readonly int MaximumCards = Math.Max(
        SubstanceRecipes.MaximumIngredients * SubstanceRecipes.MaximumQuantity,
        ItemRecipes.MaximumComponents * ItemRecipes.MaximumQuantity);

    /// <summary>How long after the wait the result can still be asked for; then the attempt expires.</summary>
    public static readonly TimeSpan ResultWindow = TimeSpan.FromMinutes(5);

    private static readonly Guid StreamNamespace = new("8d0b7c52-3f1e-4c86-a7d9-16e2b94f50ac");

    /// <summary>
    /// The one stream of a character's attempts at every workbench. Every start is appended to it, so one attempt runs
    /// at a time and the limit of starts holds when two starts overlap.
    /// </summary>
    public static Guid StreamId(Guid characterId) => NameBasedIds.Create(StreamNamespace, characterId.ToString("D"));
}
