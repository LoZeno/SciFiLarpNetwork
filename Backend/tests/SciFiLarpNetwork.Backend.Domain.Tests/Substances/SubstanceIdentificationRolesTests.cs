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
    public void ToxinIdentificationReadsIngredientsToxinsAndDrugs() =>
        Assert.Equivalent(
            new[] { SubstanceRole.Ingredient, SubstanceRole.Toxin, SubstanceRole.Drug },
            SubstanceIdentificationRoles.ReadableWith(new HashSet<GameFlag> { GameFlag.GivesToxinIdentification }),
            strict: true);

    [Fact]
    public void BothIdentificationsTogetherReadEveryRole() =>
        Assert.Equivalent(
            Enum.GetValues<SubstanceRole>(),
            SubstanceIdentificationRoles.ReadableWith(
                new HashSet<GameFlag> { GameFlag.GivesChemicalIdentification, GameFlag.GivesToxinIdentification }),
            strict: true);

    [Fact]
    public void OtherFlagsReadNothing() =>
        Assert.Empty(SubstanceIdentificationRoles.ReadableWith(
            new HashSet<GameFlag> { GameFlag.GivesMedicalAnalysis, GameFlag.AccessMedicalChemistryLab }));
}
