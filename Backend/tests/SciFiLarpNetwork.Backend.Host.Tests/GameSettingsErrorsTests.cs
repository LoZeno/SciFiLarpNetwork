using SciFiLarpNetwork.Backend.Api.GameSettings;
using SciFiLarpNetwork.Backend.Application.GameSettings;

namespace SciFiLarpNetwork.Backend.Tests.Host;

public sealed class GameSettingsErrorsTests
{
    [Theory]
    [InlineData(GameSettingsOutcome.InvalidWaitTime, 400, "errors.invalidWaitTime")]
    [InlineData(GameSettingsOutcome.StaleVersion, 409, "errors.staleVersion")]
    [InlineData(GameSettingsOutcome.PersistenceFailed, 503, "errors.gameSettingsNotSaved")]
    public void OutcomeHasItsStableCode(GameSettingsOutcome outcome, int statusCode, string code)
    {
        var exception = GameSettingsErrors.ToApiException(outcome);

        Assert.Equal(new { StatusCode = statusCode, Code = code }, new { exception.StatusCode, exception.Code });
    }

    [Fact]
    public void SuccessIsNotAnError() =>
        Assert.Throws<ArgumentOutOfRangeException>(() => GameSettingsErrors.ToApiException(GameSettingsOutcome.Succeeded));
}
