using SciFiLarpNetwork.Backend.Api;
using SciFiLarpNetwork.Backend.Api.HackingPlugs;
using SciFiLarpNetwork.Backend.Application.HackingPlugs.PlugCards;

namespace SciFiLarpNetwork.Backend.Tests.Host;

public sealed class HackingPlugCardErrorsTests
{
    [Theory]
    [InlineData(PlugCardOutcome.NoPlugsSelected, 400, "errors.noPlugsSelected")]
    [InlineData(PlugCardOutcome.TooManyPlugs, 400, "errors.tooManyPlugs")]
    [InlineData(PlugCardOutcome.UnknownPlugs, 404, "errors.notFound")]
    [InlineData(PlugCardOutcome.ConcurrentChange, 409, "errors.concurrentChange")]
    [InlineData(PlugCardOutcome.NotSaved, 503, "errors.plugCardsNotSaved")]
    public void OutcomeHasItsStableCode(PlugCardOutcome outcome, int statusCode, string code)
    {
        var exception = Assert.Throws<ApiException>(() => HackingPlugCardErrors.Unwrap(new PlugCardPrintResult(outcome, null)));

        Assert.Equal((statusCode, code), (exception.StatusCode, exception.Code));
    }

    [Fact]
    public void PrintedCardsAreReturned()
    {
        byte[] pdf = [1, 2, 3];

        Assert.Same(pdf, HackingPlugCardErrors.Unwrap(new PlugCardPrintResult(PlugCardOutcome.Succeeded, pdf)));
    }
}
