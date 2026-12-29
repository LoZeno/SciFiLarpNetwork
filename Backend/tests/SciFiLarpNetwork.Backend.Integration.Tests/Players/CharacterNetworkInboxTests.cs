using Microsoft.Extensions.DependencyInjection;
using SciFiLarpNetwork.Backend.Application.Networks;
using SciFiLarpNetwork.Backend.Application.Players;
using SciFiLarpNetwork.Backend.Domain.Characters;
using SciFiLarpNetwork.Backend.Domain.Networks;
using SciFiLarpNetwork.Backend.Domain.Players;
using SciFiLarpNetwork.Backend.Tests.Integration.Api;

namespace SciFiLarpNetwork.Backend.Tests.Integration.Players;

[Collection("Players database")]
public sealed class CharacterNetworkInboxTests(AdministratorAuthenticationFactory factory) : IAsyncLifetime
{
    private IPlayerService Players => factory.Services.GetRequiredService<IPlayerService>();

    private ICharacterService Characters => factory.Services.GetRequiredService<ICharacterService>();

    private INetworkService Networks => factory.Services.GetRequiredService<INetworkService>();

    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    public async ValueTask InitializeAsync() => await factory.ResetAsync();

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;

    [Theory]
    [InlineData(PlayerType.NonPlayer)]
    [InlineData(PlayerType.GameMaster)]
    [InlineData(PlayerType.Senior)]
    public async Task NewCharacterOfAnyOtherPlayerTypeIsAnNpc(PlayerType type)
    {
        var player = await CreatePlayerAsync(type);

        var character = await CreateAsync(player, CharacterDefinitions.Named("Kira"));

        Assert.Equal(CharacterKind.Npc, character.Kind);
    }

    [Fact]
    public async Task NewCharacterOfAPlayerIsAPc()
    {
        var player = await CreatePlayerAsync(PlayerType.Player);

        var character = await CreateAsync(player, CharacterDefinitions.Named("Kira"));

        Assert.Equal(CharacterKind.Pc, character.Kind);
    }

    [Fact]
    public async Task KindCanBeChanged()
    {
        var character = await CreateAsync(await CreatePlayerAsync(), CharacterDefinitions.Named("Kira"));

        var result = await UpdateAsync(character, CharacterDefinitions.From(character) with { Kind = CharacterKind.Npc });

        Assert.Equal(CharacterKind.Npc, result.Value!.Kind);
    }

    [Fact]
    public async Task PcCannotLoseTheDefaultNetwork()
    {
        var character = await CreateAsync(await CreatePlayerAsync(), CharacterDefinitions.Named("Kira"));

        var result = await UpdateAsync(character,
            CharacterDefinitions.From(character) with { Kind = null, HasDefaultNetwork = false });

        Assert.Equal(RosterOutcome.DefaultNetworkRequired, result.Outcome);
    }

    [Fact]
    public async Task NpcCanLoseTheDefaultNetwork()
    {
        var character = await CreateAsync(await CreatePlayerAsync(PlayerType.NonPlayer), CharacterDefinitions.Named("Kira"));

        var result = await UpdateAsync(character, CharacterDefinitions.From(character) with { HasDefaultNetwork = false });

        Assert.False(result.Value!.HasDefaultNetwork);
    }

    [Fact]
    public async Task NpcStaysWithoutTheDefaultNetworkAfterTheDefaultMoves()
    {
        await MakeDefaultAsync(await CreateNetworkAsync("core"));
        var character = await CreateAsync(await CreatePlayerAsync(PlayerType.NonPlayer),
            CharacterDefinitions.Named("Kira") with { HasDefaultNetwork = false });

        await MakeDefaultAsync(await CreateNetworkAsync("next"));

        Assert.False((await GetAsync(character)).HasDefaultNetwork);
    }

    [Fact]
    public async Task CharacterCanHaveSeveralNonDefaultNetworks()
    {
        var rim = await CreateNetworkAsync("rim");
        var belt = await CreateNetworkAsync("belt");

        var character = await CreateAsync(await CreatePlayerAsync(),
            CharacterDefinitions.Named("Kira") with { NetworkIds = [rim.NetworkId, belt.NetworkId] });

        Assert.Equal([rim.NetworkId, belt.NetworkId], character.NetworkIds);
    }

