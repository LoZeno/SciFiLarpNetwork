using SciFiLarpNetwork.Backend.Application.HackingPlugs;
using SciFiLarpNetwork.Backend.Domain.HackingPlugs;

namespace SciFiLarpNetwork.Backend.Tests.Application.HackingPlugs;

public sealed class PlugDefinitionValidatorTests
{
    private static readonly PlugDefinition Valid = new("Spike", PlugPower.Guarantee(3), PlugUsageMode.SingleUse, 1);

    public static TheoryData<PlugDefinition, PlugOutcome> Definitions => new()
    {
        { Valid, PlugOutcome.Succeeded },
        { Valid with { Name = " " }, PlugOutcome.InvalidName },
        { Valid with { Power = PlugPower.Guarantee(0) }, PlugOutcome.InvalidLevel },
        { Valid with { Power = PlugPower.Boost(0, 1) }, PlugOutcome.InvalidBoost },
        { Valid with { Power = PlugPower.Boost(1, 0) }, PlugOutcome.InvalidCeiling },
        { Valid with { RemainingUses = 0 }, PlugOutcome.InvalidRemainingUses },
        { Valid with { Name = " ", RemainingUses = 0 }, PlugOutcome.InvalidName }
    };

    [Theory]
    [MemberData(nameof(Definitions))]
    public void DefinitionHasTheOutcomeOfItsFirstFailedCheck(PlugDefinition definition, PlugOutcome expected) =>
        Assert.Equal(expected, PlugDefinitionValidator.Validate(definition, previousMode: null));

    [Fact]
    public void UsedPlugCanBeEditedWithoutGivingItsUseBack() =>
        Assert.Equal(PlugOutcome.Succeeded,
            PlugDefinitionValidator.Validate(Valid with { RemainingUses = 0 }, PlugUsageMode.SingleUse));
}
