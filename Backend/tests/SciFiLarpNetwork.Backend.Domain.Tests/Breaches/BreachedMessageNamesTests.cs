using SciFiLarpNetwork.Backend.Domain.Breaches;

namespace SciFiLarpNetwork.Backend.Tests.Domain.Breaches;

/// <summary>What the hacking log calls a message that a hacker opened or copied (WEBFORM-12).</summary>
public sealed class BreachedMessageNamesTests
{
    private static readonly DateTimeOffset SentAt = new(2026, 12, 31, 9, 5, 59, TimeSpan.FromHours(1));

    [Theory]
    [InlineData(true, "← #kael@enemy · 2026-12-31 09:05")]
    [InlineData(false, "→ #kael@enemy · 2026-12-31 09:05")]
    public void ArrowTellsReceivedFromSent(bool isReceived, string expected) =>
        Assert.Equal(expected, BreachedMessageNames.Format(isReceived, ["#kael@enemy"], SentAt));

    [Theory]
    [InlineData(2, "→ #1@enemy, #2@enemy · 2026-12-31 09:05")]
    [InlineData(3, "→ #1@enemy, #2@enemy, #3@enemy · 2026-12-31 09:05")]
    [InlineData(4, "→ #1@enemy, #2@enemy, #3@enemy +1 · 2026-12-31 09:05")]
    [InlineData(5, "→ #1@enemy, #2@enemy, #3@enemy +2 · 2026-12-31 09:05")]
    public void ThreeRecipientsAreNamedAndTheOthersCounted(int count, string expected) =>
        Assert.Equal(expected, BreachedMessageNames.Format(isReceived: false,
            [.. Enumerable.Range(1, count).Select(number => $"#{number}@enemy")], SentAt));
}
