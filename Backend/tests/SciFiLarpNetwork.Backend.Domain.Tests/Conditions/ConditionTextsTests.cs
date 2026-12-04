using SciFiLarpNetwork.Backend.Domain.Conditions;

namespace SciFiLarpNetwork.Backend.Tests.Domain.Conditions;

public sealed class ConditionTextsTests
{
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData(" \r\n\t ")]
    public void MissingOrBlankDescriptionIsInvalid(string? description) =>
        Assert.False(ConditionTexts.IsValidDescription(description));

    [Fact]
    public void MultiLineDescriptionIsValid() =>
        Assert.True(ConditionTexts.IsValidDescription("Fever:\r\n\tthe character feels weak"));

    [Fact]
    public void DescriptionOf2000CharactersAfterTrimmingIsValid() =>
        Assert.True(ConditionTexts.IsValidDescription($"  {new string('d', 2000)}  "));

    [Fact]
    public void DescriptionLongerThan2000CharactersIsInvalid() =>
        Assert.False(ConditionTexts.IsValidDescription(new string('d', 2001)));

    [Fact]
    public void DescriptionWithANullCharacterIsInvalid() =>
        Assert.False(ConditionTexts.IsValidDescription("a\0b"));
}
