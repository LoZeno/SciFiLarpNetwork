using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using SciFiLarpNetwork.Backend.Application.NetworkSignIn;
using SciFiLarpNetwork.Backend.Application.Players;
using SciFiLarpNetwork.Backend.Domain.Characters;
using SciFiLarpNetwork.Backend.Domain.Events.CharacterEvents;
using SciFiLarpNetwork.Backend.Domain.NetworkSignIn;
using SciFiLarpNetwork.Backend.Tests.Integration.Api;

namespace SciFiLarpNetwork.Backend.Tests.Integration.NetworkSignIn;

/// <summary>Creating, replacing, removing, and signing in with a character's own credentials (SPEC-45).</summary>
[Collection("NetworkSignIn database")]
public sealed class SignInCredentialsServiceTests(AdministratorAuthenticationFactory factory) : IAsyncLifetime
{
    private const string Password = "stardust-7"; // NOSONAR S2068: made-up password of a test character

    private readonly NetworkSignInTestData data = new(factory);
    private readonly Guid device = Guid.NewGuid();

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    private ICharacterService Characters => factory.Services.GetRequiredService<ICharacterService>();

    public async ValueTask InitializeAsync() => await factory.ResetAsync();

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;

    [Fact]
    public async Task CreatingCredentialsSignsTheCharacterIn()
    {
        var (network, kira) = await SetUpAsync();

        var result = await CreateAsync(network, kira.Code, "kira");

        Assert.Equal(kira.Character.CharacterId, result.SignIn?.Session?.CharacterId);
    }

    [Fact]
    public async Task CharacterShowsItsTrimmedUserName()
    {
        var (network, kira) = await SetUpAsync();

        await CreateAsync(network, kira.Code, "  Kira Vos ");

        Assert.Equal("Kira Vos", (await Characters.GetCharacterAsync(kira.Character.CharacterId, Token))!.SignInUserName);
    }

    [Theory]
    [InlineData("kira")]
    [InlineData(" KIRA ")]
    [InlineData("ｋｉｒａ")]
    public async Task UserNameIsAcceptedInAnyCaseAndForm(string typed)
    {
        var (network, kira) = await SetUpAsync();
        await CreateAsync(network, kira.Code, "Kira");

        Assert.Null((await SignInAsync(network, typed)).Refusal);
    }

    [Theory]
    [InlineData("kira", "Stardust-7")]
    [InlineData("vos", Password)]
    [InlineData("kira", "")]
    [InlineData("ki\0ra", Password)]
    public async Task WrongUserNameOrPasswordIsNotRecognised(string userName, string password)
    {
        var (network, kira) = await SetUpAsync();
        await CreateAsync(network, kira.Code, "kira");

        Assert.Equal(SignInRefusal.NotRecognised, (await SignInAsync(network, userName, password)).Refusal);
    }

    /// <summary>The password check is the slow part, so skipping it would show by the time taken which usernames exist.</summary>
    [Theory]
    [InlineData("kira")]
    [InlineData("vos")]
    public async Task KnownAndUnknownUserNamesBothTakeOnePasswordCheck(string userName)
    {
        var (network, kira) = await SetUpAsync();
        await CreateAsync(network, kira.Code, "kira");
        var before = factory.PasswordChecks.Verifications;

        await SignInAsync(network, userName, "wrong-password");

        Assert.Equal(1, factory.PasswordChecks.Verifications - before);
    }

    [Fact]
    public async Task PublicQrIdentifierIsNotAnAccessCode()
    {
        var (network, kira) = await SetUpAsync();

        var result = await CreateAsync(network, kira.Character.QrIdentifier, "kira");

        Assert.Equal(SignInCredentialsOutcome.AccessCodeNotRecognised, result.Outcome);
    }