    [Fact]
    public async Task OpenInboxIsCreatedWithTheNormalizedName()
    {
        var rim = await CreateNetworkAsync("rim");

        var character = await CreateAsync(await CreatePlayerAsync(),
            CharacterDefinitions.Named("Kira") with { NetworkIds = [rim.NetworkId], Inboxes = [Open(rim, " Vex-Tarn ")] });

        Assert.Equal([(rim.NetworkId, "vex-tarn", true)], Inboxes(character));
    }

    [Fact]
    public async Task InboxOnTheDefaultNetworkCanBeOpened()
    {
        var core = await CreateNetworkAsync("core");
        await MakeDefaultAsync(core);

        var character = await CreateAsync(await CreatePlayerAsync(),
            CharacterDefinitions.Named("Kira") with { Inboxes = [Open(core, "kira")] });

        Assert.Equal([(core.NetworkId, "kira", true)], Inboxes(character));
    }

    [Fact]
    public async Task InboxInANetworkTheCharacterDoesNotHaveIsRejected()
    {
        var rim = await CreateNetworkAsync("rim");

        var result = await Characters.CreateCharacterAsync((await CreatePlayerAsync()).PlayerId,
            CharacterDefinitions.Named("Kira") with { Inboxes = [Open(rim, "kira")] }, Cancellation);

        Assert.Equal(RosterOutcome.InboxNetworkNotHeld, result.Outcome);
    }

    [Fact]
    public async Task InboxNameIsUniqueWithinANetwork()
    {
        var rim = await CreateNetworkAsync("rim");
        var player = await CreatePlayerAsync();
        await CreateAsync(player, CharacterDefinitions.Named("Kira") with { NetworkIds = [rim.NetworkId], Inboxes = [Open(rim, "kira")] });

        var result = await Characters.CreateCharacterAsync(player.PlayerId,
            CharacterDefinitions.Named("Vex") with { NetworkIds = [rim.NetworkId], Inboxes = [Open(rim, "KIRA")] }, Cancellation);

        Assert.Equal(RosterOutcome.InboxNameAlreadyUsed, result.Outcome);
    }

    [Fact]
    public async Task SameInboxNameCanBeUsedInDifferentNetworks()
    {
        var rim = await CreateNetworkAsync("rim");
        var belt = await CreateNetworkAsync("belt");
        var player = await CreatePlayerAsync();
        await CreateAsync(player, CharacterDefinitions.Named("Kira") with { NetworkIds = [rim.NetworkId], Inboxes = [Open(rim, "kira")] });

        var result = await Characters.CreateCharacterAsync(player.PlayerId,
            CharacterDefinitions.Named("Vex") with { NetworkIds = [belt.NetworkId], Inboxes = [Open(belt, "kira")] }, Cancellation);

        Assert.Equal(RosterOutcome.Succeeded, result.Outcome);
    }

    [Fact]
    public async Task UntickingClosesTheInboxAndKeepsItsName()
    {
        var rim = await CreateNetworkAsync("rim");
        var character = await CreateWithInboxAsync(rim, "kira");

        var result = await UpdateAsync(character,
            CharacterDefinitions.From(character) with { Inboxes = [new InboxInput(rim.NetworkId, false, "kira")] });

        Assert.Equal([(rim.NetworkId, "kira", false)], Inboxes(result.Value!));
    }

    [Fact]
    public async Task TickingAgainReopensTheSameInbox()
    {
        var rim = await CreateNetworkAsync("rim");
        var character = await CreateWithInboxAsync(rim, "kira");
        var inboxId = character.Inboxes.Single().InboxId;
        var closed = (await UpdateAsync(character,
            CharacterDefinitions.From(character) with { Inboxes = [new InboxInput(rim.NetworkId, false, "kira")] })).Value!;

        var reopened = await UpdateAsync(closed, CharacterDefinitions.From(closed) with { Inboxes = [Open(rim, "kira")] });

        Assert.Equal([new InboxSummary(inboxId, rim.NetworkId, "kira", true, 0)], reopened.Value!.Inboxes);
    }

