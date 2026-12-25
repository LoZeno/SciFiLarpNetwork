using SciFiLarpNetwork.Backend.Application.Substances;
using SciFiLarpNetwork.Backend.Domain.Substances;
using SciFiLarpNetwork.Backend.Localization.Text;

namespace SciFiLarpNetwork.Backend.Api.Substances;

/// <summary>
/// The labels an ingredient-card or substance-card template prints, in the request language. The names are part of the
/// template data contract documented in docs/architecture/substance-cards.md; each is localized from the
/// <c>ingredientCards.</c> or <c>substanceCards.</c> key of the same name. Roles are localized from
/// <c>substances.role.</c> keys, and use modes from <c>substances.useMode.</c> keys.
/// </summary>
public static class SubstanceCardLabels
{
    public static readonly IReadOnlyList<string> IngredientNames =
        ["documentTitle", "ingredient", "code", "useMode", "type", "description", "effect", "efficacy", "expires"];

    public static readonly IReadOnlyList<string> SubstanceNames =
        ["documentTitle", "substance", "code", "useMode", "type", "description", "effect", "efficacy", "expires"];

    public static IReadOnlyDictionary<string, string> Localize(SubstanceCardKind kind, IApplicationText text) =>
        kind == SubstanceCardKind.Ingredient
            ? Localize("ingredientCards", IngredientNames, text)
            : Localize("substanceCards", SubstanceNames, text);

    public static IReadOnlyDictionary<SubstanceRole, string> Roles(IApplicationText text) =>
        Enum.GetValues<SubstanceRole>().ToDictionary(role => role, role => text.GetLocalizedText(RoleKey(role)));

    public static IReadOnlyDictionary<SubstanceUseMode, string> UseModes(IApplicationText text) =>
        Enum.GetValues<SubstanceUseMode>().ToDictionary(useMode => useMode, useMode => text.GetLocalizedText(UseModeKey(useMode)));

    /// <summary>The localization key of a use mode's name, for example <c>substances.useMode.contact</c>.</summary>
    public static string UseModeKey(SubstanceUseMode useMode) =>
        $"substances.useMode.{CamelCase(useMode.ToString())}";

    private static string RoleKey(SubstanceRole role) => $"substances.role.{CamelCase(role.ToString())}";

    private static string CamelCase(string name) => $"{char.ToLowerInvariant(name[0])}{name[1..]}";

    private static Dictionary<string, string> Localize(string prefix, IReadOnlyList<string> names, IApplicationText text) =>
        names.ToDictionary(name => name, name => text.GetLocalizedText($"{prefix}.{name}"), StringComparer.Ordinal);
}
