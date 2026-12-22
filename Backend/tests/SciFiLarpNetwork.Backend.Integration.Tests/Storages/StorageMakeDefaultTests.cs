using SciFiLarpNetwork.Backend.Application.Networks;
using SciFiLarpNetwork.Backend.Application.Players;
using SciFiLarpNetwork.Backend.Application.Storages;
using SciFiLarpNetwork.Backend.Domain.Characters;
using SciFiLarpNetwork.Backend.Tests.Integration.Api;
using SciFiLarpNetwork.Backend.Tests.Integration.Players;
using SciFiLarpNetwork.Backend.Tests.Integration.TestDoubles;

namespace SciFiLarpNetwork.Backend.Tests.Integration.Storages;

/// <summary>Make default keeps the old default on characters whose Storage there holds something (WEBFORM-08).</summary>
[Collection("Storages database")]
public sealed class StorageMakeDefaultTests(AdministratorAuthenticationFactory factory) : IAsyncLifetime
{
    private readonly StorageTestData data = new(factory);

    private static CancellationToken Token => StorageTestData.Token;

    private INetworkService Networks => data.Roster.Networks;

    public async ValueTask InitializeAsync() => await factory.ResetAsync();

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;

    [Fact]
    public async Task StorageWithAFileKeepsTheOldDefault()
    {
        var (character, owner) = await CharacterAsync();
        await data.FileAsync(owner);

        await MakeOtherDefaultAsync();

        Assert.Contains(owner.NetworkId, await NetworkIdsAsync(character));
    }

    [Fact]
    public async Task StorageWithOnlyAFolderKeepsTheOldDefault()
    {
        var (character, owner) = await CharacterAsync();
        await data.FolderAsync(owner);

        await MakeOtherDefaultAsync();

        Assert.Contains(owner.NetworkId, await NetworkIdsAsync(character));
    }

    [Fact]
    public async Task StorageKeptThroughMakeDefaultStaysOpenWithItsFile()
    {
        var (_, owner) = await CharacterAsync();
        var file = await data.FileAsync(owner);

        await MakeOtherDefaultAsync();

        Assert.Equal(file.ItemId, Assert.Single((await data.TreeAsync(owner)).Files).FileId);
    }

    [Fact]
    public async Task EmptiedStorageDoesNotKeepTheOldDefault()
    {
        var (character, owner) = await CharacterAsync();
        var file = await data.FileAsync(owner);
        await data.Commands.RemoveAsync(owner, StorageAction.RemoveFile, Guid.NewGuid(), file.ItemId, file.Version, Token);

        await MakeOtherDefaultAsync();

        Assert.DoesNotContain(owner.NetworkId, await NetworkIdsAsync(character));
    }

    [Fact]
    public async Task OpenedButEmptyStorageDoesNotKeepTheOldDefault()
    {
        var (character, owner) = await CharacterAsync();
        await data.TreeAsync(owner);

        await MakeOtherDefaultAsync();

        Assert.DoesNotContain(owner.NetworkId, await NetworkIdsAsync(character));
    }

    [Fact]
    public async Task CharacterWithAStorageIsCountedBeforeMakeDefault()
    {
        var (_, owner) = await CharacterAsync();
        await data.FileAsync(owner);

        Assert.Equal(1, await Networks.CountCharactersKeepingDefaultNetworkAsync(Token));
    }

    [Fact]
    public async Task CharacterWithAnInboxAndAStorageIsCountedOnce()
    {
        var character = await data.Roster.CreateCharacterAsync();
        await data.FileAsync(new StorageOwner(character.CharacterId, (await data.Roster.CoreAsync()).NetworkId));

        Assert.Equal(1, await Networks.CountCharactersKeepingDefaultNetworkAsync(Token));
    }

    [Fact]
    public async Task NonPlayerCharacterWithoutTheDefaultIsNotCounted()
    {
        var (character, owner) = await CharacterAsync(CharacterKind.Npc);
        await data.FileAsync(owner);
        await RemoveDefaultAsync(character);

        Assert.Equal(0, await Networks.CountCharactersKeepingDefaultNetworkAsync(Token));
    }

