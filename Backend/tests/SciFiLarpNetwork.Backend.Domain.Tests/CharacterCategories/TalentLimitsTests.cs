using SciFiLarpNetwork.Backend.Domain.CharacterCategories;

namespace SciFiLarpNetwork.Backend.Tests.Domain.CharacterCategories;

public sealed class TalentLimitsTests
{
    [Theory]
    [InlineData(null, true)]
    [InlineData(0, true)]
    [InlineData(99, true)]
    [InlineData(-1, false)]
    [InlineData(100, false)]
    public void TalentLimitIsBlankOrFrom0To99(int? talentLimit, bool expected)
    {
        var valid = TalentLimits.IsValid(talentLimit);

        Assert.Equal(expected, valid);
    }
}
