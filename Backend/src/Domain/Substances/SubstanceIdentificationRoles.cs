using SciFiLarpNetwork.Backend.Domain.Skills;

namespace SciFiLarpNetwork.Backend.Domain.Substances;

/// <summary>Which substances a character can identify by scanning their card (WEBFORM-20).</summary>
public static class SubstanceIdentificationRoles
{
    /// <param name="gameFlags">The character's flags that count, with those of the features open to everyone.</param>
    public static IReadOnlySet<SubstanceRole> ReadableWith(IReadOnlySet<GameFlag> gameFlags) =>
        gameFlags.Contains(GameFlag.GivesChemicalIdentification)
            ? new HashSet<SubstanceRole> { SubstanceRole.Ingredient, SubstanceRole.Medicine }
            : new HashSet<SubstanceRole>();
}
