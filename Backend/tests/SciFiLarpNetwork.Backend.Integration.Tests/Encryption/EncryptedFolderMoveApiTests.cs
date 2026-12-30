using System.Net;
using SciFiLarpNetwork.Backend.Tests.Integration.Api;
using SciFiLarpNetwork.Backend.Tests.Integration.Contacts;
using SciFiLarpNetwork.Backend.Tests.Integration.Devices;
using static SciFiLarpNetwork.Backend.Tests.Integration.Devices.DeviceApi;
using static SciFiLarpNetwork.Backend.Tests.Integration.Encryption.EncryptionTestData;

namespace SciFiLarpNetwork.Backend.Tests.Integration.Encryption;

/// <summary>Folders and files that enter an encrypted folder only by an encryption at its level (SPEC-73).</summary>
[Collection("EncryptedItems database")]
public sealed class EncryptedFolderMoveApiTests(AdministratorAuthenticationFactory factory) : IAsyncLifetime
{
    private const int VaultLevel = 3;

    private static readonly ErrorSnapshot Needed = new(HttpStatusCode.Conflict, "errors.encryptionNeeded");
    private static readonly ErrorSnapshot LevelTooLow = new(HttpStatusCode.Forbidden, "errors.encryptionLevelTooLow");

    private readonly EncryptionTestData _data = new(factory);

    public async ValueTask InitializeAsync() => await factory.ResetAsync();

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;

    [Fact]
    public async Task MoveWithoutAnApprovedRequestIsRefusedAndChangesNothing()
    {
        var (kira, _, vault) = await VaultAsync();
        var file = await _data.FileAsync(kira);

        using var response = await _data.MoveAsync(kira, file, vault.Id, 0, VaultLevel);

        Assert.Equal((Needed, null), (await ErrorAsync(response), await FolderOfAsync(kira, file)));
    }

    [Fact]
    public async Task MoveWithARequestNobodyApprovedIsRefused()
    {
        var (kira, _, vault) = await VaultAsync();
        var file = await _data.FileAsync(kira);
        var request = await RequestedMoveAsync(kira, file, vault);

        using var response = await _data.MoveAsync(kira, file, vault.Id, 0, VaultLevel, request.Id);

        Assert.Equal(ProofInvalid, await ErrorAsync(response));
    }

    [Fact]
    public async Task FileEntersTheFolderAfterTheGame()
    {
        var (kira, vex, vault) = await VaultAsync();
        var file = await _data.FileAsync(kira);
        var approved = await _data.ApprovedAsync(kira, vex, await RequestedMoveAsync(kira, file, vault), VaultLevel);

        using var response = await MovedAsync(kira, file, vault, approved);

        Assert.Equal((HttpStatusCode.OK, vault.Id), (response.StatusCode, await FolderOfAsync(kira, file)));
    }

    [Fact]
    public async Task FolderEntersWithItsContentsAtTheCostOfAFolder()
    {
        var (kira, vex, vault) = await VaultAsync();
        var folder = await FolderWithFilesAsync(kira, 3);
        var request = await RequestedMoveAsync(kira, folder, vault);

        Assert.Equal([KeyValuePair.Create(VaultLevel, 135L)], await _data.ChoicesAsync(vex, request.Code));
    }

    [Fact]
    public async Task FolderEntersAfterTheGame()
    {
        var (kira, vex, vault) = await VaultAsync();
        var folder = await FolderWithFilesAsync(kira, 3);
        var approved = await _data.ApprovedAsync(kira, vex, await RequestedMoveAsync(kira, folder, vault), VaultLevel);

        using var response = await MovedAsync(kira, folder, vault, approved);

        Assert.Equal((HttpStatusCode.OK, vault.Id), (response.StatusCode, await FolderOfAsync(kira, folder)));
    }

    [Fact]
    public async Task ItemStaysWhereItWasUntilTheOwnerConfirms()
    {
        var (kira, vex, vault) = await VaultAsync();
        var file = await _data.FileAsync(kira);

        await _data.ApprovedAsync(kira, vex, await RequestedMoveAsync(kira, file, vault), VaultLevel);

        Assert.Null(await FolderOfAsync(kira, file));
    }

    [Fact]
    public async Task HelperCannotChooseAnotherLevel()
    {
        var (kira, vex, vault) = await VaultAsync();
        var request = await RequestedMoveAsync(kira, await _data.FileAsync(kira), vault);

        using var response = await _data.ApproveAsync(vex, request.Id, level: VaultLevel - 1);

        Assert.Equal(LevelNotAllowed, await ErrorAsync(response));
    }

