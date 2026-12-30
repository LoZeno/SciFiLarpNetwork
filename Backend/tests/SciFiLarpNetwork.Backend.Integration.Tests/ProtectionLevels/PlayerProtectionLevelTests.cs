using System.Net;
using Microsoft.Extensions.DependencyInjection;
using SciFiLarpNetwork.Backend.Application.Players;
using SciFiLarpNetwork.Backend.Application.Storages.CharacterStorages;
using SciFiLarpNetwork.Backend.Domain.Events.EncryptionEvents;
using SciFiLarpNetwork.Backend.Tests.Integration.Api;
using SciFiLarpNetwork.Backend.Tests.Integration.Contacts;
using SciFiLarpNetwork.Backend.Tests.Integration.Devices;
using SciFiLarpNetwork.Backend.Tests.Integration.Players;
using static SciFiLarpNetwork.Backend.Tests.Integration.Devices.DeviceApi;
using static SciFiLarpNetwork.Backend.Tests.Integration.Encryption.EncryptionTestData;

namespace SciFiLarpNetwork.Backend.Tests.Integration.ProtectionLevels;

/// <summary>Players who encrypt their whole inbox or Storage (SPEC-69).</summary>
[Collection("ProtectionLevels database")]
public sealed class PlayerProtectionLevelTests(AdministratorAuthenticationFactory factory) : IAsyncLifetime
{
    private static readonly string[] Addresses = ["#vex@public"];

    private readonly ProtectionLevelTestData _data = new(factory);

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    public async ValueTask InitializeAsync() => await factory.ResetAsync();

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;

    [Fact]
    public async Task InboxAndStorageAreNotProtectedAtFirst()
    {
        var kira = await _data.Characters.SignedInAsync();

        Assert.Equal((0, 0), await _data.BothShownAsync(kira));
    }

    [Theory]
    [InlineData("inbox", 2, 0)]
    [InlineData("storage", 0, 2)]
    public async Task EncryptingOneLeavesTheOther(string kind, int inboxLevel, int storageLevel)
    {
        var (kira, vex) = await _data.OwnerAndHelperAsync();

        await EncryptAsync(kira, vex, kind);

        Assert.Equal((inboxLevel, storageLevel), await _data.BothShownAsync(kira));
    }

    [Theory]
    [InlineData("inbox")]
    [InlineData("storage")]
    public async Task LowerLevelIsComparedAndSaved(string kind)
    {
        var (kira, vex) = await _data.OwnerAndHelperAsync(level: 1);
        var item = ProtectionLevelTestData.Of(kind);
        await _data.SetAsync(kira, item, 3);
        var approved = await _data.Encryption.ApprovedAsync(kira, vex, item);

        using var confirmed = await _data.Encryption.ConfirmAsync(kira, item, approved);

        Assert.Equal((3, 1, HttpStatusCode.OK, 1), (approved.Comparison?.Before, approved.Comparison?.After,
            confirmed.StatusCode, await _data.ShownAsync(kira, item)));
    }

    [Theory]
    [InlineData("inbox")]
    [InlineData("storage")]
    public async Task HelperSeesTheKindAndTheInboxNameButNoCharacter(string kind)
    {
        var (kira, vex) = await _data.OwnerAndHelperAsync();
        var request = await _data.Encryption.RequestAsync(kira, ProtectionLevelTestData.Of(kind));

        using var response = await _data.Encryption.OpenAsync(vex, request.Code);

        var body = await response.Content.ReadAsStringAsync(Token);
        Assert.Equal((true, true, false), (body.Contains($"\"itemKind\":\"{kind}\"", StringComparison.Ordinal),
            body.Contains("\"kira\"", StringComparison.Ordinal), body.Contains("Kira", StringComparison.Ordinal)));
    }

