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

    [Fact]
    public void ActionCannotNeedAnImprovementFlag()
    {
        Assert.Throws<ArgumentException>(() => new RequireGameFlagAttribute(GameFlag.ImprovesHacking));
    }
}
