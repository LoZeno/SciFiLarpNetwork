using SciFiLarpNetwork.Backend.Api.Skills;
using SciFiLarpNetwork.Backend.Application.GameSettings;

namespace SciFiLarpNetwork.Backend.Api.GameSettings;

/// <summary>Maps game settings outcomes to stable Siren error codes. Each code is also its localization key.</summary>
public static class GameSettingsErrors
{
    public const string InvalidWaitTime = "errors.invalidWaitTime";
    public const string InvalidHackingSetting = "errors.invalidHackingSetting";
    public const string NoRequiredHits = "errors.noRequiredHits";
    public const string HackingTimeTooShort = "errors.hackingTimeTooShort";
    public const string GameSettingsNotSaved = "errors.gameSettingsNotSaved";

    public static ApiException ToApiException(GameSettingsOutcome outcome) =>
        outcome switch
        {
            GameSettingsOutcome.InvalidWaitTime => Create(StatusCodes.Status400BadRequest, InvalidWaitTime),
            GameSettingsOutcome.InvalidHackingSetting => Create(StatusCodes.Status400BadRequest, InvalidHackingSetting),
            GameSettingsOutcome.NoRequiredHits => Create(StatusCodes.Status400BadRequest, NoRequiredHits),
            GameSettingsOutcome.HackingTimeTooShort => Create(StatusCodes.Status400BadRequest, HackingTimeTooShort),
            GameSettingsOutcome.StaleVersion => Create(StatusCodes.Status409Conflict, CatalogErrors.StaleVersion),
            GameSettingsOutcome.PersistenceFailed => Create(StatusCodes.Status503ServiceUnavailable, GameSettingsNotSaved),
            _ => throw new ArgumentOutOfRangeException(nameof(outcome), outcome, "A successful outcome is not an error.")
        };

    public static GameSettingsSection<TValues> Unwrap<TValues>(GameSettingsResult<TValues> result) =>
        result.Outcome == GameSettingsOutcome.Succeeded && result.Value is { } value
            ? value
            : throw ToApiException(result.Outcome);

    private static ApiException Create(int statusCode, string code) => new(statusCode, code, code);
}
