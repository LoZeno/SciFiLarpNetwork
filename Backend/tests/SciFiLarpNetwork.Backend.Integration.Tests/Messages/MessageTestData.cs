using Microsoft.Extensions.DependencyInjection;
using SciFiLarpNetwork.Backend.Application.Media;
using SciFiLarpNetwork.Backend.Application.Messages;
using SciFiLarpNetwork.Backend.Application.Networks;
using SciFiLarpNetwork.Backend.Application.Players;
using SciFiLarpNetwork.Backend.Domain.Characters;
using SciFiLarpNetwork.Backend.Domain.Media;
using SciFiLarpNetwork.Backend.Domain.Networks;
using SciFiLarpNetwork.Backend.Domain.Players;
using SciFiLarpNetwork.Backend.Tests.Integration.Api;
using SciFiLarpNetwork.Backend.Tests.Integration.News;
using SciFiLarpNetwork.Backend.Tests.Integration.Players;

namespace SciFiLarpNetwork.Backend.Tests.Integration.Messages;

/// <summary>
/// Creates networks, characters with inboxes, and messages through the public services. Unless a test says otherwise,
/// a character has one open inbox, named after it, in the default network <c>core</c>.
/// </summary>
internal sealed class MessageTestData(AdministratorAuthenticationFactory factory)
{
    private NetworkSummary? _core;

    public IMessageService Messages => factory.Services.GetRequiredService<IMessageService>();

    public IPlayerMessageService PlayerMessages => factory.Services.GetRequiredService<IPlayerMessageService>();

    public ICharacterService Characters => factory.Services.GetRequiredService<ICharacterService>();

    public INetworkService Networks => factory.Services.GetRequiredService<INetworkService>();

    public IMediaLibraryService Media => factory.Services.GetRequiredService<IMediaLibraryService>();

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    /// <summary>The default network, created on first use.</summary>
    public async Task<NetworkSummary> CoreAsync()
    {
        if (_core is null)
        {
            _core = await CreateNetworkAsync("core");
            Assert.Equal(NetworkOutcome.Succeeded, (await Networks.MakeDefaultNetworkAsync(_core.NetworkId, Token)).Outcome);
        }

        return _core;
    }

    public async Task<NetworkSummary> CreateNetworkAsync(string code) =>
        (await Networks.CreateNetworkAsync(code, new NetworkDefinition(code, null, NetworkTheme.Blue), Token)).Value!;

    /// <param name="withInbox">Whether it gets its inbox in <c>core</c>; without one, no network is created.</param>
    public async Task<CharacterSummary> CreateCharacterAsync(
        string name = "Kira",
        CharacterStatus status = CharacterStatus.Active,
        bool withInbox = true)
    {
        var named = CharacterDefinitions.Named(name);
        var created = await CreateAsync(withInbox ? named with { Inboxes = [Open(await CoreAsync(), name)] } : named);
        if (status == CharacterStatus.Active)
        {
            return created;
        }

        var definition = CharacterDefinitions.From(created) with
        {
            Status = status,
            DeathDate = status == CharacterStatus.Dead ? new DateOnly(2026, 5, 1) : null
        };
        return (await Characters.UpdateCharacterAsync(created.CharacterId, created.Version, definition, Token)).Value!;
    }

    /// <summary>A character whose only inbox is in <paramref name="inboxNetwork"/>, a group network it has.</summary>
    /// <param name="hasDefaultNetwork">Whether it has the default network too; only an NPC can be without it.</param>
    /// <param name="otherNetworks">More group networks it has, without inboxes.</param>
    public async Task<CharacterSummary> CreateCharacterInAsync(
        string name,
        NetworkSummary inboxNetwork,
        bool hasDefaultNetwork = true,
        params NetworkSummary[] otherNetworks)
    {
        await CoreAsync();
        return await CreateAsync(CharacterDefinitions.Named(name) with
        {
            Kind = hasDefaultNetwork ? CharacterKind.Pc : CharacterKind.Npc,
            HasDefaultNetwork = hasDefaultNetwork,
            NetworkIds = [inboxNetwork.NetworkId, .. otherNetworks.Select(network => network.NetworkId)],
            Inboxes = [Open(inboxNetwork, name)]
        });
    }

