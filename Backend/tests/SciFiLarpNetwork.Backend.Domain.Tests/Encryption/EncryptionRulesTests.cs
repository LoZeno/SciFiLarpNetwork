using SciFiLarpNetwork.Backend.Domain.Encryption;
using SciFiLarpNetwork.Backend.Domain.GameSettings;

namespace SciFiLarpNetwork.Backend.Tests.Domain.Encryption;

public sealed class EncryptionRulesTests
{
    [Theory]
    [InlineData(3, 30, 1860)]
    [InlineData(3, 120, 2040)]
    [InlineData(20, 120, 3400)]
    [InlineData(1, 120, 2040)]
    public void OpenedRequestLastsHalfAnHourAndASlowGame(int keystrokeCap, long gameSeconds, int seconds) =>
        Assert.Equal(TimeSpan.FromSeconds(seconds), EncryptionRules.OpenedRequestLifetime(
            HackingSettings.Default with { MaxKeystrokesPerSecond = keystrokeCap }, gameSeconds));
}
