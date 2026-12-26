using SciFiLarpNetwork.Backend.Application.Substances;
using SciFiLarpNetwork.Backend.Domain.Substances;

namespace SciFiLarpNetwork.Backend.Tests.Application.Substances;

public sealed class SubstanceDefinitionValidatorTests
{
    private static readonly SubstanceDefinition Valid =
        new("Antidote", Guid.NewGuid(), Guid.NewGuid(), "A clear liquid.", "Cures one poison.", 10, new DateOnly(2027, 1, 1),
            SubstanceUseMode.Ingestion, 3);

    public static TheoryData<SubstanceDefinition, SubstanceOutcome> Cases => new()
    {
        { Valid, SubstanceOutcome.Succeeded },
        { Valid with { Description = null, Effect = null, ExpiresOn = null, Cost = 0, Efficacy = 0 }, SubstanceOutcome.Succeeded },
        { Valid with { ExpiresOn = new DateOnly(2000, 1, 1) }, SubstanceOutcome.Succeeded },
        { Valid with { Cost = 999_999, Efficacy = 999 }, SubstanceOutcome.Succeeded },
        { Valid with { Name = "  " }, SubstanceOutcome.InvalidName },
        { Valid with { Name = new string('a', 65) }, SubstanceOutcome.InvalidName },
        { Valid with { Name = "bad\tname" }, SubstanceOutcome.InvalidName },
        { Valid with { Description = new string('a', 4001) }, SubstanceOutcome.InvalidDescription },
        { Valid with { Description = "bad\0text" }, SubstanceOutcome.InvalidDescription },
        { Valid with { Effect = new string('a', 4001) }, SubstanceOutcome.InvalidEffect },
        { Valid with { Cost = -1 }, SubstanceOutcome.InvalidCost },
        { Valid with { Cost = 1_000_000 }, SubstanceOutcome.InvalidCost },
        { Valid with { UseMode = (SubstanceUseMode)99 }, SubstanceOutcome.InvalidUseMode },
        { Valid with { Efficacy = -1 }, SubstanceOutcome.InvalidEfficacy },
        { Valid with { Efficacy = 1000 }, SubstanceOutcome.InvalidEfficacy },
        { Valid with { RecipeLevel = -1 }, SubstanceOutcome.InvalidRecipeLevel },
        { Valid with { RecipeLevel = 100 }, SubstanceOutcome.InvalidRecipeLevel }
    };

    [Theory]
    [MemberData(nameof(Cases))]
    public void ValidatesEveryTypedDetail(SubstanceDefinition definition, SubstanceOutcome expected)
    {
        Assert.Equal(expected, SubstanceDefinitionValidator.Validate(definition));
    }
}