    [Theory]
    [InlineData("inbox")]
    [InlineData("storage")]
    public async Task ApprovalEncryptsOnlyOnce(string kind)
    {
        var (kira, vex) = await _data.OwnerAndHelperAsync();
        var item = ProtectionLevelTestData.Of(kind);
        var approved = await _data.Encryption.ApprovedAsync(kira, vex, item);
        using var first = await _data.Encryption.ConfirmAsync(kira, item, approved);

        using var second = await _data.Encryption.ConfirmAsync(kira, item, approved);

        Assert.Equal((HttpStatusCode.OK, ProofInvalid), (first.StatusCode, await ErrorAsync(second)));
    }

    [Fact]
    public async Task OfTwoInboxConfirmationsAtTheSameMomentOneIsSaved()
    {
        var (kira, vex) = await _data.OwnerAndHelperAsync();
        var inbox = ProtectionLevelTestData.Inbox;
        var approved = await _data.Encryption.ApprovedAsync(kira, vex, inbox);

        var answers = await Task.WhenAll(_data.Encryption.ConfirmAsync(kira, inbox, approved),
            _data.Encryption.ConfirmAsync(kira, inbox, approved));

        Assert.Single(answers, answer => answer.StatusCode == HttpStatusCode.OK);
        Assert.Single(await _data.Encryption.EventsAsync<EncryptionRequestUsed>(approved.Id));
    }

    [Theory]
    [InlineData("inbox")]
    [InlineData("storage")]
    public async Task RepeatedConfirmationAnswersItsFirstResult(string kind)
    {
        var (kira, vex) = await _data.OwnerAndHelperAsync();
        var item = ProtectionLevelTestData.Of(kind);
        var approved = await _data.Encryption.ApprovedAsync(kira, vex, item);
        var requestId = Guid.NewGuid();
        using var first = await _data.Encryption.ConfirmAsync(kira, item, approved, requestId);

        using var again = await _data.Encryption.ConfirmAsync(kira, item, approved, requestId);

        Assert.Equal((HttpStatusCode.OK, HttpStatusCode.OK), (first.StatusCode, again.StatusCode));
    }

    [Theory]
    [InlineData("inbox")]
    [InlineData("storage")]
    public async Task ClosingAConfirmationTellsWhetherItWasSaved(string kind)
    {
        var (kira, vex) = await _data.OwnerAndHelperAsync();
        var item = ProtectionLevelTestData.Of(kind);
        var requestId = Guid.NewGuid();
        using var saved = await _data.Encryption.ConfirmAsync(kira, item,
            await _data.Encryption.ApprovedAsync(kira, vex, item), requestId);
        var (path, action) = kind == "inbox" ? (MailboxPath, "encryptInbox") : (StoragePath, "encryptStorage");

        using var closed = await _data.Encryption.PostAsync(kira, $"{path}/closed-requests", new { requestId, action });

        Assert.True((await ReadAsync(closed)).Property("succeeded").GetBoolean());
    }

    [Theory]
    [InlineData("inbox")]
    [InlineData("storage")]
    public async Task ConfirmationClosedBeforeItArrivedSavesNothing(string kind)
    {
        var (kira, vex) = await _data.OwnerAndHelperAsync();
        var item = ProtectionLevelTestData.Of(kind);
        var approved = await _data.Encryption.ApprovedAsync(kira, vex, item);
        var requestId = Guid.NewGuid();
        var (path, action) = kind == "inbox" ? (MailboxPath, "encryptInbox") : (StoragePath, "encryptStorage");
        using var closed = await _data.Encryption.PostAsync(kira, $"{path}/closed-requests", new { requestId, action });

        using var late = await _data.Encryption.ConfirmAsync(kira, item, approved, requestId);

        Assert.Equal((HttpStatusCode.Conflict, 0), (late.StatusCode, await _data.ShownAsync(kira, item)));
    }

