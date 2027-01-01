using System.Net;
using System.Text.Json;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using SciFiLarpNetwork.Backend.Application.Networks;
using SciFiLarpNetwork.Backend.Application.Storages;
using SciFiLarpNetwork.Backend.Domain.Events.StorageEvents;
using SciFiLarpNetwork.Backend.Domain.Storages;
using SciFiLarpNetwork.Backend.Infrastructure.Storages.StorageDocuments;
using SciFiLarpNetwork.Backend.Tests.Integration.Api;
using SciFiLarpNetwork.Backend.Tests.Integration.Contacts;
using SciFiLarpNetwork.Backend.Tests.Integration.Devices;
using SciFiLarpNetwork.Backend.Tests.Integration.Storages;
using static SciFiLarpNetwork.Backend.Tests.Integration.Devices.DeviceApi;

namespace SciFiLarpNetwork.Backend.Tests.Integration.Breaches;

/// <summary>A hacker in a breached network, and the Storage of one of its characters.</summary>
internal sealed class BreachFileTestData(AdministratorAuthenticationFactory factory)
{
    public BreachNodeTestData Nodes { get; } = new(factory);

    public StorageTestData Storages => Nodes.Storages;

    public NetworkSummary Network { get; private set; } = null!;

    public SignedInCharacter Hacker { get; private set; } = null!;

    public StorageOwner Owner { get; private set; } = null!;

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    /// <param name="breach">Opens the network to the hacker; by default a hacking access of the network does.</param>
    public async Task StartAsync(Func<NetworkSummary, Task<SignedInCharacter>>? breach = null)
    {
        Network = await Nodes.Breaches.NetworkAsync(level: 0);
        Hacker = await (breach ?? (network => Nodes.Breaches.BreachedAsync(network)))(Network);
        var breached = factory.Clock.GetUtcNow();
        Owner = new StorageOwner((await Nodes.TargetAsync(Network.NetworkId, "raven")).CharacterId, Network.NetworkId);

        // The new character set the clock back to noon, which would shorten the hacker's time inside.
        factory.Clock.Advance(breached - factory.Clock.GetUtcNow());
    }

    /// <summary>Goes on with another breach of the network by the hacker.</summary>
    public void Follow(SignedInCharacter hacker) => Hacker = hacker;

    /// <summary>Gives a folder or file its own level, as an approved encryption does.</summary>
    public async Task EncryptAsync(Guid itemId, int level)
    {
        await using var session = Storages.Store.LightweightSession();
        var streamId = StorageRules.StreamId(Owner.CharacterId, Owner.NetworkId);
        session.Events.Append(streamId, new StorageItemEncrypted(streamId, itemId, level, Guid.NewGuid(), Guid.NewGuid(),
            factory.Clock.GetUtcNow()));
        await session.SaveChangesAsync(Token);
    }

    /// <summary>Moves a folder or file, as the owner does from another device.</summary>
    public async Task MoveAsync(Guid itemId, Guid? parentFolderId)
    {
        await using var session = Storages.Store.LightweightSession();
        var streamId = StorageRules.StreamId(Owner.CharacterId, Owner.NetworkId);
        session.Events.Append(streamId, new StorageItemMoved(streamId, itemId, parentFolderId, factory.Clock.GetUtcNow()));
        await session.SaveChangesAsync(Token);
    }

    public async Task<Guid> FolderAsync(string name = "Notes", int level = 0, Guid? parentFolderId = null)
    {
        var folder = await Storages.FolderAsync(Owner, name, parentFolderId);
        return await WithLevelAsync(folder.ItemId, level);
    }

    public async Task<Guid> FileAsync(string title = "Memo", int level = 0, Guid? parentFolderId = null,
        string body = "Run *now*.")
    {
        var file = await Storages.FileAsync(Owner, title, body, parentFolderId);
        return await WithLevelAsync(file.ItemId, level);
    }

    /// <summary>A file without a level of its own, in a folder that gets one.</summary>
    public async Task<(Guid FolderId, Guid FileId)> EncryptedFolderAsync(int level, string title = "Memo")
    {
        var folder = await FolderAsync();
        var file = await FileAsync(title, parentFolderId: folder);
        await EncryptAsync(folder, level);
        return (folder, file);
    }

    /// <summary>A saved copy of a message with a picture, since players cannot place one in a file they write.</summary>
    public async Task<(Guid FileId, Guid MediaId)> FileWithPictureAsync(int level = 0)
    {
        var picture = (await Storages.UploadPictureAsync()).MediaId;
        var file = await Storages.CopiedAsync(Owner, "Memo", $"![Map](media:{picture:D})");
        return (await WithLevelAsync(file.ItemId, level), picture);
    }