    /// <summary>
    /// Make default reads the clock while it holds the network-default lock, so the clock holds it there while the
    /// first item is added. Without the lock the add would read the clock too, set Make default free and save at once.
    /// </summary>
    [Fact]
    public async Task FirstItemWaitsForMakeDefaultAndThenFindsTheStorageClosed()
    {
        var (_, owner) = await CharacterAsync();
        var other = await data.Roster.CreateNetworkAsync("deck");
        var making = await factory.Clock.HoldAtFirstReadAsync(
            () => Networks.MakeDefaultNetworkAsync(other.NetworkId, Token), Token);

        var adding = Task.Run(() =>
            data.Commands.AddFileAsync(owner, Guid.NewGuid(), new NewStorageItem(null, "Memo", "Run."), Token), Token);
        var waited = await AdjustableTimeProvider.IsWaitingAsync(adding, Token);
        factory.Clock.ReleaseHeldReader();
        await making;

        Assert.Equal((true, StorageOutcome.Closed), (waited, (await adding).Outcome));
    }

    /// <summary>
    /// Make default keeps only the old default network, so a first item on a group network has nothing to wait for:
    /// it reads the clock itself, which also sets the held Make default free.
    /// </summary>
    [Fact]
    public async Task FirstItemOnAGroupNetworkDoesNotWaitForMakeDefault()
    {
        var group = await data.Roster.CreateNetworkAsync("crew");
        var character = await data.Roster.CreateCharacterInAsync("Kira", group);
        await data.Roster.CoreAsync();
        var other = await data.Roster.CreateNetworkAsync("deck");
        var making = await factory.Clock.HoldAtFirstReadAsync(
            () => Networks.MakeDefaultNetworkAsync(other.NetworkId, Token), Token);

        var adding = Task.Run(() => data.Commands.AddFileAsync(StorageTestData.On(character, group), Guid.NewGuid(),
            new NewStorageItem(null, "Memo", "Run."), Token), Token);
        var waited = await AdjustableTimeProvider.IsWaitingAsync(adding, Token);
        factory.Clock.ReleaseHeldReader();
        await making;

        Assert.Equal((false, StorageOutcome.Succeeded), (waited, (await adding).Outcome));
    }

    private async Task<(CharacterSummary Character, StorageOwner Owner)> CharacterAsync(CharacterKind kind = CharacterKind.Pc)
    {
        var character = await data.Roster.CreateCharacterAsync(withInbox: false);
        if (kind != CharacterKind.Pc)
        {
            var current = (await data.Roster.Characters.GetCharacterAsync(character.CharacterId, Token))!;
            character = (await data.Roster.Characters.UpdateCharacterAsync(current.CharacterId, current.Version,
                CharacterDefinitions.From(current) with { Kind = kind }, Token)).Value!;
        }

        return (character, new StorageOwner(character.CharacterId, (await data.Roster.CoreAsync()).NetworkId));
    }

    private async Task RemoveDefaultAsync(CharacterSummary character)
    {
        var current = (await data.Roster.Characters.GetCharacterAsync(character.CharacterId, Token))!;
        var result = await data.Roster.Characters.UpdateCharacterAsync(current.CharacterId, current.Version,
            CharacterDefinitions.From(current) with { HasDefaultNetwork = false }, Token);
        Assert.NotNull(result.Value);
    }

    private async Task MakeOtherDefaultAsync()
    {
        var other = await data.Roster.CreateNetworkAsync("deck");
        Assert.Equal(NetworkOutcome.Succeeded, (await Networks.MakeDefaultNetworkAsync(other.NetworkId, Token)).Outcome);
    }

    private async Task<IReadOnlyList<Guid>> NetworkIdsAsync(CharacterSummary character) =>
        (await data.Roster.Characters.GetCharacterAsync(character.CharacterId, Token))!.NetworkIds;
}
