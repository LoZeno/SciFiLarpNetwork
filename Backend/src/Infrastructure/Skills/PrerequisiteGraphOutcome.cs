namespace SciFiLarpNetwork.Backend.Infrastructure.Skills;

internal enum PrerequisiteGraphOutcome
{
    Succeeded,

    /// <summary>A directly listed prerequisite does not exist.</summary>
    UnknownPrerequisite,

    /// <summary>The prerequisites would make the entry require itself.</summary>
    Loop
}
