using SciFiLarpNetwork.Backend.Domain.CharacterCategories;

namespace SciFiLarpNetwork.Backend.Tests.Domain.CharacterCategories;

public sealed class BaselineSkillTests
{
    private static readonly Guid First = Guid.Parse("00000000-0000-0000-0000-000000000001");
    private static readonly Guid Second = Guid.Parse("00000000-0000-0000-0000-000000000002");

    [Theory]
    [InlineData(1, true)]
    [InlineData(99, true)]
    [InlineData(0, false)]
    [InlineData(100, false)]
    public void ACountIsFrom1To99(int count, bool expected)
    {
        var valid = BaselineSkill.AreValid([new BaselineSkill(First, 1), new BaselineSkill(Second, count)]);

        Assert.Equal(expected, valid);
    }

    [Fact]
    public void ASkillAppearsOnce()
    {
        var valid = BaselineSkill.AreValid([new BaselineSkill(First, 1), new BaselineSkill(First, 2)]);

        Assert.False(valid);
    }

    [Fact]
    public void NoBaselineSkillsAreValid()
    {
        Assert.True(BaselineSkill.AreValid([]));
    }
}
