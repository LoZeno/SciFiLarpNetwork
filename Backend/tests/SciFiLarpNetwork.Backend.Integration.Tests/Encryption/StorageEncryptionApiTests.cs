using System.Net;
using SciFiLarpNetwork.Backend.Domain.Events.EncryptionEvents;
using SciFiLarpNetwork.Backend.Tests.Integration.Api;
using SciFiLarpNetwork.Backend.Tests.Integration.Contacts;
using SciFiLarpNetwork.Backend.Tests.Integration.Devices;
using static SciFiLarpNetwork.Backend.Tests.Integration.Devices.DeviceApi;
using static SciFiLarpNetwork.Backend.Tests.Integration.Encryption.EncryptionTestData;

namespace SciFiLarpNetwork.Backend.Tests.Integration.Encryption;

/// <summary>Confirming the encryption of folders and files, and moves between levels (WEBFORM-08).</summary>
[Collection("EncryptedItems database")]
public sealed class StorageEncryptionApiTests(AdministratorAuthenticationFactory factory) : IAsyncLifetime
{
    private static readonly ErrorSnapshot NotFound = new(HttpStatusCode.NotFound, "errors.notFound");

    private readonly EncryptionTestData data = new(factory);

    public async ValueTask InitializeAsync() => await factory.ResetAsync();

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;

    [Fact]
    public async Task ConfirmationSavesTheHelpersLevelOnAFile()
    {
        var (kira, vex) = await OwnerAndHelperAsync(level: 2);
        var file = await data.FileAsync(kira);

        await data.EncryptedAsync(kira, vex, file);

        Assert.Equal(2, await data.LevelAsync(kira, file));
    }

    [Fact]
    public async Task ConfirmationSavesTheHelpersLevelOnAFolder()
    {
        var (kira, vex) = await OwnerAndHelperAsync(level: 2);
        var folder = await data.FolderAsync(kira);

        await data.EncryptedAsync(kira, vex, folder);

        Assert.Equal(2, await data.LevelAsync(kira, folder));
    }

    [Fact]
    public async Task EncryptionIsNoChangeOfTheFile()
    {
        var (kira, vex) = await OwnerAndHelperAsync();
        var file = await data.FileAsync(kira);
        var before = (await data.ListedAsync(kira, file)).GetProperty("changedAtUtc").GetDateTimeOffset();
        factory.Clock.Advance(TimeSpan.FromMinutes(1));

        await data.EncryptedAsync(kira, vex, file);

        Assert.Equal(before, (await data.ListedAsync(kira, file)).GetProperty("changedAtUtc").GetDateTimeOffset());
    }

    [Fact]
    public async Task FirstLevelAtTheTopIsComparedWithLevelZero()
    {
        var (kira, vex) = await OwnerAndHelperAsync();

        var approved = await data.ApprovedAsync(kira, vex, await data.FileAsync(kira));

        Assert.Equal((0, 1), (approved.Comparison?.Before, approved.Comparison?.After));
    }

    [Fact]
    public async Task ItemInAFolderIsComparedWithTheFoldersAboveIt()
    {
        var (kira, vex) = await OwnerAndHelperAsync(level: 2);
        var folder = await data.FolderAsync(kira);
        var file = await data.FileAsync(kira, parentFolderId: folder.Id);
        await data.EncryptedAsync(kira, vex, folder);
        var jon = await data.HelperAsync("Jon", "jon");

        var approved = await data.ApprovedAsync(kira, jon, file);

        Assert.Equal((2, 2), (approved.Comparison?.Before, approved.Comparison?.After));
    }

    [Fact]
    public async Task LowerLevelInsideAFolderIsComparedByTheEffectiveLevel()
    {
        var (kira, vex) = await OwnerAndHelperAsync(level: 3);
        var folder = await data.FolderAsync(kira);
        var file = await data.EncryptedAsync(kira, vex, await data.FileAsync(kira, parentFolderId: folder.Id));
        var jon = await data.HelperAsync("Jon", "jon", level: 2);
        await data.EncryptedAsync(kira, jon, folder);

        var approved = await data.ApprovedAsync(kira, jon, file);

        Assert.Equal((3, 2), (approved.Comparison?.Before, approved.Comparison?.After));
    }

    [Fact]
    public async Task RepeatedConfirmationAnswersItsFirstResult()
    {
        var (kira, vex) = await OwnerAndHelperAsync();
        var file = await data.FileAsync(kira);
        var approved = await data.ApprovedAsync(kira, vex, file);
        var requestId = Guid.NewGuid();

        var first = await ReadAsync(await data.ConfirmAsync(kira, file, approved, requestId));
        var again = await ReadAsync(await data.ConfirmAsync(kira, file, approved, requestId));

        Assert.Equal(first.Property("version").GetInt64(), again.Property("version").GetInt64());
    }

