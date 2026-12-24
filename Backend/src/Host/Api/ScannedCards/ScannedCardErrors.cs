namespace SciFiLarpNetwork.Backend.Api.ScannedCards;

/// <summary>Stable Siren error codes shared by the screens that read cards. Each code is also its localization key.</summary>
public static class ScannedCardErrors
{
    public const string CodeNotRecognized = "errors.codeNotRecognized";

    public static ApiException NotRecognized() =>
        new(StatusCodes.Status404NotFound, CodeNotRecognized, CodeNotRecognized);
}
