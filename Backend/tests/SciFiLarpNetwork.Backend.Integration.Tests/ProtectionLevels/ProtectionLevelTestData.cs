using System.Net;
using Microsoft.Extensions.DependencyInjection;
using SciFiLarpNetwork.Backend.Application.Players;
using SciFiLarpNetwork.Backend.Application.Storages.CharacterStorages;
using SciFiLarpNetwork.Backend.Tests.Integration.Api;
using SciFiLarpNetwork.Backend.Tests.Integration.Contacts;
using SciFiLarpNetwork.Backend.Tests.Integration.Devices;
using SciFiLarpNetwork.Backend.Tests.Integration.Encryption;
using SciFiLarpNetwork.Backend.Tests.Integration.Players;
using static SciFiLarpNetwork.Backend.Tests.Integration.Devices.DeviceApi;
using static SciFiLarpNetwork.Backend.Tests.Integration.Encryption.EncryptionTestData;

namespace SciFiLarpNetwork.Backend.Tests.Integration.ProtectionLevels;

/// <summary>Inboxes and Storages with a level of their own, given by players over the device API or by game masters.</summary>
internal sealed class ProtectionLevelTestData(AdministratorAuthenticationFactory factory)
{
    /// <summary>The inbox and the Storage of whoever is signed in, as the encryption helpers address them.</summary>
    public static readonly ItemSnapshot Inbox = new(Guid.Empty, 1, $"{MailboxPath}/inbox");

    public static readonly ItemSnapshot Storage = new(Guid.Empty, 1, StoragePath);

    public EncryptionTestData Encryption { get; } = new(factory);

    public ContactsTestData Characters => Encryption.Characters;

    public ICharacterService Roster => factory.Services.GetRequiredService<ICharacterService>();

    public ICharacterStorageService Storages => factory.Services.GetRequiredService<ICharacterStorageService>();

    private ICharacterStorageLevelService StorageLevels =>
        factory.Services.GetRequiredService<ICharacterStorageLevelService>();

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    public async Task<(SignedInCharacter Owner, SignedInCharacter Helper)> OwnerAndHelperAsync(int level = 2) =>
        (await Characters.SignedInAsync(), await Encryption.HelperAsync(level: level));

    public static ItemSnapshot Of(string kind) => kind == "inbox" ? Inbox : Storage;

    /// <summary>The level the page of the inbox or the Storage shows its owner.</summary>
    public async Task<int> ShownAsync(SignedInCharacter owner, ItemSnapshot item) =>
        (await DocumentAsync(owner, item == Inbox ? MailboxPath : StoragePath)).Property("protectionLevel").GetInt32();

    public async Task<(int Inbox, int Storage)> BothShownAsync(SignedInCharacter owner) =>
        (await ShownAsync(owner, Inbox), await ShownAsync(owner, Storage));

    /// <summary>Sets the level as a game master does, from the level as it is now.</summary>
    public async Task SetAsync(SignedInCharacter character, ItemSnapshot item, int level)
    {
        var outcome = item == Inbox
            ? (await SetInboxAsync((await CharacterAsync(character))!, level)).Outcome
            : (await SetStorageAsync(character, (await StorageAsync(character)).LevelVersion, level)).Outcome;
        Assert.Equal(RosterOutcome.Succeeded, outcome);
    }

    /// <param name="shown">The character as the game master's dialog read it.</param>
    public Task<RosterResult<CharacterSummary>> SetInboxAsync(CharacterSummary shown, int level) =>
        Roster.UpdateCharacterAsync(shown.CharacterId, shown.Version, CharacterDefinitions.From(shown) with
        {
            Inboxes = [.. shown.Inboxes.Select(inbox => new InboxInput(inbox.NetworkId, inbox.IsOpen, inbox.Name, level))]
        }, Token);

    public Task<RosterResult<CharacterStorageDetails>> SetStorageAsync(SignedInCharacter character, long levelVersion,
        int level) =>
        StorageLevels.SetLevelAsync(character.Summary.CharacterId, Characters.NetworkId,
            new StorageLevelChange(levelVersion, level), Token);

    public Task<CharacterSummary?> CharacterAsync(SignedInCharacter character) =>
        Roster.GetCharacterAsync(character.Summary.CharacterId, Token);

    public async Task<CharacterStorageDetails> StorageAsync(SignedInCharacter character) =>
        (await Storages.GetStorageAsync(character.Summary.CharacterId, Characters.NetworkId, Token))!;

    public async Task<SirenDocument> DocumentAsync(SignedInCharacter character, string path)
    {
        using var response = await Characters.SendAsync(character, HttpMethod.Get, path);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return await ReadAsync(response);
    }
}