    [Fact]
    public async Task UsedRequestEncryptsNothingMore()
    {
        var (kira, vex) = await OwnerAndHelperAsync();
        var file = await data.FileAsync(kira);
        var approved = await data.ApprovedAsync(kira, vex, file);
        using var first = await data.ConfirmAsync(kira, file, approved);

        using var second = await data.ConfirmAsync(kira, file, approved);

        Assert.Equal(ProofInvalid, await ErrorAsync(second));
    }

    [Fact]
    public async Task OfTwoConfirmationsAtTheSameMomentOneIsSaved()
    {
        var (kira, vex) = await OwnerAndHelperAsync();
        var file = await data.FileAsync(kira);
        var approved = await data.ApprovedAsync(kira, vex, file);

        var answers = await Task.WhenAll(data.ConfirmAsync(kira, file, approved), data.ConfirmAsync(kira, file, approved));

        var refused = Assert.Single(answers, answer => answer.StatusCode != HttpStatusCode.OK);
        Assert.Equal((ProofInvalid, 1),
            (await ErrorAsync(refused), (await data.EventsAsync<EncryptionRequestUsed>(approved.Id)).Count));
    }

    [Fact]
    public async Task UnapprovedRequestEncryptsNothing()
    {
        var kira = await data.Characters.SignedInAsync();
        var file = await data.FileAsync(kira);

        using var response = await data.ConfirmAsync(kira, file, await data.RequestAsync(kira, file));

        Assert.Equal(ProofInvalid, await ErrorAsync(response));
    }

    [Fact]
    public async Task ExpiredApprovalEncryptsNothing()
    {
        var (kira, vex) = await OwnerAndHelperAsync();
        var file = await data.FileAsync(kira);
        var approved = await data.ApprovedAsync(kira, vex, file);
        factory.Clock.Advance(TimeSpan.FromMinutes(31));

        using var response = await data.ConfirmAsync(kira, file, approved);

        Assert.Equal((ProofInvalid, 0), (await ErrorAsync(response), await data.LevelAsync(kira, file)));
    }

