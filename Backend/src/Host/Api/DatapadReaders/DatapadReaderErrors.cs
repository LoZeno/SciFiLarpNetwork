using SciFiLarpNetwork.Backend.Application.Datapads;

namespace SciFiLarpNetwork.Backend.Api.DatapadReaders;

/// <summary>Maps the outcomes of reading a datapad to stable Siren error codes, which are also localization keys.</summary>
public static class DatapadReaderErrors
{
    public const string CodeNotRecognized = "errors.codeNotRecognized";
    public const string NotADatapad = "errors.notADatapad";
    public const string TooManyAccessCodeAttempts = "errors.tooManyAccessCodeAttempts";
    public const string DatapadNoLongerWorks = "errors.datapadNoLongerWorks";

    public static ApiException NoLongerWorks() => Create(StatusCodes.Status410Gone, DatapadNoLongerWorks);

    public static ApiException ToApiException(DatapadReaderOutcome outcome) =>
        outcome switch
        {
            DatapadReaderOutcome.CodeNotRecognized => Create(StatusCodes.Status404NotFound, CodeNotRecognized),
            DatapadReaderOutcome.NotADatapad => Create(StatusCodes.Status409Conflict, NotADatapad),
            DatapadReaderOutcome.TooManyAttempts =>
                Create(StatusCodes.Status429TooManyRequests, TooManyAccessCodeAttempts),
            DatapadReaderOutcome.NoLongerWorks => NoLongerWorks(),
            DatapadReaderOutcome.FileNotFound => Create(StatusCodes.Status404NotFound, ApiErrorCodes.NotFound),
            _ => throw new ArgumentOutOfRangeException(nameof(outcome), outcome, "A successful outcome is not an error.")
        };

    private static ApiException Create(int statusCode, string code) => new(statusCode, code, code);
}
