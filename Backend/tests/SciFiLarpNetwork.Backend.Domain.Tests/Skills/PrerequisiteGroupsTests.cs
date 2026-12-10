using SciFiLarpNetwork.Backend.Domain.Skills;

namespace SciFiLarpNetwork.Backend.Tests.Domain.Skills;

public sealed class PrerequisiteGroupsTests
{
    private static readonly Guid SkillX = Guid.NewGuid();
    private static readonly Guid SkillY = Guid.NewGuid();
    private static readonly Guid SkillZ = Guid.NewGuid();
    private static readonly Guid SkillW = Guid.NewGuid();

    [Fact]
    public void MandatoryAndChoiceGroupsHaveNoStructuralProblem()
    {
        var problem = PrerequisiteGroups.FindStructuralProblem(SkillX, [[SkillY], [SkillZ, SkillW]]);

        Assert.Equal(PrerequisiteProblem.None, problem);
    }

    [Fact]
    public void EmptyGroupIsAProblem()
    {
        var problem = PrerequisiteGroups.FindStructuralProblem(SkillX, [[SkillY], []]);

        Assert.Equal(PrerequisiteProblem.EmptyGroup, problem);
    }

    [Fact]
    public void SkillRequiringItselfIsAProblem()
    {
        var problem = PrerequisiteGroups.FindStructuralProblem(SkillX, [[SkillY, SkillX]]);

        Assert.Equal(PrerequisiteProblem.SelfReference, problem);
    }

    [Fact]
    public void SameSkillTwiceInAGroupIsAProblem()
    {
        var problem = PrerequisiteGroups.FindStructuralProblem(SkillX, [[SkillY, SkillY]]);

        Assert.Equal(PrerequisiteProblem.DuplicateInGroup, problem);
    }

    [Fact]
    public void SameSkillInTwoGroupsIsAllowed()
    {
        var problem = PrerequisiteGroups.FindStructuralProblem(SkillX, [[SkillY, SkillZ], [SkillY, SkillW]]);

        Assert.Equal(PrerequisiteProblem.None, problem);
    }

    [Fact]
    public void ReferencedListsEachEntryOnce()
    {
        var referenced = PrerequisiteGroups.Referenced([[SkillY, SkillZ], [SkillY]]);

        Assert.Equal(new HashSet<Guid> { SkillY, SkillZ }, referenced);
    }

    [Fact]
    public void DirectLoopIsDetected()
    {
        var existing = new Dictionary<Guid, IReadOnlyList<IReadOnlyList<Guid>>> { [SkillY] = [[SkillX]] };

        var createsLoop = PrerequisiteGroups.CreatesLoop(SkillX, [[SkillY]], Lookup(existing));

        Assert.True(createsLoop);
    }

    [Fact]
    public void IndirectLoopThroughAChoiceIsDetected()
    {
        var existing = new Dictionary<Guid, IReadOnlyList<IReadOnlyList<Guid>>>
        {
            [SkillY] = [[SkillZ, SkillW]],
            [SkillW] = [[SkillX]]
        };

        var createsLoop = PrerequisiteGroups.CreatesLoop(SkillX, [[SkillY]], Lookup(existing));

        Assert.True(createsLoop);
    }

    [Fact]
    public void SharedPrerequisiteWithoutLoopIsAccepted()
    {
        var existing = new Dictionary<Guid, IReadOnlyList<IReadOnlyList<Guid>>>
        {
            [SkillY] = [[SkillW]],
            [SkillZ] = [[SkillW]]
        };

        var createsLoop = PrerequisiteGroups.CreatesLoop(SkillX, [[SkillY], [SkillZ]], Lookup(existing));

        Assert.False(createsLoop);
    }

    [Fact]
    public void GroupsAreMetWhenEachGroupHasAnOwnedEntry()
    {
        var met = PrerequisiteGroups.AreMet([[SkillY], [SkillZ, SkillW]], new HashSet<Guid> { SkillY, SkillW });

        Assert.True(met);
    }

    [Fact]
    public void GroupsAreNotMetWhenOneGroupHasNoOwnedEntry()
    {
        var met = PrerequisiteGroups.AreMet([[SkillY], [SkillZ, SkillW]], new HashSet<Guid> { SkillY });

        Assert.False(met);
    }

    [Fact]
    public void RemovingTheLastOwnedEntryOfAGroupIsNeeded()
    {
        var needed = PrerequisiteGroups.NeedAnyOf([[SkillY, SkillZ]], new HashSet<Guid> { SkillY }, new HashSet<Guid>());

        Assert.True(needed);
    }

    [Fact]
    public void RemovingAnEntryOfAGroupWithAnotherOwnedEntryIsNotNeeded()
    {
        var needed = PrerequisiteGroups.NeedAnyOf([[SkillY, SkillZ]], new HashSet<Guid> { SkillY }, new HashSet<Guid> { SkillZ });

        Assert.False(needed);
    }

    [Fact]
    public void AGroupAlreadyUnmetIsNotNeededByAnUnrelatedRemoval()
    {
        var needed = PrerequisiteGroups.NeedAnyOf([[SkillZ]], new HashSet<Guid> { SkillY }, new HashSet<Guid>());

        Assert.False(needed);
    }

    private static Func<Guid, IReadOnlyList<IReadOnlyList<Guid>>> Lookup(
        Dictionary<Guid, IReadOnlyList<IReadOnlyList<Guid>>> existing) =>
        skillId => existing.TryGetValue(skillId, out var groups) ? groups : [];
}
