using SciFiLarpNetwork.Backend.Application.Conditions;

namespace SciFiLarpNetwork.Backend.Api.Conditions;

/// <summary>
/// Maps condition command outcomes to stable Siren error codes. Each code is also its localization key.
/// </summary>
public static class ConditionErrors
{
    public const string StaleVersion = "errors.staleVersion";
    public const string NameAlreadyUsed = "errors.nameAlreadyUsed";
    public const string InvalidName = "errors.invalidName";
    public const string InvalidDescription = "errors.invalidConditionDescription";
    public const string InvalidSampleCode = "errors.invalidSampleCode";
    public const string SampleCodeAlreadyUsed = "errors.sampleCodeAlreadyUsed";
    public const string UnknownCondition = "errors.unknownCondition";
    public const string ConditionArchived = "errors.conditionArchived";
    public const string ConditionAlreadyAssigned = "errors.conditionAlreadyAssigned";
    public const string ConditionNotAssigned = "errors.conditionNotAssigned";

    /// <summary>The error detail with the sample code that is already used.</summary>
    public const string SampleCodeErrorKey = "sampleCode";

    /// <summary>The error detail naming the condition that already has a sample code.</summary>
    public const string SampleCodeHolderErrorKey = "sampleCodeHolder";

    public static ApiException ToApiException(ConditionOutcome outcome) =>
        outcome switch
        {
            ConditionOutcome.NotFound => Create(StatusCodes.Status404NotFound, ApiErrorCodes.NotFound),
            ConditionOutcome.StaleVersion => Create(StatusCodes.Status409Conflict, StaleVersion),
            ConditionOutcome.NameAlreadyUsed => Create(StatusCodes.Status409Conflict, NameAlreadyUsed),
            ConditionOutcome.InvalidName => Create(StatusCodes.Status400BadRequest, InvalidName),
            ConditionOutcome.InvalidDescription => Create(StatusCodes.Status400BadRequest, InvalidDescription),
            ConditionOutcome.InvalidSampleCode => Create(StatusCodes.Status400BadRequest, InvalidSampleCode),
            ConditionOutcome.SampleCodeAlreadyUsed => Create(StatusCodes.Status409Conflict, SampleCodeAlreadyUsed),
            ConditionOutcome.UnknownCondition => Create(StatusCodes.Status400BadRequest, UnknownCondition),
            ConditionOutcome.ConditionArchived => Create(StatusCodes.Status400BadRequest, ConditionArchived),
            ConditionOutcome.ConditionAlreadyAssigned => Create(StatusCodes.Status409Conflict, ConditionAlreadyAssigned),
            ConditionOutcome.ConditionNotAssigned => Create(StatusCodes.Status409Conflict, ConditionNotAssigned),
            _ => throw new ArgumentOutOfRangeException(nameof(outcome), outcome, "A successful outcome is not an error.")
        };

    public static T Unwrap<T>(ConditionResult<T> result)
        where T : class =>
        result.Outcome == ConditionOutcome.Succeeded && result.Value is { } value
            ? value
            : throw (result.SampleCodeHolder is { } holder ? CodeAlreadyUsedBy(holder) : ToApiException(result.Outcome));

    private static ApiException CodeAlreadyUsedBy(SampleCodeHolder holder) =>
        new(StatusCodes.Status409Conflict, SampleCodeAlreadyUsed, SampleCodeAlreadyUsed,
            new Dictionary<string, IReadOnlyList<string>>
            {
                [SampleCodeErrorKey] = [holder.SampleCode],
                [SampleCodeHolderErrorKey] = [holder.ConditionName]
            },
            messageArguments: [holder.ConditionName, holder.SampleCode]);

    private static ApiException Create(int statusCode, string code) => new(statusCode, code, code);
}
