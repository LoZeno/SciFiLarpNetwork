namespace SciFiLarpNetwork.Backend.Application.Skills;

public enum CatalogOutcome
{
    Succeeded,
    NotFound,
    StaleVersion,
    InvalidName,
    NameAlreadyUsed,
    InvalidDescription,
    InvalidCost,
    UnknownTalent,
    TalentArchived,
    UnknownCardFlag,
    InvalidCardFlagName,
    EmptyPrerequisiteGroup,
    SelfPrerequisite,
    DuplicatePrerequisite,
    UnknownPrerequisite,
    PrerequisiteLoop,
    InvalidTalentLimit,

    /// <summary>A newly chosen baseline talent is archived.</summary>
    BaselineTalentArchived,

    UnknownSpecies,
    UnknownCharacterType,

    /// <summary>
    /// Another command changed shared data (the prerequisite graph or an assigned talent) first, but not the edited
    /// entry itself; nothing was saved, and saving again re-checks every rule.
    /// </summary>
    ConcurrentChange
}
