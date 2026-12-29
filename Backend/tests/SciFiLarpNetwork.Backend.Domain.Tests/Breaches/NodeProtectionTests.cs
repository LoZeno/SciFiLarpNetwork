using SciFiLarpNetwork.Backend.Domain.Breaches;

namespace SciFiLarpNetwork.Backend.Tests.Domain.Breaches;

public sealed class NodeProtectionTests
{
    [Theory]
    [InlineData(-1, false)]
    [InlineData(0, true)]
    [InlineData(1, true)]
    public void LevelIsAWholeNumberOfZeroOrMore(int level, bool expected) =>
        Assert.Equal(expected, NodeProtection.IsValidLevel(level));
}
