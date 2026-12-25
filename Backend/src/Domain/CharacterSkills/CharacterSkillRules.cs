using SciFiLarpNetwork.Backend.Domain.Skills;

namespace SciFiLarpNetwork.Backend.Domain.CharacterSkills;

/// <summary>
/// Rules for a character's talents and skills. Rules about buying and picking are checked only for what is bought,
/// raised, or picked; later catalog changes never invalidate a talent or purchase that is kept as it is.
/// </summary>
public static class CharacterSkillRules
{
    public const int MaxPurchaseCount = 999;

    /// <summary>Experience points minus the current cost of each owned skill, multiplied by its purchase count.</summary>
    public static long FreePoints(int experiencePoints, IEnumerable<SkillPurchase> purchases, Func<Guid, int> costOf) =>
        experiencePoints - purchases.Sum(purchase => (long)costOf(purchase.SkillId) * purchase.Count);

    /// <summary>One extra talent for each purchase, and each baseline count, of a skill with Gives Extra Talent.</summary>
    public static int ExtraTalents(CharacterSkillState state, Func<Guid, bool> givesExtraTalent) =>
        CountSkills(state, givesExtraTalent);

    /// <summary>
    /// How many times the character has the skills that match: each purchase and each baseline count adds 1 (MANAGER-02).
    /// </summary>
    public static int CountSkills(CharacterSkillState state, Func<Guid, bool> matches) =>
        state.Purchases.Where(purchase => matches(purchase.SkillId)).Sum(purchase => purchase.Count) +
        state.BaselineSkills.Where(skill => matches(skill.SkillId)).Sum(skill => skill.Count);

    /// <summary>
    /// Finds the first broken rule, in this order: talents, skill and talent references, archived skills,
    /// multi-purchase counts, skills bought that are also baseline skills, skill prerequisites, skills still needed by
    /// others, talent prerequisites, talents still needed by others, talent prerequisites lost to a new species or
    /// character type, the talent limit, and free points. Structural rules (duplicates, counts, specifics) are checked
    /// before this. Baseline skills cost nothing and need no prerequisites, but meet other skills' prerequisites and
    /// give extra talents.
    /// </summary>
    public static CharacterSkillFinding Check(CharacterSkillChange change)
    {
        if (FindTalentProblem(change) is { } talentProblem)
        {
            return new CharacterSkillFinding(talentProblem, [], []);
        }

        var current = change.Current.Purchases.ToDictionary(purchase => purchase.SkillId);
        var owned = change.Requested.OwnedTalentIds;

        // Later checks look skills up in the catalog, so they run only after every skill is known to exist.
        Func<CharacterSkillFinding>[] checks =
        [
            () => Find(CharacterSkillProblem.UnknownSkill, change, current, (purchase, _) =>
                !change.Skills.ContainsKey(purchase.SkillId)),
            () => Find(CharacterSkillProblem.BaselineTalentInUse, change, current, (purchase, _) =>
                !owned.Contains(purchase.TalentId) && change.Current.BaselineTalentIds.Contains(purchase.TalentId)),
            () => Find(CharacterSkillProblem.TalentNotOwned, change, current, (purchase, _) =>
                !owned.Contains(purchase.TalentId)),
            () => Find(CharacterSkillProblem.SkillNotInTalent, change, current, (purchase, previous) =>
                (previous?.TalentId != purchase.TalentId || IsRaised(purchase, previous)) &&
                !change.Skills[purchase.SkillId].TalentIds.Contains(purchase.TalentId)),
            () => Find(CharacterSkillProblem.SkillArchived, change, current, (purchase, previous) =>
                IsRaised(purchase, previous) && change.Skills[purchase.SkillId].IsArchived),
            () => Find(CharacterSkillProblem.NotMultiPurchase, change, current, (purchase, previous) =>
                IsRaised(purchase, previous) && purchase.Count > 1 && !change.Skills[purchase.SkillId].IsMultiPurchase),
            () => Find(CharacterSkillProblem.BaselineSkillBought, change, current, (purchase, previous) =>
                !change.Skills[purchase.SkillId].IsMultiPurchase &&
                IsBaselineSkill(change.Requested, purchase.SkillId) &&
                (IsRaised(purchase, previous) || !IsBaselineSkill(change.Current, purchase.SkillId))),
            () => FindUnmetPrerequisites(change, current),
            () => FindDependentSkills(change, current),
            () => FindUnmetTalentPrerequisites(change),
            () => FindDependentTalents(change),
            () => FindLostTalentPrerequisites(change),
            () => FindExceededTalentLimit(change),
            () => FindInsufficientFreePoints(change, current)
        ];
        return checks.Select(check => check()).FirstOrDefault(finding => finding.Problem != CharacterSkillProblem.None)
               ?? CharacterSkillFinding.None;
    }

