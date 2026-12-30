using System.Net;
using SciFiLarpNetwork.Backend.Application.Players;
using SciFiLarpNetwork.Backend.Domain.Characters;
using SciFiLarpNetwork.Backend.Domain.Hacking;
using SciFiLarpNetwork.Backend.Domain.HackingLog;
using SciFiLarpNetwork.Backend.Tests.Integration.Api;
using SciFiLarpNetwork.Backend.Tests.Integration.Contacts;
using SciFiLarpNetwork.Backend.Tests.Integration.Devices;
using SciFiLarpNetwork.Backend.Tests.Integration.HackingLog;
using SciFiLarpNetwork.Backend.Tests.Integration.Players;
using static SciFiLarpNetwork.Backend.Tests.Integration.Devices.DeviceApi;

namespace SciFiLarpNetwork.Backend.Tests.Integration.ProtectionLevels;

/// <summary>Game masters who set the levels of inboxes and Storages, and the records of every change (SPEC-69).</summary>
[Collection("ProtectionLevels database")]
public sealed class GameMasterProtectionLevelTests(AdministratorAuthenticationFactory factory) : IAsyncLifetime
{
    private readonly ProtectionLevelTestData _data = new(factory);
    private readonly HttpClient _client = factory.CreateClient();

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    public async ValueTask InitializeAsync() => await factory.ResetAsync();

    public ValueTask DisposeAsync()
    {
        _client.Dispose();
        return ValueTask.CompletedTask;
    }

    [Theory]
    [InlineData("inbox")]
    [InlineData("storage")]
    public async Task LevelIsSetRaisedLoweredAndCleared(string kind)
    {
        var kira = await _data.Characters.SignedInAsync();
        var item = ProtectionLevelTestData.Of(kind);
        var shown = new List<int>();

        foreach (var level in new[] { 2, 7, 1, 0 })
        {
            await _data.SetAsync(kira, item, level);
            shown.Add(await _data.ShownAsync(kira, item));
        }

        Assert.Equal([2, 7, 1, 0], shown);
    }

    [Theory]
    [InlineData("inbox")]
    [InlineData("storage")]
    public async Task NpcGetsALevelToo(string kind)
    {
        var npc = await _data.Characters.SignedInAsync();
        var current = (await _data.CharacterAsync(npc))!;
        await _data.Roster.UpdateCharacterAsync(current.CharacterId, current.Version,
            CharacterDefinitions.From(current) with { Kind = CharacterKind.Npc }, Token);
        var item = ProtectionLevelTestData.Of(kind);

        await _data.SetAsync(npc, item, 4);

        Assert.Equal(4, await _data.ShownAsync(npc, item));
    }

    [Theory]
    [InlineData("administrator", HttpStatusCode.OK)]
    [InlineData("reader", HttpStatusCode.Forbidden)]
    public async Task OnlyAdministratorsSetTheStoragesLevel(string role, HttpStatusCode expected)
    {
        var kira = await _data.Characters.SignedInAsync();

        using var response = await PutLevelAsync(kira, await TokenAsync(role), new { levelVersion = 1, protectionLevel = 2 });

        Assert.Equal(expected, response.StatusCode);
    }

    [Theory]
    [InlineData("administrator", "set-storage-level")]
    [InlineData("reader")]
    public async Task StorageOffersItsLevelToAdministratorsOnly(string role, params string[] actions)
    {
        var kira = await _data.Characters.SignedInAsync();

        using var response = await SendAsync(_client, HttpMethod.Get, StorageAddress(kira), await TokenAsync(role));

        Assert.Equal(actions, (await ReadAsync(response)).ActionNames());
    }

    [Fact]
    public async Task ReaderSeesTheStoragesLevel()
    {
        var kira = await _data.Characters.SignedInAsync();
        await _data.SetAsync(kira, ProtectionLevelTestData.Storage, 3);

        using var response = await SendAsync(_client, HttpMethod.Get, StorageAddress(kira), await TokenAsync("reader"));

        Assert.Equal(3, (await ReadAsync(response)).Property("protectionLevel").GetInt32());
    }

    [Fact]
    public async Task LevelOfAnUnusedStorageGivesItItsIdentifier()
    {
        var kira = await _data.Characters.SignedInAsync();

        await _data.SetAsync(kira, ProtectionLevelTestData.Storage, 3);

        Assert.NotNull((await _data.StorageAsync(kira)).Storage.StorageId);
    }

