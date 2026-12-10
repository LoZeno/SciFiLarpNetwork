using SciFiLarpNetwork.Backend.Domain.CharacterCategories;
using SciFiLarpNetwork.Backend.Domain.CharacterSkills;
using SciFiLarpNetwork.Backend.Domain.Skills;

namespace SciFiLarpNetwork.Backend.Tests.Domain.CharacterSkills;

public sealed class CharacterTalentRulesTests
{
    private static readonly Guid Human = Guid.NewGuid();
    private static readonly Guid Android = Guid.NewGuid();
    private static readonly Guid Soldier = Guid.NewGuid();
    private static readonly Guid Scholar = Guid.NewGuid();

    private static readonly Guid Piloting = Guid.NewGuid();
    private static readonly Guid Medicine = Guid.NewGuid();
    private static readonly Guid Tactics = Guid.NewGuid();
    private static readonly Guid Command = Guid.NewGuid();
    private static readonly Guid Hacking = Guid.NewGuid();
    private static readonly Guid Engineering = Guid.NewGuid();

    private static readonly Guid Flying = Guid.NewGuid();
    private static readonly Guid Polyglot = Guid.NewGuid();
    private static readonly Guid Surgery = Guid.NewGuid();

    private static readonly Dictionary<Guid, TalentFacts> Talents = new()
    {
        [Piloting] = Talent(Piloting),
        [Medicine] = Talent(Medicine),
        [Engineering] = Talent(Engineering),
        [Tactics] = Talent(Tactics, characterTypes: [Soldier]),
        [Command] = Talent(Command, groups: [[Tactics, Piloting]]),
        [Hacking] = Talent(Hacking, species: [Android])
    };

    private static readonly Dictionary<Guid, SkillFacts> Skills = new()
    {
        [Flying] = new SkillFacts(Flying, 0, false, false, [Piloting], [], GivesExtraTalent: false),
        [Surgery] = new SkillFacts(Surgery, 0, false, false, [Medicine], [], GivesExtraTalent: false),
        [Polyglot] = new SkillFacts(Polyglot, 0, true, false, [Medicine], [], GivesExtraTalent: true)
    };

    [Fact]
    public void PickingTalentsUpToTheLimitIsAccepted()
    {
        var finding = Check(Requested(talents: [Piloting, Medicine]), limit: 2);

        Assert.Equal(CharacterSkillFinding.None, finding);
    }

    [Fact]
    public void PickingATalentBeyondTheLimitIsRejectedWithThatTalent()
    {
        var finding = Check(Requested(talents: [Piloting, Medicine]), limit: 1, current: Requested(talents: [Piloting]));

        Assert.Equivalent(TalentFinding(CharacterSkillProblem.TalentLimitExceeded, Medicine), finding, strict: true);
    }

    [Fact]
    public void WithoutALimitAnyNumberOfTalentsCanBePicked()
    {
        var finding = Check(Requested(talents: [Piloting, Medicine, Engineering]), limit: null);

        Assert.Equal(CharacterSkillFinding.None, finding);
    }

    [Fact]
    public void ABaselineTalentAlsoPickedDoesNotCountAgainstTheLimit()
    {
        var finding = Check(Requested(talents: [Piloting, Medicine], baseline: [Piloting]), limit: 1);

        Assert.Equal(CharacterSkillFinding.None, finding);
    }

    [Fact]
    public void EachPurchaseOfAnExtraTalentSkillAllowsOneMoreTalent()
    {
        var finding = Check(
            Requested(talents: [Medicine, Piloting, Engineering], purchases: [Buy(Polyglot, Medicine, count: 2)]),
            limit: 1);

        Assert.Equal(CharacterSkillFinding.None, finding);
    }

    [Fact]
    public void LoweringAnExtraTalentPurchaseBeyondTheLimitIsRejectedWithThatSkill()
    {
        var current = Requested(talents: [Medicine, Piloting], purchases: [Buy(Polyglot, Medicine)]);

        var finding = Check(Requested(talents: [Medicine, Piloting]), limit: 1, current: current);

        Assert.Equivalent(SkillFinding(CharacterSkillProblem.TalentLimitExceeded, Polyglot), finding, strict: true);
    }

    [Fact]
    public void EachBaselineCountOfAnExtraTalentSkillAllowsOneMoreTalent()
    {
        var finding = Check(
            Requested(talents: [Medicine, Piloting, Engineering], baselineSkills: [new BaselineSkill(Polyglot, 2)]),
            limit: 1);

        Assert.Equal(CharacterSkillFinding.None, finding);
    }

