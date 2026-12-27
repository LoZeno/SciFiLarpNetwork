using SciFiLarpNetwork.Backend.Api.Contacts;
using SciFiLarpNetwork.Backend.Api.ScannedCards;
using SciFiLarpNetwork.Backend.Api.Skills;
using SciFiLarpNetwork.Backend.Application.CardIdentifications;

namespace SciFiLarpNetwork.Backend.Api.CardIdentifications;

/// <summary>Maps the outcomes of identifying a card to stable Siren error codes, which are also localization keys.</summary>
public static class CardIdentificationErrors
{
    public const string NotAnItem = "errors.notAnItem";
    public const string NotASubstance = "errors.notASubstance";
    public const string SubstanceNotIdentifiable = "errors.substanceNotIdentifiable";
    public const string IdentificationStopped = "errors.identificationStopped";
    public const string TooManyIdentifications = "errors.tooManyIdentifications";

    /// <param name="wrongKindCode">The code for a card of another kind than the screen identifies.</param>
    public static ApiException ToApiException(CardIdentificationOutcome outcome, string wrongKindCode) =>
        outcome switch
        {
            CardIdentificationOutcome.InvalidRequestId => Create(StatusCodes.Status400BadRequest, ApiErrorCodes.Validation),
            CardIdentificationOutcome.RequestIdInUse => Create(StatusCodes.Status409Conflict, ContactErrors.RequestIdInUse),
            CardIdentificationOutcome.CodeNotRecognized => ScannedCardErrors.NotRecognized(),
            CardIdentificationOutcome.WrongCardKind => Create(StatusCodes.Status409Conflict, wrongKindCode),
            CardIdentificationOutcome.NotIdentifiable =>
                Create(StatusCodes.Status403Forbidden, SubstanceNotIdentifiable),
            CardIdentificationOutcome.Stopped => Create(StatusCodes.Status410Gone, IdentificationStopped),
            CardIdentificationOutcome.TooManyStarts =>
                Create(StatusCodes.Status429TooManyRequests, TooManyIdentifications),
            CardIdentificationOutcome.ConcurrentChange =>
                Create(StatusCodes.Status409Conflict, CatalogErrors.ConcurrentChange),
            _ => throw new ArgumentOutOfRangeException(nameof(outcome), outcome, "A successful outcome is not an error.")
        };

    private static ApiException Create(int statusCode, string code) => new(statusCode, code, code);
}