    [Fact]
    public async Task LevelZeroLeavesAnUnusedStorageUnused()
    {
        var kira = await _data.Characters.SignedInAsync();

        await _data.SetAsync(kira, ProtectionLevelTestData.Storage, 0);

        Assert.Null((await _data.StorageAsync(kira)).Storage.StorageId);
    }

    [Fact]
    public async Task LevelBelowZeroIsRefusedForAStorage()
    {
        var kira = await _data.Characters.SignedInAsync();

        using var response = await PutLevelAsync(kira, await TokenAsync("administrator"),
            new { levelVersion = 1, protectionLevel = -1 });

        Assert.Equal(new ErrorSnapshot(HttpStatusCode.BadRequest, "errors.invalidProtectionLevel"), await ErrorAsync(response));
    }

    [Fact]
    public async Task LevelBelowZeroIsRefusedForAnInbox()
    {
        var kira = await _data.Characters.SignedInAsync();

        var result = await _data.SetInboxAsync((await _data.CharacterAsync(kira))!, -1);

        Assert.Equal(RosterOutcome.InvalidProtectionLevel, result.Outcome);
    }

    [Fact]
    public async Task ClosedInboxGetsALevelToo()
    {
        var kira = await _data.Characters.SignedInAsync();
        var closed = await _data.Characters.ChangeInboxAsync(kira, "kira", isOpen: false);

        var result = await _data.SetInboxAsync(closed, 4);

        Assert.Equal([(false, 4)], result.Value!.Inboxes.Select(inbox => (inbox.IsOpen, inbox.ProtectionLevel)));
    }

    [Fact]
    public async Task NewInboxOpensWithItsLevel()
    {
        var kira = await _data.Characters.SignedInAsync(inbox: null);
        var current = (await _data.CharacterAsync(kira))!;

        var result = await _data.Roster.UpdateCharacterAsync(current.CharacterId, current.Version,
            CharacterDefinitions.From(current) with
            {
                Inboxes = [new InboxInput(_data.Characters.NetworkId, true, "kira", 4)]
            }, Token);

        Assert.Equal([4], result.Value!.Inboxes.Select(inbox => inbox.ProtectionLevel));
    }

    [Fact]
    public async Task InboxSavedWithoutALevelKeepsIt()
    {
        var kira = await _data.Characters.SignedInAsync();
        await _data.SetAsync(kira, ProtectionLevelTestData.Inbox, 3);

        var renamed = await _data.Characters.ChangeInboxAsync(kira, "shadow", isOpen: true);

        Assert.Equal([("shadow", 3)], renamed.Inboxes.Select(inbox => (inbox.Name, inbox.ProtectionLevel)));
    }

    [Fact]
    public async Task InboxEncryptedMeanwhileIsNotOverwritten()
    {
        var (kira, vex) = await _data.OwnerAndHelperAsync();
        var shown = (await _data.CharacterAsync(kira))!;
        await EncryptAsync(kira, vex, "inbox");

        var result = await _data.SetInboxAsync(shown, 5);

        Assert.Equal((RosterOutcome.StaleVersion, 2),
            (result.Outcome, await _data.ShownAsync(kira, ProtectionLevelTestData.Inbox)));
    }

    [Fact]
    public async Task StorageEncryptedMeanwhileIsNotOverwritten()
    {
        var (kira, vex) = await _data.OwnerAndHelperAsync();
        var shown = await _data.StorageAsync(kira);
        await EncryptAsync(kira, vex, "storage");

        var result = await _data.SetStorageAsync(kira, shown.LevelVersion, 5);

        Assert.Equal((RosterOutcome.StaleVersion, 2),
            (result.Outcome, await _data.ShownAsync(kira, ProtectionLevelTestData.Storage)));
    }

    [Fact]
    public async Task FilesChangedMeanwhileDoNotMakeTheLevelStale()
    {
        var kira = await _data.Characters.SignedInAsync();
        var shown = await _data.StorageAsync(kira);
        await _data.Encryption.FileAsync(kira);

        var result = await _data.SetStorageAsync(kira, shown.LevelVersion, 5);

        Assert.Equal(RosterOutcome.Succeeded, result.Outcome);
    }