    [Fact]
    public void BaselineAndBoughtCountsOfAnExtraTalentSkillAddUp()
    {
        var finding = Check(
            Requested(talents: [Medicine, Piloting, Engineering], purchases: [Buy(Polyglot, Medicine)],
                baselineSkills: [new BaselineSkill(Polyglot, 1)]),
            limit: 1);

        Assert.Equal(CharacterSkillFinding.None, finding);
    }

    [Fact]
    public void LosingABaselineExtraTalentSkillBeyondTheLimitIsRejectedWithThatSkill()
    {
        var current = Requested(talents: [Medicine, Piloting], baselineSkills: [new BaselineSkill(Polyglot, 1)]);

        var finding = Check(Requested(talents: [Medicine, Piloting]), limit: 1, current: current);

        Assert.Equivalent(SkillFinding(CharacterSkillProblem.TalentLimitExceeded, Polyglot), finding, strict: true);
    }

    [Fact]
    public void KeepingTalentsAboveALoweredLimitIsAccepted()
    {
        var current = Requested(talents: [Piloting, Medicine]);

        var finding = Check(Requested(talents: [Piloting, Medicine], purchases: [Buy(Flying, Piloting)]), limit: 1,
            current: current);

        Assert.Equal(CharacterSkillFinding.None, finding);
    }

    [Fact]
    public void LosingTheBaselineOfAPickedTalentBeyondTheLimitIsAccepted()
    {
        var current = Requested(talents: [Piloting, Medicine], baseline: [Piloting]);

        var finding = Check(Requested(talents: [Piloting, Medicine]), limit: 1, current: current);

        Assert.Equal(CharacterSkillFinding.None, finding);
    }

    [Fact]
    public void RemovingATalentWhileAboveTheLimitIsAccepted()
    {
        var finding = Check(Requested(talents: [Piloting, Medicine]), limit: 1,
            current: Requested(talents: [Piloting, Medicine, Engineering]));

        Assert.Equal(CharacterSkillFinding.None, finding);
    }

    [Fact]
    public void ASkillCanBeBoughtThroughABaselineTalent()
    {
        var finding = Check(Requested(baseline: [Piloting], purchases: [Buy(Flying, Piloting)]), limit: 0);

        Assert.Equal(CharacterSkillFinding.None, finding);
    }

    [Fact]
    public void LosingABaselineTalentASkillIsBoughtThroughIsRejectedWithTheSkill()
    {
        var current = Requested(baseline: [Piloting], purchases: [Buy(Flying, Piloting)]);

        var finding = Check(Requested(purchases: [Buy(Flying, Piloting)]), current: current);

        Assert.Equivalent(SkillFinding(CharacterSkillProblem.BaselineTalentInUse, Flying), finding, strict: true);
    }

    [Fact]
    public void PickingATalentWhoseSpeciesPrerequisiteIsMetIsAccepted()
    {
        var finding = Check(Requested(talents: [Hacking], species: Android));

        Assert.Equal(CharacterSkillFinding.None, finding);
    }

    [Fact]
    public void PickingATalentForAnotherSpeciesIsRejectedWithTheTalent()
    {
        var finding = Check(Requested(talents: [Hacking], species: Human));

        Assert.Equivalent(TalentFinding(CharacterSkillProblem.TalentPrerequisitesNotMet, Hacking), finding, strict: true);
    }

    [Fact]
    public void ACharacterWithoutASpeciesDoesNotMeetASpeciesPrerequisite()
    {
        var finding = Check(Requested(talents: [Hacking]));

        Assert.Equal(CharacterSkillProblem.TalentPrerequisitesNotMet, finding.Problem);
    }

    [Fact]
    public void PickingATalentForAnotherCharacterTypeIsRejected()
    {
        var finding = Check(Requested(talents: [Tactics], characterType: Scholar));

        Assert.Equal(CharacterSkillProblem.TalentPrerequisitesNotMet, finding.Problem);
    }

    [Fact]
    public void ATalentAndItsPrerequisiteTalentCanBePickedInOneSave()
    {
        var finding = Check(Requested(talents: [Piloting, Command]));

        Assert.Equal(CharacterSkillFinding.None, finding);
    }

    [Fact]
    public void ABaselineTalentMeetsATalentPrerequisite()
    {
        var finding = Check(Requested(talents: [Command], baseline: [Piloting]));

        Assert.Equal(CharacterSkillFinding.None, finding);
    }