    private static CharacterSkillProblem? FindTalentProblem(CharacterSkillChange change)
    {
        foreach (var talentId in change.Requested.TalentIds.Except(change.Current.TalentIds))
        {
            if (!change.Talents.TryGetValue(talentId, out var talent))
            {
                return CharacterSkillProblem.UnknownTalent;
            }

            if (talent.IsArchived)
            {
                return CharacterSkillProblem.TalentArchived;
            }
        }

        return null;
    }

    private static CharacterSkillFinding Find(
        CharacterSkillProblem problem,
        CharacterSkillChange change,
        Dictionary<Guid, SkillPurchase> current,
        Func<SkillPurchase, SkillPurchase?, bool> breaksRule)
    {
        var skillIds = change.Requested.Purchases
            .Where(purchase => breaksRule(purchase, current.GetValueOrDefault(purchase.SkillId)))
            .Select(purchase => purchase.SkillId)
            .ToArray();
        return ForSkills(problem, skillIds);
    }

    private static CharacterSkillFinding ForSkills(CharacterSkillProblem problem, Guid[] skillIds) =>
        skillIds.Length == 0 ? CharacterSkillFinding.None : CharacterSkillFinding.ForSkills(problem, skillIds);

    private static CharacterSkillFinding ForTalents(CharacterSkillProblem problem, Guid[] talentIds) =>
        talentIds.Length == 0 ? CharacterSkillFinding.None : CharacterSkillFinding.ForTalents(problem, talentIds);

    private static bool IsRaised(SkillPurchase purchase, SkillPurchase? previous) =>
        purchase.Count > (previous?.Count ?? 0);

    private static bool IsBaselineSkill(CharacterSkillState state, Guid skillId) =>
        state.BaselineSkills.Any(skill => skill.SkillId == skillId);

    private static CharacterSkillFinding FindUnmetPrerequisites(
        CharacterSkillChange change,
        Dictionary<Guid, SkillPurchase> current)
    {
        var owned = change.Requested.OwnedSkillIds;
        return ForSkills(CharacterSkillProblem.PrerequisitesNotMet, change.Requested.Purchases
            .Where(purchase => IsRaised(purchase, current.GetValueOrDefault(purchase.SkillId)))
            .Where(purchase => !PrerequisiteGroups.AreMet(change.Skills[purchase.SkillId].PrerequisiteGroups, owned))
            .Select(purchase => purchase.SkillId)
            .ToArray());
    }

    private static CharacterSkillFinding FindDependentSkills(
        CharacterSkillChange change,
        Dictionary<Guid, SkillPurchase> current)
    {
        var owned = change.Requested.OwnedSkillIds;
        var removed = change.Current.SkillIdsLostIn(change.Requested);
        return ForSkills(CharacterSkillProblem.RequiredByOtherSkills, change.Requested.Purchases
            .Where(purchase => current.ContainsKey(purchase.SkillId))
            .Where(purchase => PrerequisiteGroups.NeedAnyOf(change.Skills[purchase.SkillId].PrerequisiteGroups, removed, owned))
            .Select(purchase => purchase.SkillId)
            .ToArray());
    }

    /// <summary>Baseline talents need no prerequisites, even when the character also picked them.</summary>
    private static CharacterSkillFinding FindUnmetTalentPrerequisites(CharacterSkillChange change) =>
        ForTalents(CharacterSkillProblem.TalentPrerequisitesNotMet, change.Requested.CountedTalentIds
            .Where(talentId => !change.Current.TalentIds.Contains(talentId))
            .Where(talentId => !MeetsPrerequisites(change, change.Requested, talentId))
            .ToArray());

    private static CharacterSkillFinding FindDependentTalents(CharacterSkillChange change)
    {
        var owned = change.Requested.OwnedTalentIds;
        var removed = change.Current.TalentIdsLostIn(change.Requested);
        return ForTalents(CharacterSkillProblem.RequiredByOtherTalents, KeptCountedTalents(change)
            .Where(talentId => PrerequisiteGroups.NeedAnyOf(PrerequisitesOf(change, talentId).TalentGroups, removed, owned))
            .ToArray());
    }

