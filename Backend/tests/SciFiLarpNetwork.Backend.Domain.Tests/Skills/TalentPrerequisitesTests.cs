using SciFiLarpNetwork.Backend.Domain.Skills;

namespace SciFiLarpNetwork.Backend.Tests.Domain.Skills;

public sealed class TalentPrerequisitesTests
{
    private static readonly Guid Human = Guid.NewGuid();
    private static readonly Guid Soldier = Guid.NewGuid();
    private static readonly Guid Piloting = Guid.NewGuid();

    private static readonly TalentPrerequisites Prerequisites = new([Human], [Soldier], [[Piloting]]);

    [Fact]
    public void NoPrerequisitesAreMetByAnyCharacter()
    {
        var met = TalentPrerequisites.None.AreMetBy(null, null, new HashSet<Guid>());

        Assert.True(met);
    }

    [Fact]
    public void EveryPrerequisiteMetIsAccepted()
    {
        var met = Prerequisites.AreMetBy(Human, Soldier, new HashSet<Guid> { Piloting });

        Assert.True(met);
    }

    [Fact]
    public void AnotherSpeciesDoesNotMeetTheSpeciesPrerequisite()
    {
        var met = Prerequisites.AreMetBy(Guid.NewGuid(), Soldier, new HashSet<Guid> { Piloting });

        Assert.False(met);
    }

    [Fact]
    public void NoCharacterTypeDoesNotMeetTheCharacterTypePrerequisite()
    {
        var met = Prerequisites.AreMetBy(Human, null, new HashSet<Guid> { Piloting });

        Assert.False(met);
    }

    [Fact]
    public void AMissingTalentDoesNotMeetTheTalentPrerequisite()
    {
        var met = Prerequisites.AreMetBy(Human, Soldier, new HashSet<Guid>());

        Assert.False(met);
    }
}
