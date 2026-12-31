using SciFiLarpNetwork.Backend.Domain.News;

namespace SciFiLarpNetwork.Backend.Tests.Domain.News;

public sealed class FakeNewsRulesTests
{
    [Theory]
    [InlineData(null, 9, false)]
    [InlineData(4, 3, false)]
    [InlineData(3, 3, true)]
    [InlineData(3, 4, true)]
    public void ProofNeedsAPlantedStoryAndTheLevelOfItsHacker(int? plantedAtLevel, int cybersecurityLevel, bool expected) =>
        Assert.Equal(expected, FakeNewsRules.IsProvenFake(plantedAtLevel, cybersecurityLevel));

    [Fact]
    public void EachCharacterHasTheirOwnChecksOfAStory()
    {
        var storyId = Guid.NewGuid();

        Assert.NotEqual(FakeNewsRules.ChecksId(Guid.NewGuid(), storyId), FakeNewsRules.ChecksId(Guid.NewGuid(), storyId));
    }
}