    [Fact]
    public async Task RemovingTheNetworkClosesItsInbox()
    {
        var rim = await CreateNetworkAsync("rim");
        var character = await CreateWithInboxAsync(rim, "kira");

        var result = await UpdateAsync(character, CharacterDefinitions.From(character) with { NetworkIds = [], Inboxes = [] });

        Assert.Equal([(rim.NetworkId, "kira", false)], Inboxes(result.Value!));
    }

    [Fact]
    public async Task ClosedInboxKeepsItsNameReserved()
    {
        var rim = await CreateNetworkAsync("rim");
        var character = await CreateWithInboxAsync(rim, "kira");
        await UpdateAsync(character, CharacterDefinitions.From(character) with { NetworkIds = [], Inboxes = [] });

        var result = await Characters.CreateCharacterAsync(character.PlayerId,
            CharacterDefinitions.Named("Vex") with { NetworkIds = [rim.NetworkId], Inboxes = [Open(rim, "kira")] }, Cancellation);

        Assert.Equal(RosterOutcome.InboxNameAlreadyUsed, result.Outcome);
    }

    [Fact]
    public async Task InboxCanBeRenamed()
    {
        var rim = await CreateNetworkAsync("rim");
        var character = await CreateWithInboxAsync(rim, "kira");

        var result = await UpdateAsync(character, CharacterDefinitions.From(character) with { Inboxes = [Open(rim, "ghost")] });

        Assert.Equal([(rim.NetworkId, "ghost", true)], Inboxes(result.Value!));
    }

    [Fact]
    public async Task RenameFreesTheOldName()
    {
        var rim = await CreateNetworkAsync("rim");
        var character = await CreateWithInboxAsync(rim, "kira");
        await UpdateAsync(character, CharacterDefinitions.From(character) with { Inboxes = [Open(rim, "ghost")] });

        var result = await Characters.CreateCharacterAsync(character.PlayerId,
            CharacterDefinitions.Named("Vex") with { NetworkIds = [rim.NetworkId], Inboxes = [Open(rim, "kira")] }, Cancellation);

        Assert.Equal(RosterOutcome.Succeeded, result.Outcome);
    }

    [Fact]
    public async Task StaleNetworkEditIsRejected()
    {
        var rim = await CreateNetworkAsync("rim");
        var character = await CreateWithInboxAsync(rim, "kira");
        await UpdateAsync(character, CharacterDefinitions.From(character) with { Inboxes = [Open(rim, "ghost")] });

        var result = await UpdateAsync(character, CharacterDefinitions.From(character) with { Title = "Captain" });

        Assert.Equal(RosterOutcome.StaleVersion, result.Outcome);
    }

    [Fact]
    public async Task MakeDefaultKeepsTheOldDefaultOnCharactersWithAnOpenInboxInIt()
    {
        var core = await CreateNetworkAsync("core");
        await MakeDefaultAsync(core);
        var character = await CreateAsync(await CreatePlayerAsync(),
            CharacterDefinitions.Named("Kira") with { Inboxes = [Open(core, "kira")] });

        await MakeDefaultAsync(await CreateNetworkAsync("next"));

        var moved = await GetAsync(character);
        Assert.Equivalent(
            new { NetworkIds = new[] { core.NetworkId }, Inboxes = new[] { (core.NetworkId, "kira", true) } },
            new { moved.NetworkIds, Inboxes = Inboxes(moved) },
            strict: true);
    }

    [Fact]
    public async Task MakeDefaultLeavesCharactersWithoutAnOpenInboxInTheOldDefault()
    {
        var core = await CreateNetworkAsync("core");
        await MakeDefaultAsync(core);
        var character = await CreateAsync(await CreatePlayerAsync(), CharacterDefinitions.Named("Kira"));

        await MakeDefaultAsync(await CreateNetworkAsync("next"));

        Assert.Empty((await GetAsync(character)).NetworkIds);
    }