    [Fact]
    public async Task ReplacedAccessCodeCreatesNoCredentials()
    {
        var (network, kira) = await SetUpAsync();
        await data.Cards.PrintCodeAsync(kira.Event, kira.Character);

        var result = await CreateAsync(network, kira.Code, "kira");

        Assert.Equal(SignInCredentialsOutcome.AccessCodeNotRecognised, result.Outcome);
    }

    [Fact]
    public async Task AccessCodeOfAnEventWithoutAGameDayTodayCreatesNoCredentials()
    {
        var (network, kira) = await SetUpAsync();
        data.SetLocalNow(NetworkSignInTestData.On(10, 12));

        var result = await CreateAsync(network, kira.Code, "kira");

        Assert.Equal(SignInCredentialsOutcome.AccessCodeNotRecognised, result.Outcome);
    }

    [Theory]
    [InlineData("ki", Password, SignInCredentialsOutcome.InvalidUserName)]
    [InlineData("kira", "short-7", SignInCredentialsOutcome.InvalidPassword)]
    public async Task InvalidCredentialsAreNotSaved(string userName, string password, SignInCredentialsOutcome expected)
    {
        var (network, kira) = await SetUpAsync();

        Assert.Equal(expected, (await CreateAsync(network, kira.Code, userName, password)).Outcome);
    }

    [Fact]
    public async Task UserNameOfAnotherCharacterIsRefusedInAnyCase()
    {
        var (network, kira) = await SetUpAsync();
        await CreateAsync(network, kira.Code, "kira");
        var vosCode = await AnotherCodeAsync(kira, "Vos");

        Assert.Equal(SignInCredentialsOutcome.UserNameAlreadyUsed, (await CreateAsync(network, vosCode, "KIRA")).Outcome);
    }

    [Fact]
    public async Task UserNameClaimedAtTheSameMomentIsRefused()
    {
        var (network, kira) = await SetUpAsync();
        var vosCode = await AnotherCodeAsync(kira, "Vos");
        factory.NextCommit.ArmBeforeSaveOf<CharacterCredentialsCreated>(() => CreateAsync(network, vosCode, "kira"));

        Assert.Equal(SignInCredentialsOutcome.UserNameAlreadyUsed, (await CreateAsync(network, kira.Code, "kira")).Outcome);
    }

    [Fact]
    public async Task CharacterChangedAtTheSameMomentIsAConcurrentChange()
    {
        var (network, kira) = await SetUpAsync();
        factory.NextCommit.ArmBeforeSaveOf<CharacterCredentialsCreated>(() => CreateAsync(network, kira.Code, "first"));

        Assert.Equal(SignInCredentialsOutcome.ConcurrentChange, (await CreateAsync(network, kira.Code, "second")).Outcome);
    }

    [Fact]
    public async Task CardPrintedAgainAtTheSameMomentIsAConcurrentChange()
    {
        var (network, kira) = await SetUpAsync();
        factory.NextCommit.ArmBeforeSaveOf<CharacterCredentialsCreated>(() =>
            data.Cards.PrintCodeAsync(kira.Event, kira.Character));

        Assert.Equal(SignInCredentialsOutcome.ConcurrentChange, (await CreateAsync(network, kira.Code, "kira")).Outcome);
    }

    [Fact]
    public async Task DatabaseFailureIsReportedAsNotSaved()
    {
        var (network, kira) = await SetUpAsync();
        factory.NextCommit.FailNextSaveOf<CharacterCredentialsCreated>(
            new NpgsqlException("The test made the database fail."));

        Assert.Equal(SignInCredentialsOutcome.NotSaved, (await CreateAsync(network, kira.Code, "kira")).Outcome);
    }

    [Theory]
    [InlineData("kira", Password)]
    [InlineData("kira", "new-password")]
    [InlineData("ghost", Password)]
    public async Task CreatingCredentialsAgainStopsTheOldOnes(string userName, string password)
    {
        var (network, kira) = await SetUpAsync();
        await CreateAsync(network, kira.Code, "kira");
        await CreateAsync(network, kira.Code, "ghost", "new-password");

        Assert.Equal(SignInRefusal.NotRecognised, (await SignInAsync(network, userName, password)).Refusal);
    }