    [Fact]
    public async Task HelperBelowTheFoldersLevelIsToldTheLevelItNeeds()
    {
        var (kira, _, vault) = await VaultAsync();
        var request = await RequestedMoveAsync(kira, await _data.FileAsync(kira), vault);
        var jon = await _data.HelperAsync("Jon", "jon", level: 2);

        using var response = await _data.OpenAsync(jon, request.Code);

        Assert.Contains("This needs an encryption level of 3.",
            await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken), StringComparison.Ordinal);
    }

    [Fact]
    public async Task RefusalOfALowerHelperCarriesTheNeededLevel()
    {
        var (kira, _, vault) = await VaultAsync();
        var request = await RequestedMoveAsync(kira, await _data.FileAsync(kira), vault);
        var jon = await _data.HelperAsync("Jon", "jon", level: 2);

        using var response = await _data.OpenAsync(jon, request.Code);

        Assert.Contains("\"neededLevels\":[\"3\"]",
            await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken), StringComparison.Ordinal);
    }

    [Fact]
    public async Task AnotherHelperCanApproveAfterALowerOneWasRefused()
    {
        var (kira, vex, vault) = await VaultAsync();
        var request = await RequestedMoveAsync(kira, await _data.FileAsync(kira), vault);
        var jon = await _data.HelperAsync("Jon", "jon", level: 2);
        using var refused = await _data.OpenAsync(jon, request.Code);

        using var approval = await _data.ApproveAsync(vex, request.Id, level: VaultLevel);

        Assert.Equal((LevelTooLow, HttpStatusCode.OK), (await ErrorAsync(refused), approval.StatusCode));
    }

    [Fact]
    public async Task ApprovalForOneFolderDoesNotOpenAnother()
    {
        var (kira, vex, vault) = await VaultAsync();
        var other = await _data.EncryptedAsync(kira, vex, await _data.FolderAsync(kira, "Other"));
        var file = await _data.FileAsync(kira);
        var approved = await _data.ApprovedAsync(kira, vex, await RequestedMoveAsync(kira, file, vault), VaultLevel);

        using var response = await MovedAsync(kira, file, other, approved);

        Assert.Equal(ProofInvalid, await ErrorAsync(response));
    }

    [Fact]
    public async Task ApprovalOfAMoveDoesNotEncryptTheItemWhereItIs()
    {
        var (kira, vex, vault) = await VaultAsync();
        var file = await _data.FileAsync(kira);
        var approved = await _data.ApprovedAsync(kira, vex, await RequestedMoveAsync(kira, file, vault), VaultLevel);

        using var response = await _data.ConfirmAsync(kira, file, approved);

        Assert.Equal(ProofInvalid, await ErrorAsync(response));
    }

    [Fact]
    public async Task ApprovalMovesOnlyOnce()
    {
        var (kira, vex, vault) = await VaultAsync();
        var file = await _data.FileAsync(kira);
        var approved = await _data.ApprovedAsync(kira, vex, await RequestedMoveAsync(kira, file, vault), VaultLevel);
        using var first = await MovedAsync(kira, file, vault, approved);
        var inside = file with { Version = (await ReadAsync(first)).Property("version").GetInt64() };
        using var out_ = await _data.MoveAsync(kira, inside, null, VaultLevel, 0);
        var outside = file with { Version = (await ReadAsync(out_)).Property("version").GetInt64() };

        using var second = await MovedAsync(kira, outside, vault, approved);

        Assert.Equal(ProofInvalid, await ErrorAsync(second));
    }

    [Fact]
    public async Task FilesAddedToTheMovedFolderRefuseTheMove()
    {
        var (kira, vex, vault) = await VaultAsync();
        var folder = await FolderWithFilesAsync(kira, 3);
        var approved = await _data.ApprovedAsync(kira, vex, await RequestedMoveAsync(kira, folder, vault), VaultLevel);
        await _data.FileAsync(kira, "Late", folder.Id);

        using var response = await MovedAsync(kira, folder, vault, approved);

        Assert.Equal(ContentGrew, await ErrorAsync(response));
    }

    [Fact]
    public async Task FolderRaisedAfterTheApprovalRefusesTheMove()
    {
        var (kira, vex, vault) = await VaultAsync();
        var file = await _data.FileAsync(kira);
        var approved = await _data.ApprovedAsync(kira, vex, await RequestedMoveAsync(kira, file, vault), VaultLevel);
        await _data.EncryptedAsync(kira, await _data.HelperAsync("Jon", "jon", level: VaultLevel + 1), vault);

        using var response = await _data.MoveAsync(kira, file, vault.Id, 0, VaultLevel + 1, approved.Id);

        Assert.Equal(ContentGrew, await ErrorAsync(response));
    }

    [Fact]
    public async Task FileAlreadyAtTheFoldersLevelNeedsNoGame()
    {
        var (kira, vex, vault) = await VaultAsync();
        var file = await _data.EncryptedAsync(kira, vex, await _data.FileAsync(kira));

        using var response = await _data.MoveAsync(kira, file, vault.Id, VaultLevel, VaultLevel);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task EmptyFolderEntersWithoutAGame()
    {
        var (kira, _, vault) = await VaultAsync();
        var folder = await _data.FolderAsync(kira, "Empty");

        using var response = await _data.MoveAsync(kira, folder, vault.Id, 0, VaultLevel);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task MoveThatNeedsNoGameGetsNoRequest()
    {
        var (kira, _, vault) = await VaultAsync();

        using var response = await _data.RequestMoveAsync(kira, await _data.FolderAsync(kira, "Empty"), vault.Id);

        Assert.Equal(LevelsChanged, await ErrorAsync(response));
    }

    [Fact]
    public async Task NameUsedInTheFolderIsToldBeforeTheGame()
    {
        var (kira, vex, vault) = await VaultAsync();
        var first = await _data.FileAsync(kira);
        var approved = await _data.ApprovedAsync(kira, vex, await RequestedMoveAsync(kira, first, vault), VaultLevel);
        using var moved = await MovedAsync(kira, first, vault, approved);

        using var response = await _data.RequestMoveAsync(kira, await _data.FileAsync(kira), vault.Id);

        Assert.Equal(new ErrorSnapshot(HttpStatusCode.Conflict, "errors.storageNameUsedInFolder"), await ErrorAsync(response));
    }

    [Fact]
    public async Task NewFileInAnEncryptedFolderIsSavedAtTheTop()
    {
        var (kira, _, vault) = await VaultAsync();

        var file = await _data.FileAsync(kira, parentFolderId: vault.Id);

        Assert.Null(await FolderOfAsync(kira, file));
    }

    [Fact]
    public async Task NewFileSavedAtTheTopGetsAFreeName()
    {
        var (kira, _, vault) = await VaultAsync();
        await _data.FileAsync(kira);

        var file = await _data.FileAsync(kira, parentFolderId: vault.Id);

        Assert.NotEqual("Memo", (await _data.ListedAsync(kira, file)).GetProperty("title").GetString());
    }

    [Fact]
    public async Task NewEmptyFolderInAnEncryptedFolderNeedsNoGame()
    {
        var (kira, _, vault) = await VaultAsync();

        var folder = await _data.FolderAsync(kira, "Inner", vault.Id);

        Assert.Equal(vault.Id, await FolderOfAsync(kira, folder));
    }

    [Fact]
    public async Task ChangedTextOfAFileInAnEncryptedFolderNeedsNoGame()
    {
        var (kira, vex) = await OwnerAndHelperAsync();
        var folder = await _data.FolderAsync(kira);
        var file = await _data.FileAsync(kira, parentFolderId: folder.Id);
        await _data.EncryptedAsync(kira, vex, folder);

        using var response = await _data.Characters.SendAsync(kira, HttpMethod.Put, file.Path,
            new { requestId = Guid.NewGuid(), version = file.Version, title = "Memo", body = "Hide." });

        Assert.Equal((HttpStatusCode.OK, folder.Id), (response.StatusCode, await FolderOfAsync(kira, file)));
    }

    [Fact]
    public async Task ApprovedMoveHasNothingToCompareOnceItsFolderIsRemoved()
    {
        var (kira, vex, vault) = await VaultAsync();
        var request = await RequestedMoveAsync(kira, await _data.FileAsync(kira), vault);
        await _data.ApprovedAsync(kira, vex, request, VaultLevel);
        using var removed = await _data.Characters.SendAsync(kira, HttpMethod.Delete, vault.Path,
            new { requestId = Guid.NewGuid(), version = vault.Version });

        Assert.Equal((HttpStatusCode.OK, null), (removed.StatusCode, (await _data.CheckAsync(kira, request.Id)).Comparison));
    }

    private async Task<(SignedInCharacter Owner, SignedInCharacter Helper)> OwnerAndHelperAsync() =>
        (await _data.Characters.SignedInAsync(), await _data.HelperAsync(level: VaultLevel));

    /// <summary>An owner with an empty folder encrypted at <see cref="VaultLevel"/>, and the helper who encrypted it.</summary>
    private async Task<(SignedInCharacter Owner, SignedInCharacter Helper, ItemSnapshot Vault)> VaultAsync()
    {
        var (owner, helper) = await OwnerAndHelperAsync();
        return (owner, helper, await _data.EncryptedAsync(owner, helper, await _data.FolderAsync(owner, "Vault")));
    }

    private async Task<ItemSnapshot> FolderWithFilesAsync(SignedInCharacter owner, int files)
    {
        var folder = await _data.FolderAsync(owner);
        for (var index = 0; index < files; index++)
        {
            await _data.FileAsync(owner, $"File {index}", folder.Id);
        }

        return folder;
    }

    private async Task<RequestSnapshot> RequestedMoveAsync(SignedInCharacter owner, ItemSnapshot item, ItemSnapshot folder) =>
        await RequestedAsync(await _data.RequestMoveAsync(owner, item, folder.Id));

    private Task<HttpResponseMessage> MovedAsync(SignedInCharacter owner, ItemSnapshot item, ItemSnapshot folder,
        RequestSnapshot approved) =>
        _data.MoveAsync(owner, item, folder.Id, 0, VaultLevel, approved.Id);

    private async Task<Guid?> FolderOfAsync(SignedInCharacter owner, ItemSnapshot item) =>
        (await _data.ListedAsync(owner, item)).TryGetProperty("parentFolderId", out var folderId) ? folderId.GetGuid() : null;
}
