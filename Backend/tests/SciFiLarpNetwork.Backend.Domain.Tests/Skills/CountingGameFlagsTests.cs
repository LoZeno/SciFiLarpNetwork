using SciFiLarpNetwork.Backend.Domain.Skills;

namespace SciFiLarpNetwork.Backend.Tests.Domain.Skills;

public sealed class CountingGameFlagsTests
{
    public static TheoryData<GameFlag, GameFlag> FlagsWithTheirAccess => new()
    {
        { GameFlag.ImprovesHacking, GameFlag.AccessHacking },
        { GameFlag.ImprovesCybersecurity, GameFlag.AccessCybersecurity },
        { GameFlag.ImprovesMedicalChemistry, GameFlag.AccessMedicalChemistryLab },
        { GameFlag.ImprovesBiochemistry, GameFlag.AccessBiochemistryLab },
        { GameFlag.ImprovesItemCreation, GameFlag.AccessTechnicalWorkbench },
        { GameFlag.GivesRemoteHacking, GameFlag.AccessHacking }
    };

    [Theory]
    [MemberData(nameof(FlagsWithTheirAccess))]
    public void FlagCountsWithItsOwnedAccessFlag(GameFlag flag, GameFlag access) =>
        Assert.Contains(flag, CountingGameFlags.Of([flag, access], Waived()));

    [Theory]
    [MemberData(nameof(FlagsWithTheirAccess))]
    public void FlagCountsWithItsWaivedAccessFlag(GameFlag flag, GameFlag access) =>
        Assert.Contains(flag, CountingGameFlags.Of([flag], Waived(access)));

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