    [Fact]
    public async Task CharacterCanKeepItsUserNameWithANewPassword()
    {
        var (network, kira) = await SetUpAsync();
        await CreateAsync(network, kira.Code, "kira");

        await CreateAsync(network, kira.Code, "kira", "new-password");

        Assert.Null((await SignInAsync(network, "kira", "new-password")).Refusal);
    }

    [Fact]
    public async Task ReplacedUserNameCanBeUsedByAnotherCharacter()
    {
        var (network, kira) = await SetUpAsync();
        await CreateAsync(network, kira.Code, "kira");
        await CreateAsync(network, kira.Code, "ghost");
        var vosCode = await AnotherCodeAsync(kira, "Vos");

        Assert.Equal(SignInCredentialsOutcome.Saved, (await CreateAsync(network, vosCode, "kira")).Outcome);
    }

    [Fact]
    public async Task CredentialsAreSavedWhenSigningInIsRefused()
    {
        var (network, kira) = await SetUpAsync();
        await data.ChangeAsync(kira.Character, definition => definition with { Status = CharacterStatus.Retired });

        var result = await CreateAsync(network, kira.Code, "kira");

        Assert.Equal((SignInCredentialsOutcome.Saved, SignInRefusal.NotActive), (result.Outcome, result.SignIn?.Refusal));
    }

    [Fact]
    public async Task CharacterNotRegisteredTodayIsRefused()
    {
        var network = await data.DefaultNetworkAsync();
        var kira = await data.SignedUpAsync("Kira", 1);
        await CreateAsync(network, kira.Code, "kira");

        Assert.Equal(SignInRefusal.NotRegisteredToday, (await SignInAsync(network, "kira")).Refusal);
    }

    [Fact]
    public async Task CharacterWithoutTheNetworkIsRefused()
    {
        var (network, kira) = await SetUpAsync();
        var group = await data.NetworkAsync("group");
        await CreateAsync(network, kira.Code, "kira");

        Assert.Equal(SignInRefusal.NetworkNotAllowed, (await SignInAsync(group, "kira")).Refusal);
    }

    [Fact]
    public async Task CredentialsWorkOnANetworkTheCharacterGetsLater()
    {
        var (network, kira) = await SetUpAsync();
        await CreateAsync(network, kira.Code, "kira");
        var group = await data.NetworkAsync("group");
        await data.ChangeAsync(kira.Character, definition => definition with { NetworkIds = [group] });

        Assert.Null((await SignInAsync(group, "kira")).Refusal);
    }

    [Fact]
    public async Task CredentialsWorkAtALaterEventWithoutAPrintedCard()
    {
        var (network, kira) = await SetUpAsync();
        await CreateAsync(network, kira.Code, "kira");
        await data.OpenLaterEventAsync(kira.Character);

        Assert.Null((await SignInAsync(network, "kira")).Refusal);
    }

    private async Task<(Guid Network, SignedUpCharacter Kira)> SetUpAsync() =>
        (await data.DefaultNetworkAsync(), await data.SignedUpAsync());

    /// <returns>The access code of another character registered for the same event.</returns>
    private async Task<string> AnotherCodeAsync(SignedUpCharacter first, string name) =>
        await data.Cards.PrintCodeAsync(first.Event, await data.Cards.RegisteredAsync(first.Event, name));

    private Task<SignInCredentialsResult> CreateAsync(
        Guid network, string code, string userName, string password = Password) =>
        data.CreateCredentialsAsync(device, network, code, userName, password);

    private Task<NetworkSignInResult> SignInAsync(Guid network, string userName, string password = Password) =>
        data.SignIn.SignInWithPasswordAsync(device, network, userName, password, Token);
}
