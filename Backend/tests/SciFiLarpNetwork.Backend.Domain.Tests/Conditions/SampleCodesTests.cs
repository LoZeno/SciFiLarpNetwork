using SciFiLarpNetwork.Backend.Domain.Conditions;

namespace SciFiLarpNetwork.Backend.Tests.Domain.Conditions;

public sealed class SampleCodesTests
{
    [Theory]
    [InlineData("XK4")]
    [InlineData("xk42")]
    [InlineData("  XK42  ")]
    [InlineData("0123456789ABCDEF")]
    public void ThreeToSixteenLettersAndDigitsAreValid(string code) => Assert.True(SampleCodes.IsValid(code));

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("XK")]
    [InlineData("0123456789ABCDEFG")]
    [InlineData("XK-42")]
    [InlineData("XK 42")]
    [InlineData("ÀK42")]
    public void ShortLongOrOtherCharactersAreInvalid(string? code) => Assert.False(SampleCodes.IsValid(code));

    [Fact]
    public void NormalizeTrimsAndUpperCases() => Assert.Equal("XK42", SampleCodes.Normalize(" xk42 "));
}
