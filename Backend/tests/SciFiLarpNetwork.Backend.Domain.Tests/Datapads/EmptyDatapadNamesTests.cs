using SciFiLarpNetwork.Backend.Domain.Datapads;

namespace SciFiLarpNetwork.Backend.Tests.Domain.Datapads;

public sealed class EmptyDatapadNamesTests
{
    [Fact]
    public void NameIsTheItemWithANumber()
    {
        Assert.Equal("Empty datapad 3", EmptyDatapadNames.Numbered("Empty datapad", 3));
    }

    [Theory]
    [InlineData(1)]
    [InlineData(12345)]
    public void LongItemNameIsShortenedToFitTheNumber(int number)
    {
        var name = EmptyDatapadNames.Numbered(new string('a', 64), number);

        Assert.Equal((64, true), (name.Length, name.EndsWith($"a {number}", StringComparison.Ordinal)));
    }

    [Fact]
    public void ShorteningAtASpaceLeavesOneSpaceBeforeTheNumber()
    {
        var itemName = new string('a', 61) + " bc";

        Assert.Equal(new string('a', 61) + " 1", EmptyDatapadNames.Numbered(itemName, 1));
    }

    [Fact]
    public void ShorteningNeverSplitsASurrogatePair()
    {
        var itemName = new string('a', 61) + "🛸" + "b";

        Assert.Equal(new string('a', 61) + " 1", EmptyDatapadNames.Numbered(itemName, 1));
    }
}
