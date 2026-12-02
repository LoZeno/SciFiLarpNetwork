using SciFiLarpNetwork.Backend.Domain.Media;

namespace SciFiLarpNetwork.Backend.Tests.Domain.Media;

public sealed class MediaTextsTests
{
    [Theory]
    [InlineData("Harbour at dawn", true)]
    [InlineData(" ", false)]
    [InlineData(null, false)]
    [InlineData("Harbour\tat dawn", false)]
    public void NameRules(string? name, bool expected) =>
        Assert.Equal(expected, MediaTexts.IsValidName(name));

    [Theory]
    [InlineData(128, true)]
    [InlineData(129, false)]
    public void NameLengthLimit(int length, bool expected) =>
        Assert.Equal(expected, MediaTexts.IsValidName(new string('n', length)));
}
