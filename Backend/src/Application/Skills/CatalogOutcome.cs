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

    /// <summary>A species sets a talent limit or baseline talent, or a character type sets baseline skills.</summary>
    NotForThisList,

    /// <summary>A baseline skill appears twice, or has a count outside 1–99, or above 1 for a skill that is not
    /// multi-purchase.</summary>
    InvalidBaselineSkills,
    UnknownSkill,

    /// <summary>A newly given baseline skill is archived.</summary>
    BaselineSkillArchived,

    /// <summary>
    /// Another command changed shared data (the prerequisite graph or an assigned talent) first, but not the edited
    /// entry itself; nothing was saved, and saving again re-checks every rule.
    /// </summary>
    ConcurrentChange
}