    /// <summary>
    /// A kept talent that met its prerequisites before the change, or needed none as a baseline talent, and no
    /// longer meets them: the species, character type, or baseline talents changed under it.
    /// </summary>
    private static CharacterSkillFinding FindLostTalentPrerequisites(CharacterSkillChange change) =>
        ForTalents(CharacterSkillProblem.TalentPrerequisitesLost, KeptCountedTalents(change)
            .Where(talentId => change.Current.BaselineTalentIds.Contains(talentId) ||
                               MeetsPrerequisites(change, change.Current, talentId))
            .Where(talentId => !MeetsPrerequisites(change, change.Requested, talentId))
            .ToArray());

    private static IEnumerable<Guid> KeptCountedTalents(CharacterSkillChange change) =>
        change.Requested.CountedTalentIds.Where(talentId => change.Current.TalentIds.Contains(talentId));

    private static bool MeetsPrerequisites(CharacterSkillChange change, CharacterSkillState state, Guid talentId) =>
        PrerequisitesOf(change, talentId).AreMetBy(state.SpeciesId, state.CharacterTypeId, state.OwnedTalentIds);

    /// <summary>A talent that no longer exists in the catalog sets no requirement.</summary>
    private static TalentPrerequisites PrerequisitesOf(CharacterSkillChange change, Guid talentId) =>
        change.Talents.TryGetValue(talentId, out var talent) ? talent.Prerequisites : TalentPrerequisites.None;

    /// <summary>
    /// A lower limit, or a picked talent that stops being the baseline talent, only blocks picking more talents and
    /// losing extra talents; the character keeps what it has.
    /// </summary>
    private static CharacterSkillFinding FindExceededTalentLimit(CharacterSkillChange change)
    {
        if (change.TalentLimit is not { } limit)
        {
            return CharacterSkillFinding.None;
        }

        var extraBefore = ExtraTalents(change.Current, skillId => GivesExtraTalent(change, skillId));
        var extraAfter = ExtraTalents(change.Requested, skillId => GivesExtraTalent(change, skillId));
        var counted = change.Requested.CountedTalentIds;
        if (counted.Count <= limit + extraAfter)
        {
            return CharacterSkillFinding.None;
        }

        var newlyCounted = counted.Where(talentId => !change.Current.TalentIds.Contains(talentId)).ToArray();
        var lostExtraSkills = extraAfter < extraBefore ? LostExtraTalentSkills(change) : [];
        return newlyCounted.Length == 0 && lostExtraSkills.Length == 0
            ? CharacterSkillFinding.None
            : new CharacterSkillFinding(CharacterSkillProblem.TalentLimitExceeded, lostExtraSkills, newlyCounted);
    }

    /// <summary>Skills with Gives Extra Talent whose bought or baseline count drops.</summary>
    private static Guid[] LostExtraTalentSkills(CharacterSkillChange change)
    {
        var bought = change.Requested.Purchases.ToDictionary(purchase => purchase.SkillId, purchase => purchase.Count);
        var baseline = change.Requested.BaselineSkills.ToDictionary(skill => skill.SkillId, skill => skill.Count);
        return change.Current.Purchases
            .Where(purchase => bought.GetValueOrDefault(purchase.SkillId) < purchase.Count)
            .Select(purchase => purchase.SkillId)
            .Concat(change.Current.BaselineSkills
                .Where(skill => baseline.GetValueOrDefault(skill.SkillId) < skill.Count)
                .Select(skill => skill.SkillId))
            .Where(skillId => GivesExtraTalent(change, skillId))
            .Distinct()
            .ToArray();
    }

    /// <summary>A baseline skill that no longer exists in the catalog gives no extra talent.</summary>
    private static bool GivesExtraTalent(CharacterSkillChange change, Guid skillId) =>
        change.Skills.TryGetValue(skillId, out var skill) && skill.GivesExtraTalent;

    /// <summary>
    /// Free points may already be negative after a skill's cost was raised; that only blocks buying more.
    /// </summary>
    private static CharacterSkillFinding FindInsufficientFreePoints(
        CharacterSkillChange change,
        Dictionary<Guid, SkillPurchase> current)
    {
        var raised = change.Requested.Purchases
            .Where(purchase => IsRaised(purchase, current.GetValueOrDefault(purchase.SkillId)))
            .Select(purchase => purchase.SkillId)
            .ToArray();
        return raised.Length > 0 &&
               FreePoints(change.ExperiencePoints, change.Requested.Purchases, skillId => change.Skills[skillId].Cost) < 0
            ? CharacterSkillFinding.ForSkills(CharacterSkillProblem.InsufficientFreePoints, raised)
            : CharacterSkillFinding.None;
    }
}
