using SciFiLarpNetwork.Backend.Api.ScannedCards;
using SciFiLarpNetwork.Backend.Application.Substances;

namespace SciFiLarpNetwork.Backend.Api.SubstanceIdentification;

/// <summary>Maps the outcomes of identifying a substance to stable Siren error codes, which are also localization keys.</summary>
public static class SubstanceIdentificationErrors
{
    public const string NotASubstance = "errors.notASubstance";
    public const string SubstanceNotIdentifiable = "errors.substanceNotIdentifiable";

    public static ApiException ToApiException(SubstanceIdentificationOutcome outcome) =>
        outcome switch
        {
            SubstanceIdentificationOutcome.CodeNotRecognized => ScannedCardErrors.NotRecognized(),
            SubstanceIdentificationOutcome.NotASubstance =>
                new ApiException(StatusCodes.Status409Conflict, NotASubstance, NotASubstance),
            SubstanceIdentificationOutcome.NotIdentifiable =>
                new ApiException(StatusCodes.Status403Forbidden, SubstanceNotIdentifiable, SubstanceNotIdentifiable),
            _ => throw new ArgumentOutOfRangeException(nameof(outcome), outcome, "A successful outcome is not an error.")
        };
}
