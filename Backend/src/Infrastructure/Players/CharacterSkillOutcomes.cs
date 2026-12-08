using SciFiLarpNetwork.Backend.Application.Players;
using SciFiLarpNetwork.Backend.Domain.CharacterSkills;

namespace SciFiLarpNetwork.Backend.Infrastructure.Players;

internal static class CharacterSkillOutcomes
{
    public static RosterOutcome ToOutcome(CharacterSkillProblem problem) =>
        problem switch
        {
            CharacterSkillProblem.UnknownTalent => RosterOutcome.UnknownTalent,
            CharacterSkillProblem.TalentArchived => RosterOutcome.TalentArchived,
            CharacterSkillProblem.UnknownSkill => RosterOutcome.UnknownSkill,
            CharacterSkillProblem.BaselineTalentInUse => RosterOutcome.BaselineTalentInUse,
            CharacterSkillProblem.TalentNotOwned => RosterOutcome.TalentNotOwned,
            CharacterSkillProblem.SkillNotInTalent => RosterOutcome.SkillNotInTalent,
            CharacterSkillProblem.SkillArchived => RosterOutcome.SkillArchived,
            CharacterSkillProblem.NotMultiPurchase => RosterOutcome.NotMultiPurchase,
            CharacterSkillProblem.BaselineSkillBought => RosterOutcome.BaselineSkillBought,
            CharacterSkillProblem.PrerequisitesNotMet => RosterOutcome.PrerequisitesNotMet,
            CharacterSkillProblem.RequiredByOtherSkills => RosterOutcome.RequiredByOtherSkills,
            CharacterSkillProblem.TalentPrerequisitesNotMet => RosterOutcome.TalentPrerequisitesNotMet,
            CharacterSkillProblem.RequiredByOtherTalents => RosterOutcome.RequiredByOtherTalents,
            CharacterSkillProblem.TalentPrerequisitesLost => RosterOutcome.TalentPrerequisitesLost,
            CharacterSkillProblem.TalentLimitExceeded => RosterOutcome.TalentLimitExceeded,
            CharacterSkillProblem.InsufficientFreePoints => RosterOutcome.InsufficientFreePoints,
            _ => throw new ArgumentOutOfRangeException(nameof(problem), problem, "No problem is not a failure.")
        };
}
