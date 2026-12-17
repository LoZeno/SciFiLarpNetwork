using System.Text.Json;
using Marten;
using Microsoft.Extensions.DependencyInjection;
using SciFiLarpNetwork.Backend.Application.NetworkSignIn;
using SciFiLarpNetwork.Backend.Application.Players;
using SciFiLarpNetwork.Backend.Domain.Characters;
using SciFiLarpNetwork.Backend.Domain.Events.CharacterEvents;
using SciFiLarpNetwork.Backend.Domain.Events.CharacterSessionEvents;
using SciFiLarpNetwork.Backend.Domain.NetworkSignIn;
using SciFiLarpNetwork.Backend.Infrastructure.Players.PlayerDocuments;
using SciFiLarpNetwork.Backend.Tests.Integration.Api;

namespace SciFiLarpNetwork.Backend.Tests.Integration.NetworkSignIn;

/// <summary>The sessions opened with credentials, removing credentials, and what is stored about them (SPEC-45).</summary>
[Collection("NetworkSignIn database")]
public sealed class SignInCredentialsLifetimeTests(AdministratorAuthenticationFactory factory) : IAsyncLifetime
{
    private const string Password = "stardust-7"; // NOSONAR S2068: made-up password of a test character

    private readonly NetworkSignInTestData data = new(factory);
    private readonly Guid device = Guid.NewGuid();

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    private ICharacterService Characters => factory.Services.GetRequiredService<ICharacterService>();

    public async ValueTask InitializeAsync() => await factory.ResetAsync();

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;

    [Fact]
    public async Task PrintingTheCardAgainKeepsAPasswordSession()
    {
        var (network, kira) = await SetUpAsync();
        var signIn = await CreateAsync(network, kira);
        await data.Cards.PrintCodeAsync(kira.Event, kira.Character);

        Assert.NotNull(await data.Sessions.FindAsync(signIn.Token, device, Token));
    }

    [Fact]
    public async Task ReplacingCredentialsEndsTheSessionsOpenedWithThem()
    {
        var (network, kira) = await SetUpAsync();
        var signIn = await CreateAsync(network, kira);
        await data.CreateCredentialsAsync(Guid.NewGuid(), network, kira.Code, "kira", Password);

        Assert.Null(await data.Sessions.FindAsync(signIn.Token, device, Token));
    }

    [Fact]
    public async Task ReplacingCredentialsKeepsTheSessionsOpenedWithACard()
    {
        var (network, kira) = await SetUpAsync();
        var signIn = await data.SignInAsync(device, network, kira.Code);
        await data.CreateCredentialsAsync(Guid.NewGuid(), network, kira.Code, "kira", Password);

        Assert.NotNull(await data.Sessions.FindAsync(signIn.Token, device, Token));
    }

    [Fact]
    public async Task EndOfASessionWithRemovedCredentialsRecordsWhy()
    {
        var (network, kira) = await SetUpAsync();
        var signIn = await CreateAsync(network, kira);
        await RemoveAsync(kira);
        await data.Sessions.FindAsync(signIn.Token, device, Token);

        var ended = (await factory.LoadStreamEventsAsync(signIn.Session!.SessionId))
            .Select(item => item.Data).OfType<CharacterSessionEnded>().Single();

        Assert.Equal(CharacterSessionEndReason.CredentialsChanged, ended.Reason);
    }

    [Fact]
    public async Task RemovedCredentialsAreNotRecognised()
    {
        var (network, kira) = await SetUpAsync();
        await CreateAsync(network, kira);
        await RemoveAsync(kira);

        var result = await data.SignIn.SignInWithPasswordAsync(device, network, "kira", Password, Token);

        Assert.Equal(SignInRefusal.NotRecognised, result.Refusal);
    }

    [Fact]
    public async Task RemovingCredentialsDeletesThePasswordVerifier()
    {
        var (network, kira) = await SetUpAsync();
        await CreateAsync(network, kira);

        await RemoveAsync(kira);

        Assert.Null(await LoadSecretAsync(kira));
    }

    [Fact]
    public async Task CredentialsCanBeCreatedAgainAfterTheirRemoval()
    {
        var (network, kira) = await SetUpAsync();
        await CreateAsync(network, kira);
        await RemoveAsync(kira);

        var result = await data.CreateCredentialsAsync(device, network, kira.Code, "kira", Password);

        Assert.Equal(SignInCredentialsOutcome.Saved, result.Outcome);
    }

