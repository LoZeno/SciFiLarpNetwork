namespace SciFiLarpNetwork.Backend.Application.Players;

public enum RosterOutcome
{
    Succeeded,
    NotFound,
    StaleVersion,

    /// <summary>
    /// Another command changed shared data first (the player, a running-number sequence, or another character of
    /// the player), but not the edited item itself; nothing was saved, and saving again re-checks every rule.
    /// </summary>
    ConcurrentChange,

    InvalidName,
    InvalidEmail,
    InvalidPhone,
    InvalidNotes,
    InvalidPlayerType,
    InvalidCharacterText,

    /// <summary>A typed species or character type name is not 1 to 64 characters.</summary>
    InvalidCategoryName,

    /// <summary>A typed species name belongs to an archived species.</summary>
    SpeciesArchived,

    /// <summary>A typed character type name belongs to an archived character type.</summary>
    CharacterTypeArchived,
    InvalidExperiencePoints,
    InvalidCharacterStatus,
    DeathDateRequired,

    /// <summary>The player is Inactive, so the character cannot be created or become Active.</summary>
    PlayerInactive,

    /// <summary>Only Inactive players can be archived.</summary>
    PlayerNotInactive,

    /// <summary>Only Retired or Dead characters can be archived.</summary>
    CharacterNotArchivable,

    /// <summary>An archived player or character must be unarchived before it can become Active.</summary>
    Archived,

    InvalidCharacterKind,

    /// <summary>A PC always has the default network; only an NPC can be without it.</summary>
    DefaultNetworkRequired,

    DuplicateNetwork,

    /// <summary>Two inboxes are given for the same network.</summary>
    DuplicateInbox,

    InvalidInboxName,

    /// <summary>An open inbox is given for a network the character does not have.</summary>
    InboxNetworkNotHeld,

    /// <summary>Another inbox in the same network has the name.</summary>
    InboxNameAlreadyUsed,

    UnknownNetwork,
    NetworkDisabled,
    DefaultNetworkNotSelectable,
    UnknownStat,
    InvalidStatValue,
    InvalidStatName,
    InvalidStatType,
    NameAlreadyUsed,

    /// <summary>A typed stat name belongs to an archived stat, which must be renamed or unarchived first.</summary>
    StatArchived,

    InvalidQrIdentifier,

    DuplicateTalent,

    DuplicateSkillPurchase,
    InvalidPurchaseCount,
    InvalidSpecifics,
    UnknownTalent,

    /// <summary>A newly picked talent is archived.</summary>
    TalentArchived,

    UnknownSkill,

    /// <summary>A skill is bought through a baseline talent the character loses.</summary>
    BaselineTalentInUse,

    /// <summary>A skill is bought through a talent the character does not have.</summary>
    TalentNotOwned,

    /// <summary>A skill is bought, or moved, through a talent it does not belong to.</summary>
    SkillNotInTalent,

    /// <summary>An archived skill is bought, or its purchase count raised.</summary>
    SkillArchived,

    /// <summary>A skill without the multi-purchase flag gets a purchase count above 1.</summary>
    NotMultiPurchase,

    /// <summary>A skill without the multi-purchase flag is bought while the character has it as a baseline
    /// skill.</summary>
    BaselineSkillBought,

    PrerequisitesNotMet,

    /// <summary>A removed skill is still needed by another owned skill.</summary>
    RequiredByOtherSkills,

    /// <summary>A newly picked talent's prerequisites are not met.</summary>
    TalentPrerequisitesNotMet,

    /// <summary>A talent the character loses is still needed by another of its talents.</summary>
    RequiredByOtherTalents,

    /// <summary>A new species or character type makes a talent stop meeting its prerequisites.</summary>
    TalentPrerequisitesLost,

    /// <summary>Picking a talent, or losing extra talents, goes beyond the character's talent limit.</summary>
    TalentLimitExceeded,

    /// <summary>
    /// Free points would be negative after buying a skill, raising a purchase count, or lowering experience points.
    /// </summary>
    InsufficientFreePoints,

    /// <summary>The protection level of an inbox or a Storage is below 0.</summary>
    InvalidProtectionLevel
}
