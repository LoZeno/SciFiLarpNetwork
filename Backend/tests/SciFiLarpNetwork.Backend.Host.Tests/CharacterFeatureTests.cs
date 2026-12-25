using SciFiLarpNetwork.Backend.Api.CharacterFeatures;
using SciFiLarpNetwork.Backend.Domain.Skills;

namespace SciFiLarpNetwork.Backend.Tests.Host;

public sealed class CharacterFeatureTests
{
    [Fact]
    public void FeatureCanNeedAnAccessFlag()
    {
        var feature = new CharacterFeature("urn:sample", "/api/v1/sample", "sample.title", [GameFlag.AccessHacking]);

        Assert.Equal([GameFlag.AccessHacking], feature.RequiredFlags);
    }

    [Theory]
    [InlineData(GameFlag.AccessHacking, true)]
    [InlineData(GameFlag.AccessCybersecurity, true)]
    [InlineData(GameFlag.GivesMedicalAnalysis, false)]
    public void FeatureWithSeveralFlagsOpensWithAnyOfThem(GameFlag owned, bool isOpen)
    {
        var feature = new CharacterFeature("urn:sample", "/api/v1/sample", "sample.title",
            [GameFlag.AccessHacking, GameFlag.AccessCybersecurity]);

        Assert.Equal(isOpen, feature.IsOpenTo(new HashSet<GameFlag> { owned }, hasOpenInbox: false));
    }

    [Fact]
    public void FeatureCannotNeedAnImprovementFlag()
    {
        Assert.Throws<ArgumentException>(() =>
            new CharacterFeature("urn:sample", "/api/v1/sample", "sample.title",
                [GameFlag.AccessHacking, GameFlag.ImprovesHacking]));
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

    [Fact]
    public void ActionCannotTakeAnImprovementFlagAsAnAlternative()
    {
        Assert.Throws<ArgumentException>(() =>
            new RequireGameFlagAttribute(GameFlag.AccessHacking, GameFlag.ImprovesHacking));
    }
}
