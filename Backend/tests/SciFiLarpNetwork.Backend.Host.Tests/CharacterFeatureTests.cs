using SciFiLarpNetwork.Backend.Api.CharacterFeatures;
using SciFiLarpNetwork.Backend.Domain.Skills;

namespace SciFiLarpNetwork.Backend.Tests.Host;

public sealed class CharacterFeatureTests
{
    [Fact]
    public void FeatureCanNeedAnAccessFlag()
    {
        var feature = new CharacterFeature("urn:sample", "/api/v1/sample", "sample.title", GameFlag.AccessHacking);

        Assert.Equal(GameFlag.AccessHacking, feature.RequiredFlag);
    }

    [Fact]
    public void FeatureCannotNeedAnImprovementFlag()
    {
        Assert.Throws<ArgumentException>(() =>
            new CharacterFeature("urn:sample", "/api/v1/sample", "sample.title", GameFlag.ImprovesHacking));
    }

    [Theory]
    [InlineData(true, true)]
    [InlineData(false, false)]
    public void FeatureThatNeedsAnInboxOpensOnlyWithOne(bool hasOpenInbox, bool isOpen)
    {
        var feature = new CharacterFeature("urn:sample", "/api/v1/sample", "sample.title", RequiresInbox: true);

        Assert.Equal(isOpen, feature.IsOpenTo(new HashSet<GameFlag>(), hasOpenInbox));
    }

    [Fact]
    public void ActionCannotNeedAnImprovementFlag()
    {
        Assert.Throws<ArgumentException>(() => new RequireGameFlagAttribute(GameFlag.ImprovesHacking));
    }
}