    [Theory]
    [InlineData("inbox", "storage")]
    [InlineData("storage", "inbox")]
    public async Task ApprovalForOneDoesNotEncryptTheOther(string approvedKind, string otherKind)
    {
        var (kira, vex) = await _data.OwnerAndHelperAsync();
        var approved = await _data.Encryption.ApprovedAsync(kira, vex, ProtectionLevelTestData.Of(approvedKind));

        using var response = await _data.Encryption.ConfirmAsync(kira, ProtectionLevelTestData.Of(otherKind), approved);

        Assert.Equal(ProofInvalid, await ErrorAsync(response));
    }

    [Theory]
    [InlineData("inbox")]
    [InlineData("storage")]
    public async Task LevelSetByAGameMasterMeanwhileIsShownBeforeItIsReplaced(string kind)
    {
        var (kira, vex) = await _data.OwnerAndHelperAsync();
        var item = ProtectionLevelTestData.Of(kind);
        var approved = await _data.Encryption.ApprovedAsync(kira, vex, item);
        await _data.SetAsync(kira, item, 5);

        using var response = await _data.Encryption.ConfirmAsync(kira, item, approved);

        var shown = (await _data.Encryption.CheckAsync(kira, approved.Id)).Comparison;
        Assert.Equal((LevelsChanged, 5, 2, 5),
            (await ErrorAsync(response), shown?.Before, shown?.After, await _data.ShownAsync(kira, item)));
    }

    [Theory]
    [InlineData("inbox")]
    [InlineData("storage")]
    public async Task ApprovalStillWorksAfterTheLevelsChanged(string kind)
    {
        var (kira, vex) = await _data.OwnerAndHelperAsync();
        var item = ProtectionLevelTestData.Of(kind);
        var approved = await _data.Encryption.ApprovedAsync(kira, vex, item);
        await _data.SetAsync(kira, item, 5);
        using var refused = await _data.Encryption.ConfirmAsync(kira, item, approved);

        using var confirmed = await _data.Encryption.ConfirmAsync(kira, item,
            await _data.Encryption.CheckAsync(kira, approved.Id));

        Assert.Equal((HttpStatusCode.OK, 2), (confirmed.StatusCode, await _data.ShownAsync(kira, item)));
    }