    public async Task<CharacterSummary> CreateArchivedCharacterAsync(string name = "Old Tom", bool withInbox = true)
    {
        var retired = await CreateCharacterAsync(name, CharacterStatus.Retired, withInbox);
        return (await Characters.ArchiveCharacterAsync(retired.CharacterId, Token)).Value!;
    }

    /// <summary>Saves the character with its only inbox closed or open again.</summary>
    public async Task<CharacterSummary> SetInboxOpenAsync(CharacterSummary character, bool isOpen)
    {
        var current = (await Characters.GetCharacterAsync(character.CharacterId, Token))!;
        var definition = CharacterDefinitions.From(current) with
        {
            Inboxes = [.. current.Inboxes.Select(inbox => new InboxInput(inbox.NetworkId, isOpen, inbox.Name))]
        };
        return (await Characters.UpdateCharacterAsync(current.CharacterId, current.Version, definition, Token)).Value!;
    }

    public async Task<CharacterSummary> RenameInboxAsync(CharacterSummary character, string name)
    {
        var current = (await Characters.GetCharacterAsync(character.CharacterId, Token))!;
        var definition = CharacterDefinitions.From(current) with
        {
            Inboxes = [.. current.Inboxes.Select(inbox => new InboxInput(inbox.NetworkId, inbox.IsOpen, name))]
        };
        return (await Characters.UpdateCharacterAsync(current.CharacterId, current.Version, definition, Token)).Value!;
    }

    public static Guid InboxOf(CharacterSummary character) => character.Inboxes.Single().InboxId;

    public static MessageDraft Draft(CharacterSummary sender, params CharacterSummary[] recipients) =>
        new(Guid.NewGuid(), InboxOf(sender), recipients.Select(InboxOf).ToArray(), "Supply run", "Meet at the dock.\nBring crates.");

    /// <summary>The character signed in to the network of its only inbox.</summary>
    public static MessageOwner OwnerOf(CharacterSummary character) =>
        new(character.CharacterId, character.Inboxes.Single().NetworkId);

    /// <summary>A player message to typed addresses.</summary>
    public static PlayerMessageDraft Addressed(params string[] addresses) => new(addresses, "Supply run", "Meet at the dock.");

    /// <summary>A reply to <paramref name="source"/> whose filled-in recipient the player left as it was.</summary>
    public static PlayerMessageDraft UneditedReply(MessageDetails source, params string[] addresses) =>
        new(addresses, "Re: " + source.Title, "On my way.", source.MessageId, ToReplySender: true);

    /// <summary>Sends a player message with a new client request id.</summary>
    public async Task<MessageResult<SentMessageReceipt>> SendAsPlayerAsync(CharacterSummary sender, PlayerMessageDraft draft) =>
        await PlayerMessages.SendMessageAsync(OwnerOf(sender), Guid.NewGuid(), draft, Token);

    public async Task<MessageDetails> SendAsync(MessageDraft draft)
    {
        var result = await Messages.SendMessageAsync(draft, Token);
        return result.Value ?? throw new InvalidOperationException(result.Outcome.ToString());
    }

    public Task<MediaSummary> UploadPictureAsync(string name = "Dock map") => UploadAsync(NewsTestData.Picture(), name);

    public Task<MediaSummary> UploadVideoAsync(string name = "Launch") => UploadAsync(NewsTestData.Video(), name);

    private static InboxInput Open(NetworkSummary network, string characterName) =>
        new(network.NetworkId, true, characterName.ToLowerInvariant().Replace(' ', '-'));

    private async Task<CharacterSummary> CreateAsync(CharacterDefinition definition)
    {
        var players = factory.Services.GetRequiredService<IPlayerService>();
        var player = (await players.CreatePlayerAsync(new PlayerDefinition("Ann", null, null, null, PlayerType.Player), Token)).Value!;
        var result = await Characters.CreateCharacterAsync(player.PlayerId, definition, Token);
        return result.Value ?? throw new InvalidOperationException(result.Outcome.ToString());
    }

    private async Task<MediaSummary> UploadAsync(byte[] content, string name)
    {
        using var stream = new MemoryStream(content);
        return (await Media.UploadMediaAsync(name, MediaOrigin.Messages, stream, Token)).Value!;
    }
}
