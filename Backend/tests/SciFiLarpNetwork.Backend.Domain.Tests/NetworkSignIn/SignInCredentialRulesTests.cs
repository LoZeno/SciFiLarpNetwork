using SciFiLarpNetwork.Backend.Domain.NetworkSignIn;

namespace SciFiLarpNetwork.Backend.Tests.Domain.NetworkSignIn;

public sealed class SignInCredentialRulesTests
{
    [Theory]
    [InlineData("abc")]
    [InlineData("  abc  ")]
    [InlineData("K'tar Vos")]
    [InlineData("Żółć-77")]
    [InlineData("12345678901234567890123456789012")]
    public void UserNameOfVisibleCharactersIsValid(string userName)
    {
        Assert.True(SignInCredentialRules.IsValidUserName(userName));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData(" ab ")]
    [InlineData("123456789012345678901234567890123")]
    [InlineData("ki\tra")]
    [InlineData("ki\0ra")]
    [InlineData("ki\u200Bra")]
    [InlineData("ki\u2028ra")]
    [InlineData("ki\u034Fra")]
    [InlineData("ki\u115Fra")]
    [InlineData("ki\u1160ra")]
    [InlineData("ki\u17B4ra")]
    [InlineData("ki\u17B5ra")]
    [InlineData("ki\u180Bra")]
    [InlineData("ki\u180Fra")]
    [InlineData("ki\u2800ra")]
    [InlineData("ki\u3164ra")]
    [InlineData("ki\uFE00ra")]
    [InlineData("ki\uFE0Fra")]
    [InlineData("ki\uFFA0ra")]
    [InlineData("ki\U000E0100ra")]
    [InlineData("ki\U000E01EFra")]
    public void UserNameOfTheWrongLengthOrWithAnInvisibleCharacterIsInvalid(string? userName)
    {
        Assert.False(SignInCredentialRules.IsValidUserName(userName));
    }

    [Fact]
    public void UserNameWithHalfASurrogatePairIsInvalid()
    {
        Assert.False(SignInCredentialRules.IsValidUserName("kira" + '\uD83D'));
    }

    [Theory]
    [InlineData(7, false)]
    [InlineData(8, true)]
    [InlineData(128, true)]
    [InlineData(129, false)]
    public void PasswordHas8To128Characters(int length, bool expected)
    {
        Assert.Equal(expected, SignInCredentialRules.IsValidPassword(new string('x', length)));
    }

    [Theory]
    [InlineData(" kira ")]
    [InlineData("KIRA")]
    [InlineData("ｋｉｒａ")]
    public void SpellingsOfTheSameUserNameNormalizeToOneForm(string userName)
    {
        Assert.Equal("KIRA", SignInCredentialRules.NormalizeUserName(userName));
    }
}
