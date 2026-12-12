using SciFiLarpNetwork.Backend.Domain.NetworkSignIn;

namespace SciFiLarpNetwork.Backend.Tests.Domain.NetworkSignIn;

public sealed class NetworkSignInRulesTests
{
    private static readonly Guid Network = Guid.NewGuid();
    private static readonly Guid OtherNetwork = Guid.NewGuid();

    private static readonly SignInCandidate Allowed = new(true, true, true, new HashSet<Guid> { Network });

    [Fact]
    public void ActiveRegisteredCharacterWithTheNetworkMaySignIn()
    {
        Assert.Null(NetworkSignInRules.Check(Allowed, Network));
    }

    [Fact]
    public void CredentialsThatNameNoCharacterAreNotRecognised()
    {
        Assert.Equal(SignInRefusal.NotRecognised, NetworkSignInRules.Check(null, Network));
    }

    [Fact]
    public void InactiveCharacterIsRefused()
    {
        Assert.Equal(SignInRefusal.NotActive, NetworkSignInRules.Check(Allowed with { CharacterActive = false }, Network));
    }

    [Fact]
    public void CharacterOfAnInactivePlayerIsRefused()
    {
        Assert.Equal(SignInRefusal.NotActive, NetworkSignInRules.Check(Allowed with { PlayerActive = false }, Network));
    }

    [Fact]
    public void CharacterNotRegisteredTodayIsRefused()
    {
        Assert.Equal(SignInRefusal.NotRegisteredToday,
            NetworkSignInRules.Check(Allowed with { RegisteredToday = false }, Network));
    }

    [Fact]
    public void CharacterWithoutTheNetworkIsRefused()
    {
        Assert.Equal(SignInRefusal.NetworkNotAllowed, NetworkSignInRules.Check(Allowed, OtherNetwork));
    }

    [Fact]
    public void NotActiveIsShownBeforeNotRegisteredToday()
    {
        Assert.Equal(SignInRefusal.NotActive,
            NetworkSignInRules.Check(Allowed with { CharacterActive = false, RegisteredToday = false }, Network));
    }

    [Fact]
    public void NotRegisteredTodayIsShownBeforeTheWrongNetwork()
    {
        Assert.Equal(SignInRefusal.NotRegisteredToday,
            NetworkSignInRules.Check(Allowed with { RegisteredToday = false }, OtherNetwork));
    }
}