    [Fact]
    public async Task ApprovalCanBeConfirmedAlmostHalfAnHourLater()
    {
        var (kira, vex) = await OwnerAndHelperAsync();
        var file = await data.FileAsync(kira);
        var approved = await data.ApprovedAsync(kira, vex, file);
        factory.Clock.Advance(TimeSpan.FromMinutes(29));

        using var response = await data.ConfirmAsync(kira, file, approved);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task CancelledApprovalEncryptsNothing()
    {
        var (kira, vex) = await OwnerAndHelperAsync();
        var file = await data.FileAsync(kira);
        var approved = await data.ApprovedAsync(kira, vex, file);
        using var cancelled = await data.CancelAsync(kira, approved.Id);

        using var response = await data.ConfirmAsync(kira, file, approved);

        Assert.Equal((HttpStatusCode.NoContent, ProofInvalid), (cancelled.StatusCode, await ErrorAsync(response)));
    }

    [Fact]
    public async Task ApprovalForOneFileEncryptsNoOther()
    {
        var (kira, vex) = await OwnerAndHelperAsync();
        var approved = await data.ApprovedAsync(kira, vex, await data.FileAsync(kira));

        using var response = await data.ConfirmAsync(kira, await data.FileAsync(kira, "Orders"), approved);

        Assert.Equal(ProofInvalid, await ErrorAsync(response));
    }

    [Fact]
    public async Task ApprovalIsRefusedOnAnotherDeviceOfTheOwner()
    {
        var (kira, vex) = await OwnerAndHelperAsync();
        var file = await data.FileAsync(kira);
        var approved = await data.ApprovedAsync(kira, vex, file);
        var elsewhere = await data.Characters.SignedInAgainAsync(kira);

        using var response = await data.ConfirmAsync(elsewhere, file, approved);

        Assert.Equal(ProofInvalid, await ErrorAsync(response));
    }

    [Fact]
    public async Task ItemEncryptedOnAnotherDeviceMeanwhileShowsTheNewComparison()
    {
        var (kira, vex) = await OwnerAndHelperAsync();
        var file = await data.FileAsync(kira);
        var approved = await data.ApprovedAsync(kira, vex, file);
        var jon = await data.HelperAsync("Jon", "jon", level: 3);
        await data.EncryptedAsync(await data.Characters.SignedInAgainAsync(kira), jon, file);

        using var response = await data.ConfirmAsync(kira, file, approved);

        var shown = (await data.CheckAsync(kira, approved.Id)).Comparison;
        Assert.Equal((LevelsChanged, 3, 1, 3),
            (await ErrorAsync(response), shown?.Before, shown?.After, await data.LevelAsync(kira, file)));
    }

    [Fact]
    public async Task ItemMovedMeanwhileIsConfirmedAgainWithTheSameApproval()
    {
        var (kira, vex) = await OwnerAndHelperAsync();
        var file = await data.FileAsync(kira);
        var folder = await data.FolderAsync(kira);
        var approved = await data.ApprovedAsync(kira, vex, file);
        using var moved = await data.MoveAsync(kira, file, folder.Id, 0, 0);
        using var refused = await data.ConfirmAsync(kira, file, approved);

        using var confirmed = await data.ConfirmAsync(kira, file, await data.CheckAsync(kira, approved.Id));

        Assert.Equal((HttpStatusCode.OK, LevelsChanged, HttpStatusCode.OK),
            (moved.StatusCode, await ErrorAsync(refused), confirmed.StatusCode));
    }

    [Fact]
    public async Task ItemRemovedMeanwhileIsNotFoundAndCancelsTheRequest()
    {
        var (kira, vex) = await OwnerAndHelperAsync();
        var file = await data.FileAsync(kira);
        var approved = await data.ApprovedAsync(kira, vex, file);
        using var removed = await data.Characters.SendAsync(kira, HttpMethod.Delete, file.Path,
            new { requestId = Guid.NewGuid(), version = file.Version });

        using var response = await data.ConfirmAsync(kira, file, approved);

        Assert.Equal((HttpStatusCode.OK, NotFound, "cancelled"),
            (removed.StatusCode, await ErrorAsync(response), (await data.CheckAsync(kira, approved.Id)).State));
    }

    [Fact]
    public async Task MoveOutOfAnEncryptedFolderCarriesTheLevelsThePlayerSaw()
    {
        var (kira, vex) = await OwnerAndHelperAsync(level: 2);
        var folder = await data.FolderAsync(kira);
        var file = await data.FileAsync(kira, parentFolderId: folder.Id);
        await data.EncryptedAsync(kira, vex, folder);

        using var response = await data.MoveAsync(kira, file, null, 2, 0);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task MoveSavesNothingAfterTheDestinationsLevelChanged()
    {
        var (kira, vex) = await OwnerAndHelperAsync(level: 2);
        var folder = await data.FolderAsync(kira);
        var file = await data.FileAsync(kira);
        await data.EncryptedAsync(kira, vex, folder);

        using var response = await data.MoveAsync(kira, file, folder.Id, 0, 0);

        Assert.Equal((LevelsChanged, false),
            (await ErrorAsync(response), (await data.ListedAsync(kira, file)).TryGetProperty("parentFolderId", out _)));
    }

    [Fact]
    public async Task FolderWithAnEncryptedFileKeepsTheFilesLevelWhenItMoves()
    {
        var (kira, vex) = await OwnerAndHelperAsync(level: 2);
        var outer = await data.FolderAsync(kira, "Outer");
        var folder = await data.FolderAsync(kira);
        var file = await data.FileAsync(kira, parentFolderId: folder.Id);
        await data.EncryptedAsync(kira, vex, file);

        using var response = await data.MoveAsync(kira, folder, outer.Id, 0, 0);

        Assert.Equal((HttpStatusCode.OK, 2), (response.StatusCode, await data.LevelAsync(kira, file)));
    }

    [Fact]
    public async Task ManagementListsTheEncryptionsNewestFirst()
    {
        var (kira, vex) = await OwnerAndHelperAsync();
        var jon = await data.HelperAsync("Jon", "jon", level: 2);
        var file = await data.EncryptedAsync(kira, vex, await data.FileAsync(kira));
        factory.Clock.Advance(TimeSpan.FromMinutes(1));
        await data.EncryptedAsync(kira, jon, file);
        using var client = CreateClient(factory);
        var administrator = await AdministratorAuthenticationFactory.SignInAsync(client, "local-admin-password-1");
        using var session = await data.Characters.SendAsync(kira, HttpMethod.Get, "/local/api/v1/device/character-session");
        var networkId = (await ReadAsync(session)).Property("networkId").GetGuid();

        using var response = await SendAsync(client, HttpMethod.Get,
            $"/local/api/v1/characters/{kira.Summary.CharacterId:D}/storages/{networkId:D}/files/{file.Id:D}", administrator);

        var history = (await ReadAsync(response)).Property("file").GetProperty("encryptions").EnumerateArray();
        Assert.Equal([("Jon", 2), ("Vex", 1)], history.Select(encryption =>
            (encryption.GetProperty("helperName").GetString(), encryption.GetProperty("level").GetInt32())));
    }

    private async Task<(SignedInCharacter Owner, SignedInCharacter Helper)> OwnerAndHelperAsync(int level = 1) =>
        (await data.Characters.SignedInAsync(), await data.HelperAsync(level: level));
}
