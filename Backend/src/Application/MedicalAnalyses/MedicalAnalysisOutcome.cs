namespace SciFiLarpNetwork.Backend.Application.MedicalAnalyses;

public enum MedicalAnalysisOutcome
{
    Succeeded,
    InvalidRequestId,
    RequestIdInUse,

    /// <summary>The text is not written like a sample code; nothing was started.</summary>
    InvalidSampleCode,

    /// <summary>The character started too many analyses within a minute.</summary>
    TooManyStarts,

    /// <summary>The analysis was stopped or replaced by another one, belongs to another session, or never existed.</summary>
    Stopped,

    /// <summary>Other starts of the character were saved first, again and again.</summary>
    ConcurrentChange
}
