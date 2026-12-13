namespace SciFiLarpNetwork.Backend.Tests.Integration.TestDoubles;

public sealed class AdjustableTimeProviderTests
{
    [Fact]
    public async Task RaceStartsCommandsThatReadTheClockBeforeTheirFirstAwait()
    {
        var clock = new AdjustableTimeProvider();

        var reads = await clock.RaceAsync(() => ReadAtOnce(clock), () => ReadAtOnce(clock));

        Assert.Equal(2, reads.Length);
    }

    private static Task<DateTimeOffset> ReadAtOnce(TimeProvider clock) => Task.FromResult(clock.GetUtcNow());
}
