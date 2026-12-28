using SciFiLarpNetwork.Backend.Api.Skills;
using SciFiLarpNetwork.Backend.Application.HackingPlugs.PlugCards;

namespace SciFiLarpNetwork.Backend.Api.HackingPlugs;

/// <summary>Maps plug-card printing outcomes to stable Siren error codes. Each code is also its localization key.</summary>
public static class HackingPlugCardErrors
{
    public const string NoPlugsSelected = "errors.noPlugsSelected";
    public const string TooManyPlugs = "errors.tooManyPlugs";
    public const string PlugCardsNotSaved = "errors.plugCardsNotSaved";

    public static byte[] Unwrap(PlugCardPrintResult result) =>
        result.Outcome switch
        {
            PlugCardOutcome.Succeeded when result.Pdf is { } pdf => pdf,
            PlugCardOutcome.NoPlugsSelected => throw Create(StatusCodes.Status400BadRequest, NoPlugsSelected),
            PlugCardOutcome.TooManyPlugs => throw Create(StatusCodes.Status400BadRequest, TooManyPlugs),
            PlugCardOutcome.UnknownPlugs => throw Create(StatusCodes.Status404NotFound, ApiErrorCodes.NotFound),
            PlugCardOutcome.ConcurrentChange => throw Create(StatusCodes.Status409Conflict, CatalogErrors.ConcurrentChange),
            PlugCardOutcome.NotSaved => throw Create(StatusCodes.Status503ServiceUnavailable, PlugCardsNotSaved),
            _ => throw new ArgumentOutOfRangeException(nameof(result), result.Outcome, "Unknown plug-card outcome.")
        };

    private static ApiException Create(int statusCode, string code) => new(statusCode, code, code);
}
