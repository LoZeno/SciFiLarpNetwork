using SciFiLarpNetwork.Backend.Domain.Encryption;
using SciFiLarpNetwork.Backend.Domain.GameSettings;

namespace SciFiLarpNetwork.Backend.Tests.Domain.Encryption;

public sealed class EncryptionRulesTests
{
    [Theory]
    [InlineData(3, 1, 360)]
    [InlineData(3, 4, 540)]
    [InlineData(20, 4, 1900)]
    [InlineData(1, 4, 540)]
    public void OpenedRequestLastsFiveMinutesAndASlowGame(int keystrokeCap, int helperLevel, int seconds) =>
        Assert.Equal(TimeSpan.FromSeconds(seconds), EncryptionRules.OpenedRequestLifetime(
            HackingSettings.Default with { MaxKeystrokesPerSecond = keystrokeCap }, helperLevel));
}
