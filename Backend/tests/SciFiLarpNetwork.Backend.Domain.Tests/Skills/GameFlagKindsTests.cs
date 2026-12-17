using SciFiLarpNetwork.Backend.Domain.Skills;

namespace SciFiLarpNetwork.Backend.Tests.Domain.Skills;

public sealed class GameFlagKindsTests
{
    [Theory]
    [InlineData(GameFlag.ImprovesHacking)]
    [InlineData(GameFlag.ImprovesCybersecurity)]
    [InlineData(GameFlag.ImprovesMedicalChemistry)]
    [InlineData(GameFlag.ImprovesBiochemistry)]
    [InlineData(GameFlag.ImprovesItemCreation)]
    public void ImprovesFlagsAreImprovements(GameFlag flag)
    {
        Assert.True(flag.IsImprovement);
    }

    [Theory]
    [InlineData(GameFlag.AccessHacking)]
    [InlineData(GameFlag.AccessCybersecurity)]
    [InlineData(GameFlag.AccessMedicalChemistryLab)]
    [InlineData(GameFlag.AccessBiochemistryLab)]
    [InlineData(GameFlag.AccessTechnicalWorkbench)]
    [InlineData(GameFlag.GivesChemicalIdentification)]
    [InlineData(GameFlag.GivesToxinIdentification)]
    [InlineData(GameFlag.GivesExtraTalent)]
    public void AccessAndGivesFlagsAreNotImprovements(GameFlag flag)
    {
        Assert.False(flag.IsImprovement);
    }
}
