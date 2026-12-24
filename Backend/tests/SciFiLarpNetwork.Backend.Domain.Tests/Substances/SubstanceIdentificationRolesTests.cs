using SciFiLarpNetwork.Backend.Domain.Skills;
using SciFiLarpNetwork.Backend.Domain.Substances;

namespace SciFiLarpNetwork.Backend.Tests.Domain.Substances;

public sealed class SubstanceIdentificationRolesTests
{
    [Fact]
    public void ChemicalIdentificationReadsIngredientsAndMedicines() =>
        Assert.Equivalent(
            new[] { SubstanceRole.Ingredient, SubstanceRole.Medicine },
            SubstanceIdentificationRoles.ReadableWith(new HashSet<GameFlag> { GameFlag.GivesChemicalIdentification }),
            strict: true);

    [Fact]
    public void OtherFlagsReadNothing() =>
        Assert.Empty(SubstanceIdentificationRoles.ReadableWith(
            new HashSet<GameFlag> { GameFlag.GivesMedicalAnalysis, GameFlag.AccessMedicalChemistryLab }));
}
