using SciFiLarpNetwork.Management.ViewModels.Players;

namespace SciFiLarpNetwork.Management.Tests.ViewModels.Players;

public sealed class InboxNameSuggestionsTests
{
    [Theory]
    [InlineData("Vex Tarn", "vex-tarn")]
    [InlineData("  Zoë   Núñez ", "zoe-nunez")]
    [InlineData("R2-D2!", "r2-d2")]
    [InlineData("dr.kel_ra", "dr.kel_ra")]
    [InlineData("Jean - Luc", "jean-luc")]
    [InlineData("Jean- Luc", "jean-luc")]
    [InlineData("A very long character name that goes on", "a-very-long-character-name-that-")]
    public void SuggestionIsMadeFromTheCharacterName(string characterName, string expected) =>
        Assert.Equal(expected, InboxNameSuggestions.FromCharacterName(characterName));
}
