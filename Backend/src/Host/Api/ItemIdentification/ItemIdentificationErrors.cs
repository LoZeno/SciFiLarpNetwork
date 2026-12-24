using SciFiLarpNetwork.Backend.Api.ScannedCards;
using SciFiLarpNetwork.Backend.Application.Items;

namespace SciFiLarpNetwork.Backend.Api.ItemIdentification;

/// <summary>Maps the outcomes of identifying an item to stable Siren error codes, which are also localization keys.</summary>
public static class ItemIdentificationErrors
{
    public const string NotAnItem = "errors.notAnItem";

    public static ApiException ToApiException(ItemIdentificationOutcome outcome) =>
        outcome switch
        {
            ItemIdentificationOutcome.CodeNotRecognized => ScannedCardErrors.NotRecognized(),
            ItemIdentificationOutcome.NotAnItem => new ApiException(StatusCodes.Status409Conflict, NotAnItem, NotAnItem),
            _ => throw new ArgumentOutOfRangeException(nameof(outcome), outcome, "A successful outcome is not an error.")
        };
}
