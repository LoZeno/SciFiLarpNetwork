using SciFiLarpNetwork.Backend.Domain.GameSettings;
using SciFiLarpNetwork.Backend.Domain.Skills;

namespace SciFiLarpNetwork.Backend.Tests.Domain.GameSettings;

public sealed class OpenToEveryoneTests
{
    public static TheoryData<OpenToEveryone, GameFlag> EachSwitch => new()
    {
        { OpenToEveryone.Default with { SubstanceIdentification = true }, GameFlag.GivesChemicalIdentification },
        { OpenToEveryone.Default with { ToxinIdentification = true }, GameFlag.GivesToxinIdentification },
        { OpenToEveryone.Default with { MedicalAnalysis = true }, GameFlag.GivesMedicalAnalysis },
        { OpenToEveryone.Default with { MedicalChemistryLab = true }, GameFlag.AccessMedicalChemistryLab },
        { OpenToEveryone.Default with { BiochemistryLab = true }, GameFlag.AccessBiochemistryLab },
        { OpenToEveryone.Default with { TechnicalWorkbench = true }, GameFlag.AccessTechnicalWorkbench }
    };

    [Fact]
    public void NothingIsWaivedByDefault() => Assert.Empty(OpenToEveryone.Default.WaivedAccessFlags());

    [Theory]
    [MemberData(nameof(EachSwitch))]
    public void SwitchWaivesOnlyItsOwnAccessFlag(OpenToEveryone open, GameFlag waived) =>
        Assert.Equal([waived], open.WaivedAccessFlags());
}
