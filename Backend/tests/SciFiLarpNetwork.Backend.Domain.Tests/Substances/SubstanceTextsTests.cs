using SciFiLarpNetwork.Backend.Domain.Substances;

namespace SciFiLarpNetwork.Backend.Tests.Domain.Substances;

public sealed class SubstanceTextsTests
{
    [Theory]
    [InlineData(0, true)]
    [InlineData(SubstanceTexts.MaximumEfficacy, true)]
    [InlineData(-1, false)]
    [InlineData(SubstanceTexts.MaximumEfficacy + 1, false)]
    public void EfficacyIsAWholeNumberFromZeroToTheMaximum(int efficacy, bool isValid)
    {
        Assert.Equal(isValid, SubstanceTexts.IsValidEfficacy(efficacy));
    }

    [Theory]
    [InlineData(SubstanceUseMode.Inert, true)]
    [InlineData(SubstanceUseMode.Injection, true)]
    [InlineData((SubstanceUseMode)99, false)]
    public void UseModeMustBeOneOfTheFixedList(SubstanceUseMode useMode, bool isValid)
    {
        Assert.Equal(isValid, SubstanceTexts.IsValidUseMode(useMode));
    }

    [Theory]
    [InlineData(SubstanceRole.Ingredient, true)]
    [InlineData(SubstanceRole.Drug, true)]
    [InlineData((SubstanceRole)99, false)]
    public void RoleMustBeOneOfTheFixedFour(SubstanceRole role, bool isValid)
    {
        Assert.Equal(isValid, SubstanceTexts.IsValidRole(role));
    }
}
