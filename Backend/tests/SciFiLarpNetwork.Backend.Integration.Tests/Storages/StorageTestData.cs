using Marten;
using Microsoft.Extensions.DependencyInjection;
using SciFiLarpNetwork.Backend.Application.Media;
using SciFiLarpNetwork.Backend.Application.Networks;
using SciFiLarpNetwork.Backend.Application.Players;
using SciFiLarpNetwork.Backend.Application.Storages;
using SciFiLarpNetwork.Backend.Domain.Media;
using SciFiLarpNetwork.Backend.Domain.Storages;
using SciFiLarpNetwork.Backend.Infrastructure.Storages.StorageDocuments;
using SciFiLarpNetwork.Backend.Tests.Integration.Api;
using SciFiLarpNetwork.Backend.Tests.Integration.Messages;
using SciFiLarpNetwork.Backend.Tests.Integration.News;

namespace SciFiLarpNetwork.Backend.Tests.Integration.Storages;

/// <summary>Characters, their Storages and what they save there, through the public services.</summary>
internal sealed class StorageTestData(AdministratorAuthenticationFactory factory)
{
    public MessageTestData Roster { get; } = new(factory);

    public IStorageService Storages => factory.Services.GetRequiredService<IStorageService>();

    public IStorageCommandService Commands => factory.Services.GetRequiredService<IStorageCommandService>();

    public IStorageCopyService Copies => factory.Services.GetRequiredService<IStorageCopyService>();

    public IMediaLibraryService Media => factory.Services.GetRequiredService<IMediaLibraryService>();

    public IDocumentStore Store => factory.Services.GetRequiredService<IDocumentStore>();

    public static CancellationToken Token => TestContext.Current.CancellationToken;

    /// <summary>A character's Storage on the default network <c>core</c>.</summary>
    public async Task<StorageOwner> OwnerAsync(string name = "Kira")
    {
        var character = await Roster.CreateCharacterAsync(name);
        return new StorageOwner(character.CharacterId, (await Roster.CoreAsync()).NetworkId);
    }

    /// <summary>Characters created one at a time, as game masters do.</summary>
    public async Task<StorageOwner[]> OwnersAsync(int count)
    {
        var owners = new List<StorageOwner>();
        for (var index = 0; index < count; index++)
        {
            owners.Add(await OwnerAsync($"Crew {index}"));
        }

        return [.. owners];
    }

    public static StorageOwner On(CharacterSummary character, NetworkSummary network) =>
        new(character.CharacterId, network.NetworkId);

    public async Task<SavedStorageItem> FolderAsync(StorageOwner owner, string name = "Notes", Guid? parentFolderId = null) =>
        Saved(await Commands.AddFolderAsync(owner, Guid.NewGuid(), new NewStorageItem(parentFolderId, name), Token));

    public async Task<SavedStorageItem> FileAsync(StorageOwner owner, string title = "Memo", string body = "Run *now*.",
        Guid? parentFolderId = null) =>
        Saved(await Commands.AddFileAsync(owner, Guid.NewGuid(), new NewStorageItem(parentFolderId, title, body), Token));

    public async Task<SavedStorageItem> CopiedAsync(StorageOwner owner, string title = "Supply run", string body = "Meet at the dock.") =>
        Saved(await Copies.CopyAsync(owner, Guid.NewGuid(), Copy(title, body), Token));

    public static StorageCopy Copy(string title = "Supply run", string body = "Meet at the dock.") =>
        new(title, body, new StorageCopySource(StorageCopySourceKind.Message, Guid.NewGuid()), LowestStorageLevel: 0);

    public async Task<StorageDetails> TreeAsync(StorageOwner owner) => (await Storages.GetStorageAsync(owner, Token)).Value!;

    public async Task<StorageDocument?> StoredAsync(StorageOwner owner)
    {
        await using var session = Store.QuerySession();
        return await session.LoadAsync<StorageDocument>(StorageRules.StreamId(owner.CharacterId, owner.NetworkId), Token);
    }

    public async Task<MediaSummary> UploadPictureAsync(string name = "Dock map")
    {
        using var stream = new MemoryStream(NewsTestData.Picture());
        return (await Media.UploadMediaAsync(name, MediaOrigin.Messages, stream, Token)).Value!;
    }

    public static SavedStorageItem Saved(StorageResult<SavedStorageItem> result) =>
        result.Value ?? throw new InvalidOperationException(result.Outcome.ToString());
}