    [Fact]
    public void PickingATalentWithoutItsPrerequisiteTalentIsRejected()
    {
        var finding = Check(Requested(talents: [Command]));

        Assert.Equal(CharacterSkillProblem.TalentPrerequisitesNotMet, finding.Problem);
    }

    [Fact]
    public void ABaselineTalentNeedsNoPrerequisites()
    {
        var finding = Check(Requested(talents: [Hacking], baseline: [Hacking], species: Human));

        Assert.Equal(CharacterSkillFinding.None, finding);
    }

    [Fact]
    public void RemovingATalentAnotherTalentNeedsIsRejectedWithTheDependentTalent()
    {
        var finding = Check(Requested(talents: [Command]), current: Requested(talents: [Piloting, Command]));

        Assert.Equivalent(TalentFinding(CharacterSkillProblem.RequiredByOtherTalents, Command), finding, strict: true);
    }

    [Fact]
    public void RemovingOneChoiceWhileAnotherIsKeptIsAccepted()
    {
        var finding = Check(Requested(talents: [Tactics, Command], characterType: Soldier),
            current: Requested(talents: [Piloting, Tactics, Command], characterType: Soldier));

        Assert.Equal(CharacterSkillFinding.None, finding);
    }

    [Fact]
    public void LosingABaselineTalentAnotherTalentNeedsIsRejected()
    {
        var finding = Check(Requested(talents: [Command]), current: Requested(talents: [Command], baseline: [Piloting]));

        Assert.Equal(CharacterSkillProblem.RequiredByOtherTalents, finding.Problem);
    }

    [Fact]
    public void ChangingSpeciesAwayFromATalentPrerequisiteIsRejectedWithTheTalent()
    {
        var finding = Check(Requested(talents: [Hacking], species: Human),
            current: Requested(talents: [Hacking], species: Android));

        Assert.Equivalent(TalentFinding(CharacterSkillProblem.TalentPrerequisitesLost, Hacking), finding, strict: true);
    }

    [Fact]
    public void ATalentWhosePrerequisitesChangedAfterItWasPickedIsKept()
    {
        var finding = Check(Requested(talents: [Hacking, Piloting], species: Human),
            current: Requested(talents: [Hacking], species: Human));

        Assert.Equal(CharacterSkillFinding.None, finding);
    }

    [Fact]
    public void LosingTheBaselineOfAPickedTalentWithUnmetPrerequisitesIsRejected()
    {
        var finding = Check(Requested(talents: [Hacking], species: Human),
            current: Requested(talents: [Hacking], baseline: [Hacking], species: Human));

        Assert.Equal(CharacterSkillProblem.TalentPrerequisitesLost, finding.Problem);
    }

    private static CharacterSkillFinding Check(
        CharacterSkillState requested,
        int? limit = null,
        CharacterSkillState? current = null) =>
        CharacterSkillRules.Check(new CharacterSkillChange(
            ExperiencePoints: 1000,
            limit,
            current ?? Requested(),
            requested,
            Talents,
            Skills));

    private static CharacterSkillState Requested(
        IReadOnlyList<Guid>? talents = null,
        IReadOnlyList<Guid>? baseline = null,
        IReadOnlyList<SkillPurchase>? purchases = null,
        Guid? species = null,
        Guid? characterType = null,
        IReadOnlyList<BaselineSkill>? baselineSkills = null) =>
        new(talents ?? [], baseline ?? [], purchases ?? [], baselineSkills ?? [], species, characterType);

    private static SkillPurchase Buy(Guid skillId, Guid talentId, int count = 1) => new(skillId, talentId, count, null);

    private static TalentFacts Talent(
        Guid talentId,
        IReadOnlyList<Guid>? species = null,
        IReadOnlyList<Guid>? characterTypes = null,
        IReadOnlyList<IReadOnlyList<Guid>>? groups = null) =>
        new(talentId, false, new TalentPrerequisites(species ?? [], characterTypes ?? [], groups ?? []));

    private static object TalentFinding(CharacterSkillProblem problem, params Guid[] talentIds) =>
        new { Problem = problem, SkillIds = Array.Empty<Guid>(), TalentIds = talentIds };

    private static object SkillFinding(CharacterSkillProblem problem, params Guid[] skillIds) =>
        new { Problem = problem, SkillIds = skillIds, TalentIds = Array.Empty<Guid>() };
}
