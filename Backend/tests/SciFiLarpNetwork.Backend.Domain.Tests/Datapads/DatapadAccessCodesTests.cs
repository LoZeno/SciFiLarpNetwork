using SciFiLarpNetwork.Backend.Domain.Datapads;

namespace SciFiLarpNetwork.Backend.Tests.Domain.Datapads;

public sealed class DatapadAccessCodesTests
{
    [Theory]
    [InlineData("ABC123")]
    [InlineData("abc123")]
    [InlineData("  ZX81ZX81  ")]
    [InlineData("0123456789ABCDEF")]
    public void SixToSixteenLettersAndDigitsAreValid(string code)
    {
        Assert.True(DatapadAccessCodes.IsValid(code));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("ABC12")]
    [InlineData("0123456789ABCDEFG")]
    [InlineData("ABC-123")]
    [InlineData("ABC 123")]
    [InlineData("ÀBC123")]
    public void ShortLongOrOtherCharactersAreInvalid(string? code)
    {
        Assert.False(DatapadAccessCodes.IsValid(code));
    }

    [Fact]
    public void NormalizeTrimsAndUpperCases()
    {
        Assert.Equal("AB12CD", DatapadAccessCodes.Normalize(" ab12cd "));
    }

    [Fact]
    public void NewCodeIsValidAndHasTheNewCodeLength()
    {
        var code = DatapadAccessCodes.NewCode();

        Assert.Equal((true, DatapadAccessCodes.NewCodeLength), (DatapadAccessCodes.IsValid(code), code.Length));
    }

    [Fact]
    public void NewCodesDiffer()
    {
        Assert.Equal(20, Enumerable.Range(0, 20).Select(_ => DatapadAccessCodes.NewCode()).Distinct().Count());
    }
}