    /// <summary>Makes the stored Storage one from before its level changes were kept.</summary>
    public async Task ForgetLevelChangesAsync()
    {
        var table = Storages.Store.Options.FindOrResolveDocumentType(typeof(StorageDocument)).TableName.QualifiedName;
        await using var connection = new NpgsqlConnection(
            factory.Services.GetRequiredService<IConfiguration>().GetConnectionString("EventStore"));
        await connection.OpenAsync(Token);
        await using var forget = new NpgsqlCommand(
            $"UPDATE {table} SET data = data - 'LevelChanges' WHERE id = $1 AND data ? 'LevelChanges'", connection) // NOSONAR S2077: the table name comes from Marten
        {
            Parameters = { new NpgsqlParameter { Value = StorageRules.StreamId(Owner.CharacterId, Owner.NetworkId) } }
        };
        Assert.Equal(1, await forget.ExecuteNonQueryAsync(Token));
    }

    public async Task<Guid> NodeIdAsync() => (await Storages.StoredAsync(Owner))!.StorageId;

    public Task SetStorageLevelAsync(int level) => Nodes.SetStorageLevelAsync(Owner, level);

    /// <summary>Gives the Storage the level and opens it to the hacker, by a challenge when it has one.</summary>
    public async Task OpenStorageAsync(int level = 0)
    {
        if (level > 0)
        {
            await SetStorageLevelAsync(level);
            await HackStorageAsync();
        }
        else
        {
            await Nodes.OpenAsync(Hacker, await NodeIdAsync());
        }
    }

    public async Task HackStorageAsync() => await Nodes.WinAsync(Hacker, await NodeIdAsync(), "storage");

    public Task HackFolderAsync(Guid folderId) => Nodes.WinAsync(Hacker, folderId, "personalFolder");

    public Task HackFileAsync(Guid fileId) => Nodes.WinAsync(Hacker, fileId, "personalFile");

    public async Task<string> FilesPathAsync() => $"{BreachNodeTestData.NodesPath}/{await NodeIdAsync():D}/files";

    public async Task<string> FilePathAsync(Guid fileId) => $"{await FilesPathAsync()}/{fileId:D}";

    public async Task<SirenDocument> ListAsync()
    {
        using var response = await Nodes.Breaches.SendAsync(Hacker, HttpMethod.Get, await FilesPathAsync());
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return await ReadAsync(response);
    }

    /// <returns>The name of each listed folder and file, and whether it is locked, in the order of the names.</returns>
    public async Task<(string Name, bool IsLocked)[]> ItemsAsync() =>
    [
        .. (await ListAsync()).Entities().Select(entity => entity.GetProperty("properties"))
            .Select(item => (NameOf(item), item.GetProperty("isLocked").GetBoolean()))
            .OrderBy(item => item.Item1, StringComparer.Ordinal)
    ];

    public async Task<HttpResponseMessage> SendOpenAsync(Guid fileId) =>
        await Nodes.Breaches.SendAsync(Hacker, HttpMethod.Post, $"{await FilePathAsync(fileId)}/open");

    public async Task<SirenDocument> OpenedAsync(Guid fileId)
    {
        using var response = await SendOpenAsync(fileId);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return await ReadAsync(response);
    }

    public async Task<ErrorSnapshot> OpenRefusalAsync(Guid fileId)
    {
        using var response = await SendOpenAsync(fileId);
        return await ErrorAsync(response);
    }

    public async Task<bool> IsReadableAsync(Guid fileId)
    {
        using var response = await SendOpenAsync(fileId);
        return response.StatusCode == HttpStatusCode.OK;
    }

    public Task<HttpResponseMessage> SendCopyAsync(Guid fileId, Guid? requestId = null) =>
        Nodes.Breaches.SendAsync(Hacker, HttpMethod.Post, $"{BreachTestData.BreachPath}/copies",
            new { requestId = requestId ?? Guid.NewGuid(), source = "personalFile", sourceId = fileId });

    public async Task ChooseDatapadAsync(string accessCode)
    {
        using var response = await Nodes.Breaches.SendAsync(Hacker, HttpMethod.Post, $"{BreachTestData.BreachPath}/datapad",
            new { accessCode });
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    public Task<object[]> EventsAsync() => Nodes.Breaches.EventsAsync(Hacker, Network);

    private async Task<Guid> WithLevelAsync(Guid itemId, int level)
    {
        if (level > 0)
        {
            await EncryptAsync(itemId, level);
        }

        return itemId;
    }

    private static string NameOf(JsonElement item) =>
        (item.TryGetProperty("name", out var name) ? name : item.GetProperty("title")).GetString()!;
}
