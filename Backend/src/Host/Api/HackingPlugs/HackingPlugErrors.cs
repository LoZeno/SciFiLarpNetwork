using SciFiLarpNetwork.Backend.Application.HackingPlugs;
using SciFiLarpNetwork.Backend.Domain.HackingPlugs;

namespace SciFiLarpNetwork.Backend.Api.HackingPlugs;

/// <summary>
/// Maps plug outcomes and refusals to stable Siren error codes. Each code is also its localization key.
/// </summary>
public static class HackingPlugErrors
{
    public const string StaleVersion = "errors.staleVersion";
    public const string NameAlreadyUsed = "errors.nameAlreadyUsed";
    public const string InvalidName = "errors.invalidName";
    public const string InvalidPlugId = "errors.invalidPlugId";
    public const string PlugIdInUse = "errors.plugIdInUse";
    public const string InvalidLevel = "errors.invalidPlugLevel";
    public const string InvalidBoost = "errors.invalidPlugBoost";
    public const string InvalidCeiling = "errors.invalidPlugCeiling";
    public const string InvalidUses = "errors.invalidPlugUses";
    public const string HackingNotAllowed = "errors.hackingNotAllowed";
    public const string PlugNotAccepted = "errors.plugNotAccepted";
    public const string PlugUnknown = "errors.plugUnknown";
    public const string PlugArchived = "errors.plugArchived";
    public const string PlugExhausted = "errors.plugExhausted";
    public const string PlugNotApplicable = "errors.plugNotApplicable";

    public static ApiException ToApiException(PlugOutcome outcome) =>
        outcome switch
        {
            PlugOutcome.NotFound => Create(StatusCodes.Status404NotFound, ApiErrorCodes.NotFound),
            PlugOutcome.StaleVersion => Create(StatusCodes.Status409Conflict, StaleVersion),
            PlugOutcome.InvalidPlugId => Create(StatusCodes.Status400BadRequest, InvalidPlugId),
            PlugOutcome.PlugIdInUse => Create(StatusCodes.Status409Conflict, PlugIdInUse),
            PlugOutcome.InvalidName => Create(StatusCodes.Status400BadRequest, InvalidName),
            PlugOutcome.NameAlreadyUsed => Create(StatusCodes.Status409Conflict, NameAlreadyUsed),
            PlugOutcome.InvalidLevel => Create(StatusCodes.Status400BadRequest, InvalidLevel),
            PlugOutcome.InvalidBoost => Create(StatusCodes.Status400BadRequest, InvalidBoost),
            PlugOutcome.InvalidCeiling => Create(StatusCodes.Status400BadRequest, InvalidCeiling),
            PlugOutcome.InvalidRemainingUses => Create(StatusCodes.Status400BadRequest, InvalidUses),
            _ => throw new ArgumentOutOfRangeException(nameof(outcome), outcome, "A successful outcome is not an error.")
        };

    /// <summary>The error a player sees when a plug is refused. It never tells the difficulty of the target.</summary>
    public static ApiException ToApiException(PlugUseRefusal refusal) =>
        refusal switch
        {
            PlugUseRefusal.HackingNotAllowed => Create(StatusCodes.Status403Forbidden, HackingNotAllowed),
            PlugUseRefusal.TargetTakesNoPlug => Create(StatusCodes.Status400BadRequest, PlugNotAccepted),
            PlugUseRefusal.UnknownPlug => Create(StatusCodes.Status400BadRequest, PlugUnknown),
            PlugUseRefusal.PlugArchived => Create(StatusCodes.Status409Conflict, PlugArchived),
            PlugUseRefusal.PlugExhausted => Create(StatusCodes.Status409Conflict, PlugExhausted),
            PlugUseRefusal.PlugTooWeak => Create(StatusCodes.Status409Conflict, PlugNotApplicable),
            _ => throw new ArgumentOutOfRangeException(nameof(refusal), refusal, "The refusal has no error code.")
        };

    public static T Unwrap<T>(PlugResult<T> result)
        where T : class =>
        result.Outcome == PlugOutcome.Succeeded && result.Value is { } value ? value : throw ToApiException(result.Outcome);

    private static ApiException Create(int statusCode, string code) => new(statusCode, code, code);
}
