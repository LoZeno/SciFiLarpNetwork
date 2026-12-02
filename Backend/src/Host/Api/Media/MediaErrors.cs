using SciFiLarpNetwork.Backend.Api.Skills;
using SciFiLarpNetwork.Backend.Application.Media;

namespace SciFiLarpNetwork.Backend.Api.Media;

/// <summary>Maps media library outcomes to stable Siren error codes. Each code is also its localization key.</summary>
public static class MediaErrors
{
    public const string InvalidMediaName = "errors.invalidMediaName";
    public const string InvalidMediaOrigin = "errors.invalidMediaOrigin";
    public const string InvalidMediaFile = "errors.invalidMediaFile";
    public const string MediaTooLarge = "errors.mediaTooLarge";
    public const string MediaDimensionsTooLarge = "errors.mediaDimensionsTooLarge";
    public const string MediaInUse = "errors.mediaInUse";

    public static ApiException ToApiException(MediaOutcome outcome) =>
        outcome switch
        {
            MediaOutcome.NotFound => Create(StatusCodes.Status404NotFound, ApiErrorCodes.NotFound),
            MediaOutcome.InvalidName => Create(StatusCodes.Status400BadRequest, InvalidMediaName),
            MediaOutcome.InvalidOrigin => Create(StatusCodes.Status400BadRequest, InvalidMediaOrigin),
            MediaOutcome.InvalidFile => Create(StatusCodes.Status400BadRequest, InvalidMediaFile),
            MediaOutcome.TooLarge => Create(StatusCodes.Status400BadRequest, MediaTooLarge),
            MediaOutcome.DimensionsTooLarge => Create(StatusCodes.Status400BadRequest, MediaDimensionsTooLarge),
            MediaOutcome.InUse => Create(StatusCodes.Status409Conflict, MediaInUse),
            MediaOutcome.ConcurrentChange => Create(StatusCodes.Status409Conflict, CatalogErrors.ConcurrentChange),
            _ => throw new ArgumentOutOfRangeException(nameof(outcome), outcome, "A successful outcome is not an error.")
        };

    public static T Unwrap<T>(MediaResult<T> result)
        where T : class =>
        result.Outcome == MediaOutcome.Succeeded && result.Value is { } value
            ? value
            : throw ToApiException(result.Outcome);

    private static ApiException Create(int statusCode, string code) => new(statusCode, code, code);
}
