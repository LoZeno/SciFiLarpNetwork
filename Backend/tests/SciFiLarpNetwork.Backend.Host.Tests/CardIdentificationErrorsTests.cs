using SciFiLarpNetwork.Backend.Api.CardIdentifications;
using SciFiLarpNetwork.Backend.Application.CardIdentifications;

namespace SciFiLarpNetwork.Backend.Tests.Host;

public sealed class CardIdentificationErrorsTests
{
    [Theory]
    [InlineData(CardIdentificationOutcome.InvalidRequestId, 400, "errors.validation")]
    [InlineData(CardIdentificationOutcome.RequestIdInUse, 409, "errors.requestIdInUse")]
    [InlineData(CardIdentificationOutcome.CodeNotRecognized, 404, "errors.codeNotRecognized")]
    [InlineData(CardIdentificationOutcome.WrongCardKind, 409, "errors.notAnItem")]
    [InlineData(CardIdentificationOutcome.NotIdentifiable, 403, "errors.substanceNotIdentifiable")]
    [InlineData(CardIdentificationOutcome.Stopped, 410, "errors.identificationStopped")]
    [InlineData(CardIdentificationOutcome.TooManyStarts, 429, "errors.tooManyIdentifications")]
    [InlineData(CardIdentificationOutcome.ConcurrentChange, 409, "errors.concurrentChange")]
    public void OutcomeHasItsStableCode(CardIdentificationOutcome outcome, int statusCode, string code)
    {
        var exception = CardIdentificationErrors.ToApiException(outcome, CardIdentificationErrors.NotAnItem);

        Assert.Equal(new { StatusCode = statusCode, Code = code }, new { exception.StatusCode, exception.Code });
    }

    [Fact]
    public void SuccessIsNotAnError() =>
        Assert.Throws<ArgumentOutOfRangeException>(() => CardIdentificationErrors.ToApiException(
            CardIdentificationOutcome.Succeeded, CardIdentificationErrors.NotAnItem));
}
