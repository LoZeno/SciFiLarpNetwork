using SciFiLarpNetwork.Backend.Api.CharacterCards;
using SciFiLarpNetwork.Backend.Api.LarpEvents;
using SciFiLarpNetwork.Backend.Api.Skills;
using SciFiLarpNetwork.Backend.Application.AccessCards;

namespace SciFiLarpNetwork.Backend.Api.AccessCards;

/// <summary>Maps access-card printing outcomes to stable Siren error codes. Each code is also its localization key.</summary>
public static class AccessCardErrors
{
    public const string AccessCardsNotSaved = "errors.accessCardsNotSaved";

    public static byte[] Unwrap(AccessCardPrintResult result) =>
        result.Outcome switch
        {
            AccessCardOutcome.Succeeded when result.Pdf is { } pdf => pdf,
            AccessCardOutcome.EventNotFound => throw Create(StatusCodes.Status404NotFound, ApiErrorCodes.NotFound),
            AccessCardOutcome.NoCharactersSelected =>
                throw Create(StatusCodes.Status400BadRequest, CharacterCardErrors.NoCharactersSelected),
            AccessCardOutcome.TooManyCharacters =>
                throw Create(StatusCodes.Status400BadRequest, CharacterCardErrors.TooManyCharacters),
            AccessCardOutcome.UnknownCharacters => throw new ApiException(
                StatusCodes.Status400BadRequest,
                CharacterCardErrors.UnknownCharacters,
                CharacterCardErrors.UnknownCharacters,
                new Dictionary<string, IReadOnlyList<string>>
                {
                    [CharacterCardErrors.CharacterIdsErrorKey] = result.UnknownCharacterIds.Select(id => id.ToString("D")).ToArray()
                }),
            AccessCardOutcome.NotRegistered => throw Create(StatusCodes.Status409Conflict, LarpEventErrors.NotRegistered),
            AccessCardOutcome.ConcurrentChange => throw Create(StatusCodes.Status409Conflict, CatalogErrors.ConcurrentChange),
            AccessCardOutcome.NotSaved => throw Create(StatusCodes.Status503ServiceUnavailable, AccessCardsNotSaved),
            _ => throw new ArgumentOutOfRangeException(nameof(result), result.Outcome, "Unknown access-card outcome.")
        };

    private static ApiException Create(int statusCode, string code) => new(statusCode, code, code);
}