    [Fact]
    public async Task CredentialsOfAnArchivedCharacterCanBeRemoved()
    {
        var (network, kira) = await SetUpAsync();
        await CreateAsync(network, kira);
        await data.ChangeAsync(kira.Character, definition => definition with { Status = CharacterStatus.Retired });
        await Characters.ArchiveCharacterAsync(kira.Character.CharacterId, Token);

        var result = await RemoveAsync(kira);

        Assert.Equal((RosterOutcome.Succeeded, null), (result.Outcome, result.Value?.SignInUserName));
    }

    [Fact]
    public async Task RemovingCredentialsACharacterDoesNotHaveChangesNothing()
    {
        var (_, kira) = await SetUpAsync();

        var result = await RemoveAsync(kira);

        Assert.Equal((RosterOutcome.Succeeded, kira.Character.Version), (result.Outcome, result.Value?.Version));
    }

    [Fact]
    public async Task RemovingCredentialsOfAnUnknownCharacterIsNotFound()
    {
        var result = await Characters.RemoveCredentialsAsync(Guid.NewGuid(), Token);

        Assert.Equal(RosterOutcome.NotFound, result.Outcome);
    }

    [Fact]
    public async Task RemovalThatLosesARaceIsAConcurrentChange()
    {
        var (network, kira) = await SetUpAsync();
        await CreateAsync(network, kira);
        factory.NextCommit.ArmBeforeSaveOf<CharacterCredentialsRemoved>(() => CreateAsync(network, kira));

        var result = await RemoveAsync(kira);

        Assert.Equal(RosterOutcome.ConcurrentChange, result.Outcome);
    }

    [Fact]
    public async Task SamePasswordIsStoredWithADifferentSaltEachTime()
    {
        var (network, kira) = await SetUpAsync();
        await CreateAsync(network, kira);
        var first = (await LoadSecretAsync(kira))!.PasswordHash;
        await CreateAsync(network, kira);

        Assert.NotEqual(first, (await LoadSecretAsync(kira))!.PasswordHash);
    }

    [Fact]
    public async Task CreationIsAttributedToTheCharacter()
    {
        var (network, kira) = await SetUpAsync();
        await CreateAsync(network, kira);

        var created = (await factory.LoadStreamEventsAsync(kira.Character.CharacterId))
            .Single(item => item.Data is CharacterCredentialsCreated);

        Assert.Equal(kira.Character.CharacterId.ToString("D"), created.UserName);
    }

    [Fact]
    public async Task EventsAndLogsHoldNoSecret()
    {
        var (network, kira) = await SetUpAsync();
        var signIn = await CreateAsync(network, kira);
        var verifier = (await LoadSecretAsync(kira))!.PasswordHash;
        string[] secrets = [Password, verifier, kira.Code, kira.Code.Replace("-", ""), signIn.Token!];
        await using var query = factory.Services.GetRequiredService<IDocumentStore>().QuerySession();

        var written = string.Join('\n', (await query.Events.QueryAllRawEvents().ToListAsync(Token))
            .Select(item => JsonSerializer.Serialize(item.Data, item.Data.GetType()))
            .Concat(factory.LogMessages.Messages));

        Assert.DoesNotContain(secrets, secret => written.Contains(secret, StringComparison.OrdinalIgnoreCase));
    }

    private async Task<(Guid Network, SignedUpCharacter Kira)> SetUpAsync() =>
        (await data.DefaultNetworkAsync(), await data.SignedUpAsync());

    private async Task<NetworkSignInResult> CreateAsync(Guid network, SignedUpCharacter character) =>
        (await data.CreateCredentialsAsync(device, network, character.Code, "kira", Password)).SignIn!;

    private Task<RosterResult<CharacterSummary>> RemoveAsync(SignedUpCharacter character) =>
        Characters.RemoveCredentialsAsync(character.Character.CharacterId, Token);

    private async Task<CharacterPasswordDocument?> LoadSecretAsync(SignedUpCharacter character)
    {
        await using var query = factory.Services.GetRequiredService<IDocumentStore>().QuerySession();
        return await query.LoadAsync<CharacterPasswordDocument>(character.Character.CharacterId, Token);
    }
}
