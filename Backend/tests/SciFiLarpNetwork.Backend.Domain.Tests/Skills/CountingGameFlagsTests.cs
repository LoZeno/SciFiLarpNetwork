using SciFiLarpNetwork.Backend.Domain.Skills;

namespace SciFiLarpNetwork.Backend.Tests.Domain.Skills;

public sealed class CountingGameFlagsTests
{
    public static TheoryData<GameFlag, GameFlag> ImprovementsWithTheirAccess => new()
    {
        { GameFlag.ImprovesHacking, GameFlag.AccessHacking },
        { GameFlag.ImprovesCybersecurity, GameFlag.AccessCybersecurity },
        { GameFlag.ImprovesMedicalChemistry, GameFlag.AccessMedicalChemistryLab },
        { GameFlag.ImprovesBiochemistry, GameFlag.AccessBiochemistryLab },
        { GameFlag.ImprovesItemCreation, GameFlag.AccessTechnicalWorkbench }
    };

    [Theory]
    [MemberData(nameof(ImprovementsWithTheirAccess))]
    public void ImprovementCountsWithItsOwnedAccessFlag(GameFlag improvement, GameFlag access) =>
        Assert.Contains(improvement, CountingGameFlags.Of([improvement, access], Waived()));

    [Theory]
    [MemberData(nameof(ImprovementsWithTheirAccess))]
    public void ImprovementCountsWithItsWaivedAccessFlag(GameFlag improvement, GameFlag access) =>
        Assert.Contains(improvement, CountingGameFlags.Of([improvement], Waived(access)));

    [Fact]
    public void ImprovementDoesNotCountAlone() =>
        Assert.Empty(CountingGameFlags.Of([GameFlag.ImprovesBiochemistry], Waived()));

    [Fact]
    public void ImprovementDoesNotCountWithAnotherAccessFlag() =>
        Assert.Equal(
            [GameFlag.AccessTechnicalWorkbench],
            CountingGameFlags.Of([GameFlag.ImprovesBiochemistry], Waived(GameFlag.AccessTechnicalWorkbench)));

    [Fact]
    public void WaivedAccessFlagCountsAsOwned() =>
        Assert.Equal([GameFlag.GivesMedicalAnalysis], CountingGameFlags.Of([], Waived(GameFlag.GivesMedicalAnalysis)));

    private static HashSet<GameFlag> Waived(params GameFlag[] flags) => [.. flags];
}
