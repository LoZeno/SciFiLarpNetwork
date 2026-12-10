namespace SciFiLarpNetwork.Backend.Domain.CharacterSkills;

public enum CharacterSkillProblem
{
    None,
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

    /// <summary>
    /// A skill without the multi-purchase flag is bought while it is a baseline skill, or becomes a baseline skill
    /// while it is bought.
    /// </summary>
    BaselineSkillBought,

    /// <summary>A newly bought skill's prerequisites are not met.</summary>
    PrerequisitesNotMet,

    /// <summary>A removed skill is still needed by another owned skill.</summary>
    RequiredByOtherSkills,

    /// <summary>A newly picked talent's prerequisites are not met.</summary>
    TalentPrerequisitesNotMet,

    /// <summary>A talent the character loses, picked or baseline, is still needed by another picked talent.</summary>
    RequiredByOtherTalents,

    /// <summary>A new species or character type makes a picked talent stop meeting its prerequisites.</summary>
    TalentPrerequisitesLost,

    /// <summary>
    /// Picking a talent, or losing extra talents, leaves more counted talents than the limit plus extra talents.
    /// </summary>
    TalentLimitExceeded,

    /// <summary>Free points would be negative after buying a skill or raising a purchase count.</summary>
    InsufficientFreePoints
}