    [Fact]
    public async Task ChangedFilesDoNotDisturbTheConfirmationOfTheStorage()
    {
        var (kira, vex) = await _data.OwnerAndHelperAsync();
        var approved = await _data.Encryption.ApprovedAsync(kira, vex, ProtectionLevelTestData.Storage);
        await _data.Encryption.FileAsync(kira);

        using var response = await _data.Encryption.ConfirmAsync(kira, ProtectionLevelTestData.Storage, approved);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task ClosedInboxGetsNoRequest()
    {
        var kira = await _data.Characters.SignedInAsync(inbox: null);

        using var response = await _data.Encryption.PostAsync(kira, $"{MailboxPath}/inbox/encryption-requests");

        Assert.Equal(new ErrorSnapshot(HttpStatusCode.Conflict, "errors.noSenderInbox"), await ErrorAsync(response));
    }

    [Fact]
    public async Task ClosedAndReopenedInboxKeepsItsLevel()
    {
        var kira = await _data.Characters.SignedInAsync();
        await _data.SetAsync(kira, ProtectionLevelTestData.Inbox, 3);

        await _data.Characters.ChangeInboxAsync(kira, "kira", isOpen: false);
        await _data.Characters.ChangeInboxAsync(kira, "kira", isOpen: true);

        Assert.Equal(3, await _data.ShownAsync(kira, ProtectionLevelTestData.Inbox));
    }

    [Fact]
    public async Task LostAndRegainedNetworkKeepsBothLevels()
    {
        var elsewhere = await _data.Characters.SignedInElsewhereAsync(await _data.Characters.SignedInAsync(), "dock");
        var networkId = Assert.Single((await _data.CharacterAsync(elsewhere))!.NetworkIds);
        await ChangeAsync(elsewhere, definition => definition with { Inboxes = [new InboxInput(networkId, true, "kira", 3)] });
        await _data.Encryption.FileAsync(elsewhere);
        await StorageLevelOnAsync(elsewhere, networkId, 4);

        await ChangeAsync(elsewhere, definition => definition with { NetworkIds = [], Inboxes = [] });
        await ChangeAsync(elsewhere, definition => definition with { NetworkIds = [networkId] });

        var inbox = (await _data.CharacterAsync(elsewhere))!.Inboxes.Single(inbox => inbox.NetworkId == networkId);
        var storage = await _data.Storages.GetStorageAsync(elsewhere.Summary.CharacterId, networkId, Token);
        Assert.Equal((3, 4), (inbox.ProtectionLevel, storage?.ProtectionLevel));
    }

    [Fact]
    public async Task FileLevelBelowTheStoragesLevelHasNoEffect()
    {
        var (kira, vex) = await _data.OwnerAndHelperAsync(level: 2);
        await _data.SetAsync(kira, ProtectionLevelTestData.Storage, 3);

        var approved = await _data.Encryption.ApprovedAsync(kira, vex, await _data.Encryption.FileAsync(kira));

        Assert.Equal((3, 3), (approved.Comparison?.Before, approved.Comparison?.After));
    }

    [Fact]
    public async Task MoveOutOfALowerFolderToTheTopOfAProtectedStorageLowersNothing()
    {
        var (kira, vex) = await _data.OwnerAndHelperAsync(level: 2);
        var folder = await _data.Encryption.FolderAsync(kira);
        var file = await _data.Encryption.FileAsync(kira, parentFolderId: folder.Id);
        await _data.Encryption.EncryptedAsync(kira, vex, folder);
        await _data.SetAsync(kira, ProtectionLevelTestData.Storage, 3);

        using var response = await _data.Encryption.MoveAsync(kira, file, null, 3, 3);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task MoveSavesNothingAfterTheStoragesLevelChanged()
    {
        var kira = await _data.Characters.SignedInAsync();
        var folder = await _data.Encryption.FolderAsync(kira);
        var file = await _data.Encryption.FileAsync(kira, parentFolderId: folder.Id);
        await _data.SetAsync(kira, ProtectionLevelTestData.Storage, 3);

        using var response = await _data.Encryption.MoveAsync(kira, file, null, 0, 0);

        Assert.Equal(LevelsChanged, await ErrorAsync(response));
    }

    [Fact]
    public async Task StoragesLevelDoesNotCountForAnAttachment()
    {
        var (kira, _) = await _data.OwnerAndHelperAsync();
        var file = await _data.Encryption.FileAsync(kira);
        await _data.SetAsync(kira, ProtectionLevelTestData.Storage, 3);

        using var response = await _data.Encryption.PostAsync(kira, $"{MailboxPath}/sent", new
        {
            requestId = Guid.NewGuid(),
            addresses = Addresses,
            title = "Supply run",
            body = "Meet at the dock.",
            attachmentFileIds = new[] { file.Id }
        });

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
    }

    private async Task EncryptAsync(SignedInCharacter owner, SignedInCharacter helper, string kind)
    {
        var item = ProtectionLevelTestData.Of(kind);
        using var response = await _data.Encryption.ConfirmAsync(owner, item,
            await _data.Encryption.ApprovedAsync(owner, helper, item));
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    private async Task StorageLevelOnAsync(SignedInCharacter character, Guid networkId, int level)
    {
        var levels = factory.Services.GetRequiredService<ICharacterStorageLevelService>();
        Assert.Equal(RosterOutcome.Succeeded, (await levels.SetLevelAsync(character.Summary.CharacterId, networkId,
            new StorageLevelChange(1, level), Token)).Outcome);
    }

    private async Task ChangeAsync(SignedInCharacter character, Func<CharacterDefinition, CharacterDefinition> change)
    {
        var current = (await _data.CharacterAsync(character))!;
        Assert.Equal(RosterOutcome.Succeeded, (await _data.Roster.UpdateCharacterAsync(current.CharacterId, current.Version,
            change(CharacterDefinitions.From(current)), Token)).Outcome);
    }
}