    [Theory]
    [InlineData("inbox", HackingTarget.Inbox)]
    [InlineData("storage", HackingTarget.Storage)]
    public async Task HackingLogNamesTheHelperAndBothLevels(string kind, HackingTarget target)
    {
        var (kira, vex) = await _data.OwnerAndHelperAsync();
        await _data.SetAsync(kira, ProtectionLevelTestData.Of(kind), 5);

        await EncryptAsync(kira, vex, kind);

        var entry = (await new HackingLogTestData(factory).EntriesAsync()).First(entry => entry.Character is not null);
        Assert.Equal((HackingLogEntryKind.LevelGiven, target, "Vex", null, 5, 2),
            (entry.Kind, entry.Target, entry.Character?.Name, entry.AdministratorName, entry.OldLevel, entry.NewLevel));
    }

    [Theory]
    [InlineData("inbox")]
    [InlineData("storage")]
    public async Task HackingLogNamesTheGameMasterAndBothLevels(string kind)
    {
        var kira = await _data.Characters.SignedInAsync();
        var administrator = await TokenAsync("administrator");
        using var response = kind == "storage"
            ? await PutLevelAsync(kira, administrator, new { levelVersion = 1, protectionLevel = 3 })
            : await PutInboxLevelAsync(kira, administrator, 3);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var entry = Assert.Single(await new HackingLogTestData(factory).EntriesAsync());

        Assert.Equal((HackingLogEntryKind.LevelGiven, null, true, 0, 3), (entry.Kind, entry.Character,
            entry.AdministratorName is not null, entry.OldLevel, entry.NewLevel));
    }

    [Theory]
    [InlineData("inbox", "#kira@public (Kira)")]
    [InlineData("storage", null)]
    public async Task HackingLogNamesTheTargetAndItsCharacter(string kind, string? expected)
    {
        var kira = await _data.Characters.SignedInAsync();

        await _data.SetAsync(kira, ProtectionLevelTestData.Of(kind), 3);

        expected ??= $"#{(await _data.StorageAsync(kira)).Storage.StorageId:D}@public (Kira)";
        Assert.Equal([expected], (await new HackingLogTestData(factory).EntriesAsync()).Select(entry => entry.TargetName));
    }

    [Theory]
    [InlineData("inbox")]
    [InlineData("storage")]
    public async Task SameLevelAgainIsNoChange(string kind)
    {
        var kira = await _data.Characters.SignedInAsync();
        await _data.SetAsync(kira, ProtectionLevelTestData.Of(kind), 3);

        await _data.SetAsync(kira, ProtectionLevelTestData.Of(kind), 3);

        Assert.Single(await new HackingLogTestData(factory).EntriesAsync());
    }

    private async Task EncryptAsync(SignedInCharacter owner, SignedInCharacter helper, string kind)
    {
        var item = ProtectionLevelTestData.Of(kind);
        using var response = await _data.Encryption.ConfirmAsync(owner, item,
            await _data.Encryption.ApprovedAsync(owner, helper, item));
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    private string StorageAddress(SignedInCharacter character) =>
        $"/local/api/v1/characters/{character.Summary.CharacterId:D}/storages/{_data.Characters.NetworkId:D}";

    private Task<HttpResponseMessage> PutLevelAsync(SignedInCharacter character, string token, object payload) =>
        SendAsync(_client, HttpMethod.Put, $"{StorageAddress(character)}/level", token, payload: payload);

    private async Task<HttpResponseMessage> PutInboxLevelAsync(SignedInCharacter character, string token, int level)
    {
        var current = (await _data.CharacterAsync(character))!;
        return await SendAsync(_client, HttpMethod.Put, $"/local/api/v1/characters/{current.CharacterId:D}", token, payload: new
        {
            version = current.Version,
            name = current.Name,
            experiencePoints = current.ExperiencePoints,
            status = "active",
            kind = "pc",
            hasDefaultNetwork = true,
            networkIds = current.NetworkIds,
            inboxes = new[]
            {
                new { networkId = _data.Characters.NetworkId, isOpen = true, name = "kira", protectionLevel = level }
            },
            statValues = Array.Empty<object>(),
            newStats = Array.Empty<object>()
        });
    }

    /// <remarks>The signed-in characters already needed the administrator, so it exists.</remarks>
    private async Task<string> TokenAsync(string role)
    {
        var administrator = await AdministratorAuthenticationFactory.SignInAsync(_client, "local-admin-password-1");
        if (role == "administrator")
        {
            return administrator;
        }

        using var created = await SendAsync(_client, HttpMethod.Post, "/local/api/v1/admin/accounts", administrator,
            payload: new { userName = "auditor", password = "reader-account-password-1", role = "reader" });
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        return await AdministratorAuthenticationFactory.SignInReaderAsync(_client);
    }
}
