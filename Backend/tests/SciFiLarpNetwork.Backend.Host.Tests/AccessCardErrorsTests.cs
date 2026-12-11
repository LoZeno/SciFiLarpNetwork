using SciFiLarpNetwork.Backend.Api;
using SciFiLarpNetwork.Backend.Api.AccessCards;
using SciFiLarpNetwork.Backend.Application.AccessCards;

namespace SciFiLarpNetwork.Backend.Tests.Host;

public sealed class AccessCardErrorsTests
{
    [Theory]
    [InlineData(AccessCardOutcome.EventNotFound, 404, "errors.notFound")]
    [InlineData(AccessCardOutcome.NoCharactersSelected, 400, "errors.noCharactersSelected")]
    [InlineData(AccessCardOutcome.TooManyCharacters, 400, "errors.tooManyCharacters")]
    [InlineData(AccessCardOutcome.UnknownCharacters, 400, "errors.unknownCharacters")]
    [InlineData(AccessCardOutcome.NotRegistered, 409, "errors.notRegistered")]
    [InlineData(AccessCardOutcome.ConcurrentChange, 409, "errors.concurrentChange")]
    [InlineData(AccessCardOutcome.NotSaved, 503, "errors.accessCardsNotSaved")]
    public void OutcomeHasItsStableCode(AccessCardOutcome outcome, int statusCode, string code)
    {
        var exception = Assert.Throws<ApiException>(() => AccessCardErrors.Unwrap(AccessCardPrintResult.Failure(outcome)));

        Assert.Equal(new { StatusCode = statusCode, Code = code }, new { exception.StatusCode, exception.Code });
    }

    [Fact]
    public void UnknownCharactersCarryTheirIdentifiers()
    {
        var unknown = Guid.NewGuid();

        var exception = Assert.Throws<ApiException>(() =>
            AccessCardErrors.Unwrap(new AccessCardPrintResult(AccessCardOutcome.UnknownCharacters, null, [unknown])));

        Assert.Equal([unknown.ToString("D")], exception.Errors!["characterIds"]);
    }

    [Fact]
    public void SuccessGivesThePdf()
    {
        byte[] pdf = [1, 2, 3];

        Assert.Equal(pdf, AccessCardErrors.Unwrap(AccessCardPrintResult.Success(pdf)));
    }
}
