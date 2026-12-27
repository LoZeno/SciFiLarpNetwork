namespace SciFiLarpNetwork.Backend.Application.HackingPlugs;

public enum PlugOutcome
{
    Succeeded,
    NotFound,
    StaleVersion,
    InvalidPlugId,

    /// <summary>The identifier for the new plug belongs to a plug with other values.</summary>
    PlugIdInUse,

    InvalidName,
    NameAlreadyUsed,
    InvalidLevel,
    InvalidBoost,
    InvalidCeiling,
    InvalidRemainingUses
}
