using SciFiLarpNetwork.Backend.Application.Conditions;

namespace SciFiLarpNetwork.Backend.Tests.Application.Conditions;

public sealed class ConditionDefinitionValidatorTests
{
    public static TheoryData<ConditionDefinition, ConditionOutcome> InvalidDefinitions => new()
    {
        { new ConditionDefinition(" ", "Weakness"), ConditionOutcome.InvalidName },
        { new ConditionDefinition(new string('n', 65), "Weakness"), ConditionOutcome.InvalidName },
        { new ConditionDefinition("Fever\u0007", "Weakness"), ConditionOutcome.InvalidName },
        { new ConditionDefinition("Fever", " "), ConditionOutcome.InvalidDescription },
        { new ConditionDefinition("Fever", "a\0b"), ConditionOutcome.InvalidDescription },
        { new ConditionDefinition("Fever", new string('d', 2001)), ConditionOutcome.InvalidDescription },
        { new ConditionDefinition("Fever", "Weakness") { SampleCodes = ["XK42", "X"] }, ConditionOutcome.InvalidSampleCode },
        { new ConditionDefinition(" ", " "), ConditionOutcome.InvalidName }
    };

    [Theory]
    [MemberData(nameof(InvalidDefinitions))]
    public void InvalidDefinitionIsRejectedWithItsFirstFailedCheck(ConditionDefinition definition, ConditionOutcome expected) =>
        Assert.Equal(expected, ConditionDefinitionValidator.Validate(definition));

    [Fact]
    public void NamedConditionWithMultiLineDescriptionIsValid() =>
        Assert.Equal(ConditionOutcome.Succeeded,
            ConditionDefinitionValidator.Validate(new ConditionDefinition("Fever", "Weakness:\r\n\tno running")));
}
