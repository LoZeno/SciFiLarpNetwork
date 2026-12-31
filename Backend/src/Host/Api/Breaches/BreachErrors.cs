using SciFiLarpNetwork.Backend.Api.Contacts;
using SciFiLarpNetwork.Backend.Api.News;
using SciFiLarpNetwork.Backend.Api.Skills;
using SciFiLarpNetwork.Backend.Application.Breaches;

namespace SciFiLarpNetwork.Backend.Api.Breaches;

/// <summary>The stable Siren error codes of a hacking session. Each code is also its localization key.</summary>
public static class BreachErrors
{
    public const string BreachEnded = "errors.breachEnded";
    public const string NetworkNotBreached = "errors.networkNotBreached";
    public const string NodeProtected = "errors.nodeProtected";
    public const string NodeNotOpen = "errors.nodeNotOpen";
    public const string FileGone = "errors.breachFileGone";
    public const string FileLocked = "errors.breachFileLocked";
    public const string MessageGone = "errors.breachMessageGone";
    public const string MessageLocked = "errors.breachMessageLocked";
    public const string StoryGone = "errors.breachStoryGone";
    public const string StoryLocked = "errors.breachStoryLocked";
    public const string PlantingNotAllowed = "errors.plantingNotAllowed";
    public const string PlantingLocked = "errors.plantingLocked";
    public const string PlantedStoryLive = "errors.plantedStoryLive";

    /// <summary>There is no hacking session on the device, or no longer; the hacker must identify again.</summary>
    public static ApiException Ended() => Create(StatusCodes.Status401Unauthorized, BreachEnded);

    public static ApiException NotBreached() => Create(StatusCodes.Status403Forbidden, NetworkNotBreached);

    public static ApiException ToApiException(BreachNodeRefusal refusal) =>
        refusal switch
        {
            BreachNodeRefusal.NotFound => Create(StatusCodes.Status404NotFound, ApiErrorCodes.NotFound),
            BreachNodeRefusal.Protected => Create(StatusCodes.Status403Forbidden, NodeProtected),
            BreachNodeRefusal.NotOpen => Create(StatusCodes.Status403Forbidden, NodeNotOpen),
            BreachNodeRefusal.BreachEnded => Ended(),
            BreachNodeRefusal.FileNotFound => Create(StatusCodes.Status404NotFound, FileGone),
            BreachNodeRefusal.FileLocked => Create(StatusCodes.Status403Forbidden, FileLocked),
            BreachNodeRefusal.MessageNotFound => Create(StatusCodes.Status404NotFound, MessageGone),
            BreachNodeRefusal.MessageLocked => Create(StatusCodes.Status403Forbidden, MessageLocked),
            _ => throw new ArgumentOutOfRangeException(nameof(refusal), refusal, "There is no error for this refusal.")
        };

    public static ApiException ToApiException(BreachStoryOutcome outcome) =>
        outcome switch
        {
            BreachStoryOutcome.BreachEnded => Ended(),
            BreachStoryOutcome.NotFound => Create(StatusCodes.Status404NotFound, StoryGone),
            BreachStoryOutcome.Locked => Create(StatusCodes.Status403Forbidden, StoryLocked),
            BreachStoryOutcome.PlantingNotAllowed => Create(StatusCodes.Status403Forbidden, PlantingNotAllowed),
            BreachStoryOutcome.PlantingLocked => Create(StatusCodes.Status403Forbidden, PlantingLocked),
            BreachStoryOutcome.PlantedStoryLive => Create(StatusCodes.Status409Conflict, PlantedStoryLive),
            BreachStoryOutcome.InvalidByline => Create(StatusCodes.Status400BadRequest, NewsErrors.InvalidByline),
            BreachStoryOutcome.InvalidRequestId => Create(StatusCodes.Status400BadRequest, ApiErrorCodes.Validation),
            BreachStoryOutcome.InvalidTitle => Create(StatusCodes.Status400BadRequest, NewsErrors.InvalidNewsTitle),
            BreachStoryOutcome.InvalidBody => Create(StatusCodes.Status400BadRequest, NewsErrors.InvalidNewsBody),
            BreachStoryOutcome.MediaNotAllowed => Create(StatusCodes.Status400BadRequest, ContactErrors.PlayerMediaNotAllowed),
            BreachStoryOutcome.MissingMediaText => Create(StatusCodes.Status400BadRequest, NewsErrors.MissingMediaText),
            BreachStoryOutcome.InvalidMediaReference =>
                Create(StatusCodes.Status400BadRequest, NewsErrors.InvalidMediaReference),
            BreachStoryOutcome.TooManyMedia => Create(StatusCodes.Status400BadRequest, NewsErrors.TooManyMedia),
            BreachStoryOutcome.UnknownMedia => Create(StatusCodes.Status400BadRequest, NewsErrors.UnknownMedia),
            BreachStoryOutcome.OptionsOnPicture => Create(StatusCodes.Status400BadRequest, NewsErrors.OptionsOnPicture),
            BreachStoryOutcome.ChangedSinceRead =>
                Create(StatusCodes.Status409Conflict, ContactErrors.ChangedOnAnotherDevice),
            BreachStoryOutcome.RequestIdInUse => Create(StatusCodes.Status409Conflict, ContactErrors.RequestIdInUse),
            BreachStoryOutcome.RequestCancelled => Create(StatusCodes.Status409Conflict, ContactErrors.RequestCancelled),
            BreachStoryOutcome.ConcurrentChange => Create(StatusCodes.Status409Conflict, CatalogErrors.ConcurrentChange),
            _ => throw new ArgumentOutOfRangeException(nameof(outcome), outcome, "A successful outcome is not an error.")
        };

    private static ApiException Create(int statusCode, string code) => new(statusCode, code, code);
}
