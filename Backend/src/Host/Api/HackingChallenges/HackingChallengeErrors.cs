using System.Globalization;
using SciFiLarpNetwork.Backend.Api.Breaches;
using SciFiLarpNetwork.Backend.Api.CharacterFeatures;
using SciFiLarpNetwork.Backend.Api.Contacts;
using SciFiLarpNetwork.Backend.Api.HackingPlugs;
using SciFiLarpNetwork.Backend.Api.Skills;
using SciFiLarpNetwork.Backend.Application.Breaches;
using SciFiLarpNetwork.Backend.Application.HackingChallenges;
using SciFiLarpNetwork.Backend.Domain.HackingPlugs;

namespace SciFiLarpNetwork.Backend.Api.HackingChallenges;

/// <summary>Maps the refusals of a challenge to stable Siren error codes, which are also localization keys.</summary>
public static class HackingChallengeErrors
{
    public const string ChallengeRunning = "errors.challengeRunning";
    public const string ChallengeCooldown = "errors.challengeCooldown";
    public const string ChallengeTargetChanged = "errors.challengeTargetChanged";
    public const string NothingToTrack = "errors.nothingToTrack";
    public const string BridgeGone = "errors.bridgeGone";
    public const string ChallengeKeysMissing = "errors.challengeKeysMissing";
    public const string TooManyChallenges = "errors.tooManyChallenges";
    public const string TooManyChallengeRequests = "errors.tooManyChallengeRequests";

    /// <param name="answer">An answer with a refusal.</param>
    public static ApiException ToApiException(ChallengeAnswer answer) =>
        answer.Refusal switch
        {
            ChallengeRefusal.PlugRefused when answer.PlugRefusal is { } plugRefusal =>
                HackingPlugErrors.ToApiException(plugRefusal),
            ChallengeRefusal.HackingNotAllowed => HackingPlugErrors.ToApiException(PlugUseRefusal.HackingNotAllowed),
            ChallengeRefusal.TrackingNotAllowed or ChallengeRefusal.RemoteHackingNotAllowed =>
                Create(StatusCodes.Status403Forbidden, CharacterFeatureErrors.CharacterSkillRequired),
            ChallengeRefusal.BridgeGone => Create(StatusCodes.Status409Conflict, BridgeGone),
            ChallengeRefusal.BreachEnded => BreachErrors.Ended(),
            ChallengeRefusal.InvalidRequestId or ChallengeRefusal.InvalidKeys =>
                Create(StatusCodes.Status400BadRequest, ApiErrorCodes.Validation),
            ChallengeRefusal.RequestIdInUse => Create(StatusCodes.Status409Conflict, ContactErrors.RequestIdInUse),
            ChallengeRefusal.RequestCancelled => Create(StatusCodes.Status409Conflict, ContactErrors.RequestCancelled),
            ChallengeRefusal.TargetNotFound or ChallengeRefusal.ChallengeNotFound =>
                Create(StatusCodes.Status404NotFound, ApiErrorCodes.NotFound),
            ChallengeRefusal.AlreadyRunning => Create(StatusCodes.Status409Conflict, ChallengeRunning),
            ChallengeRefusal.Cooldown =>
                Create(StatusCodes.Status409Conflict, ChallengeCooldown, Seconds(answer.RetryAfter!.Value)),
            ChallengeRefusal.TooManyStarts => Create(StatusCodes.Status429TooManyRequests, TooManyChallenges),
            ChallengeRefusal.TargetChanged => Create(StatusCodes.Status409Conflict, ChallengeTargetChanged),
            ChallengeRefusal.NothingToTrack => Create(StatusCodes.Status409Conflict, NothingToTrack),
            ChallengeRefusal.PlantingNotAllowed => BreachErrors.ToApiException(BreachStoryOutcome.PlantingNotAllowed),
            ChallengeRefusal.PlantedStoryLive => BreachErrors.ToApiException(BreachStoryOutcome.PlantedStoryLive),
            ChallengeRefusal.KeysMissing => Create(StatusCodes.Status409Conflict, ChallengeKeysMissing),
            ChallengeRefusal.ConcurrentChange => Create(StatusCodes.Status409Conflict, CatalogErrors.ConcurrentChange),
            _ => throw new ArgumentOutOfRangeException(nameof(answer), answer.Refusal, "The answer is not a refusal.")
        };

    /// <summary>Whole seconds, rounded up, so a player who waits that long is not refused again.</summary>
    public static string Seconds(TimeSpan wait) =>
        Math.Ceiling(wait.TotalSeconds).ToString("F0", CultureInfo.InvariantCulture);

    private static ApiException Create(int statusCode, string code, params string[] messageArguments) =>
        new(statusCode, code, code, messageArguments: messageArguments);
}
