using SciFiLarpNetwork.Backend.Domain.GameSettings;
using SciFiLarpNetwork.Backend.Domain.Workbenches;

namespace SciFiLarpNetwork.Backend.Tests.Domain.Workbenches;

public sealed class WorkbenchDefinitionTests
{
    [Fact]
    public void EveryWorkbenchHasItsDefinition() =>
        Assert.All(Enum.GetValues<Workbench>(), workbench =>
            Assert.Equal(workbench, WorkbenchDefinition.Of(workbench).Workbench));

    [Fact]
    public void BiochemistryLabHasItsOwnWaitTime() =>
        Assert.Equal(3, WorkbenchDefinition.BiochemistryLab.WaitSeconds(new WaitTimes(1, 2, 3, 4)));

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void BiochemistryLabHasItsOwnFailureSwitch(bool usesUp) =>
        Assert.Equal(usesUp, WorkbenchDefinition.BiochemistryLab.FailureUsesUpInputs(new FailureUsesUpInputs(!usesUp, usesUp, !usesUp)));
}
