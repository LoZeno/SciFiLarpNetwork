namespace SciFiLarpNetwork.Backend.Application.Conditions;

public enum ConditionOutcome
{
    Succeeded,

    /// <summary>The condition, or the character whose conditions are changed, does not exist.</summary>
    NotFound,

    StaleVersion,
    InvalidName,
    NameAlreadyUsed,
    InvalidDescription,
    InvalidSampleCode,

    /// <summary>Another condition, perhaps an archived one, has the sample code.</summary>
    SampleCodeAlreadyUsed,

    /// <summary>The condition to assign does not exist.</summary>
    UnknownCondition,

    /// <summary>An archived condition cannot be assigned.</summary>
    ConditionArchived,

    ConditionAlreadyAssigned,
    ConditionNotAssigned
}