    [Fact]
    public async Task CountOfCharactersKeepingTheDefaultLeavesOutClosedInboxesAndStoredNetworks()
    {
        var rim = await CreateNetworkAsync("rim");
        var player = await CreatePlayerAsync();
        await CreateWithInboxAsync(rim, "stored", player);
        var core = await CreateNetworkAsync("core");
        await MakeDefaultAsync(core);
        await MakeDefaultAsync(rim);
        await CreateAsync(player, CharacterDefinitions.Named("Open") with { Inboxes = [Open(rim, "open")] });
        var closing = await CreateAsync(player, CharacterDefinitions.Named("Closed") with { Inboxes = [Open(rim, "closed")] });
        await UpdateAsync(closing, CharacterDefinitions.From(closing) with { Inboxes = [new InboxInput(rim.NetworkId, false, "closed")] });

        Assert.Equal(1, await Networks.CountCharactersKeepingDefaultNetworkAsync(Cancellation));
    }

    /// <summary>
    /// Opens default-network inboxes while the default moves. Whatever wins each race, no open inbox may end up in a
    /// network its character does not have.
    /// </summary>
    [Fact]
    public async Task OpeningADefaultInboxWhileTheDefaultMovesNeverLeavesAnOrphanedOpenInbox()
    {
        var player = await CreatePlayerAsync();
        for (var round = 0; round < 8; round++)
        {
            var current = await CreateNetworkAsync($"old{round}");
            await MakeDefaultAsync(current);
            var next = await CreateNetworkAsync($"new{round}");
            var character = await CreateAsync(player, CharacterDefinitions.Named($"Kira {round}"));

            await Task.WhenAll(
                Task.Run(() => Characters.UpdateCharacterAsync(character.CharacterId, character.Version,
                    CharacterDefinitions.From(character) with { Inboxes = [Open(current, $"kira{round}")] }, Cancellation), Cancellation),
                Task.Run(() => Networks.MakeDefaultNetworkAsync(next.NetworkId, Cancellation), Cancellation));

            var saved = await GetAsync(character);
            var defaultId = (await Networks.GetNetworksAsync(includeDisabled: true, Cancellation)).Single(network => network.IsDefault).NetworkId;
            var held = saved.NetworkIds.Append(defaultId).ToHashSet();
            Assert.All(saved.Inboxes.Where(inbox => inbox.IsOpen), inbox => Assert.Contains(inbox.NetworkId, held));
        }
    }

    private static InboxInput Open(NetworkSummary network, string name) => new(network.NetworkId, true, name);

    private static (Guid NetworkId, string Name, bool IsOpen)[] Inboxes(CharacterSummary character) =>
        [.. character.Inboxes.Select(inbox => (inbox.NetworkId, inbox.Name, inbox.IsOpen))];

    private async Task<CharacterSummary> CreateWithInboxAsync(NetworkSummary network, string name, PlayerSummary? player = null) =>
        await CreateAsync(player ?? await CreatePlayerAsync(),
            CharacterDefinitions.Named(name) with { NetworkIds = [network.NetworkId], Inboxes = [Open(network, name)] });

    private async Task<PlayerSummary> CreatePlayerAsync(PlayerType type = PlayerType.Player) =>
        (await Players.CreatePlayerAsync(new PlayerDefinition("Ann", null, null, null, type), Cancellation)).Value!;

    private async Task<NetworkSummary> CreateNetworkAsync(string code) =>
        (await Networks.CreateNetworkAsync(code, new NetworkDefinition(code, null, NetworkTheme.Blue), Cancellation)).Value!;

    private async Task MakeDefaultAsync(NetworkSummary network) =>
        Assert.Equal(NetworkOutcome.Succeeded, (await Networks.MakeDefaultNetworkAsync(network.NetworkId, Cancellation)).Outcome);

    private async Task<CharacterSummary> CreateAsync(PlayerSummary player, CharacterDefinition definition)
    {
        var result = await Characters.CreateCharacterAsync(player.PlayerId, definition, Cancellation);
        return result.Value ?? throw new InvalidOperationException(result.Outcome.ToString());
    }

    private Task<RosterResult<CharacterSummary>> UpdateAsync(CharacterSummary character, CharacterDefinition definition) =>
        Characters.UpdateCharacterAsync(character.CharacterId, character.Version, definition, Cancellation);

    private async Task<CharacterSummary> GetAsync(CharacterSummary character) =>
        (await Characters.GetCharacterAsync(character.CharacterId, Cancellation))!;
}
