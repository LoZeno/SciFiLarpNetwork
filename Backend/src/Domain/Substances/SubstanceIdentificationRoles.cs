using SciFiLarpNetwork.Backend.Domain.Skills;

namespace SciFiLarpNetwork.Backend.Domain.Substances;

/// <summary>Which substances a character can identify by a code on their card (WEBFORM-20, WEBFORM-21).</summary>
public static class SubstanceIdentificationRoles
{
    private static readonly Dictionary<GameFlag, SubstanceRole[]> RolesByFlag = new()
    {
        [GameFlag.GivesChemicalIdentification] = [SubstanceRole.Ingredient, SubstanceRole.Medicine],
        [GameFlag.GivesToxinIdentification] = [SubstanceRole.Ingredient, SubstanceRole.Toxin, SubstanceRole.Drug]
    };

    /// <param name="gameFlags">The character's flags that count, with those of the features open to everyone.</param>
    public static IReadOnlySet<SubstanceRole> ReadableWith(IReadOnlySet<GameFlag> gameFlags) =>
        RolesByFlag
            .Where(readable => gameFlags.Contains(readable.Key))
            .SelectMany(readable => readable.Value)
            .ToHashSet();
}
