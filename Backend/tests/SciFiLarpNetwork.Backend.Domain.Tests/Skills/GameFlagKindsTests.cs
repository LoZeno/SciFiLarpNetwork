using SciFiLarpNetwork.Backend.Domain.Skills;

namespace SciFiLarpNetwork.Backend.Tests.Domain.Skills;

public sealed class GameFlagKindsTests
{
    public static TheoryData<GameFlag> EveryFlag => [.. Enum.GetValues<GameFlag>()];

    [Theory]
    [MemberData(nameof(EveryFlag))]
    public void FlagIsAnImprovementExactlyWhenItsNameSaysSo(GameFlag flag)
    {
        Assert.Equal(flag.ToString().StartsWith("Improves", StringComparison.Ordinal), flag.IsImprovement);
    }
}
