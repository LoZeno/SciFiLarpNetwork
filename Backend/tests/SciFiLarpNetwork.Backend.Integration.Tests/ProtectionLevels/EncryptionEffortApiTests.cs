using System.Net;
using SciFiLarpNetwork.Backend.Domain.GameSettings;
using SciFiLarpNetwork.Backend.Tests.Integration.Api;
using SciFiLarpNetwork.Backend.Tests.Integration.Contacts;
using SciFiLarpNetwork.Backend.Tests.Integration.Devices;
using SciFiLarpNetwork.Backend.Tests.Integration.Encryption;
using static SciFiLarpNetwork.Backend.Tests.Integration.Devices.DeviceApi;
using static SciFiLarpNetwork.Backend.Tests.Integration.Encryption.EncryptionTestData;

namespace SciFiLarpNetwork.Backend.Tests.Integration.ProtectionLevels;

/// <summary>What an encryption takes by what it covers, and what happens when that grows meanwhile (SPEC-73).</summary>
[Collection("ProtectionLevels database")]
public sealed class EncryptionEffortApiTests(AdministratorAuthenticationFactory factory) : IAsyncLifetime
{
    private readonly ProtectionLevelTestData _data = new(factory);

    public async ValueTask InitializeAsync() => await factory.ResetAsync();

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;

    [Fact]
    public async Task FolderCountsTheFilesAtEveryDepth()
    {
        var (kira, vex) = await _data.OwnerAndHelperAsync(level: 3);
        var folder = await _data.Encryption.FolderAsync(kira);
        foreach (var name in new[] { "One", "Two" })
        {
            await AddFilesAsync(kira, 3, (await _data.Encryption.FolderAsync(kira, name, folder.Id)).Id);
        }

        Assert.Equal(270, (await TimesAsync(kira, vex, folder))[3]);
    }

    [Fact]
    public async Task FileAlreadyAtTheLevelAddsNothing()
    {
        var (kira, vex) = await _data.OwnerAndHelperAsync(level: 3);
        var folder = await _data.Encryption.FolderAsync(kira);
        await AddFilesAsync(kira, 3, folder.Id);
        await _data.Encryption.EncryptedAsync(kira, vex, await _data.Encryption.FileAsync(kira, parentFolderId: folder.Id));

        Assert.Equal(135, (await TimesAsync(kira, vex, folder))[3]);
    }

    [Theory]
    [InlineData("inbox")]
    [InlineData("storage")]
    public async Task EmptyWholeCountsAsTenItems(string kind)
    {
        var (kira, vex) = await _data.OwnerAndHelperAsync(level: 4);

        Assert.Equal(600, (await TimesAsync(kira, vex, ProtectionLevelTestData.Of(kind)))[4]);
    }

    [Fact]
    public async Task InboxCountsReceivedSentAndHiddenMessages()
    {
        var (kira, vex) = await _data.OwnerAndHelperAsync();
        await _data.Encryption.SaveSettingsAsync(HackingSettings.Default with { EncryptionMinimumItems = 1 });
        await SendAsync(kira, "#vex@public");
        await SendAsync(vex, "#kira@public");
        await HideAsync(kira, await SendAsync(vex, "#kira@public"));

        Assert.Equal(45, (await TimesAsync(kira, vex, ProtectionLevelTestData.Inbox))[1]);
    }

    [Fact]
    public async Task FilesAddedMeanwhileRefuseTheConfirmation()
    {
        var (kira, vex) = await _data.OwnerAndHelperAsync();
        var folder = await _data.Encryption.FolderAsync(kira);
        var approved = await _data.Encryption.ApprovedAsync(kira, vex, folder);
        await AddFilesAsync(kira, 3, folder.Id);

        using var response = await _data.Encryption.ConfirmAsync(kira, folder, approved);

        Assert.Equal((ContentGrew, 0), (await ErrorAsync(response), await _data.Encryption.LevelAsync(kira, folder)));
    }

    [Fact]
    public async Task FileTakenOutOfItsEncryptedFolderMeanwhileRefusesTheConfirmation()
    {
        var (kira, vex) = await _data.OwnerAndHelperAsync();
        var folder = await _data.Encryption.FolderAsync(kira);
        var file = await _data.Encryption.FileAsync(kira, parentFolderId: folder.Id);
        await _data.Encryption.EncryptedAsync(kira, vex, folder);
        await _data.Encryption.TeachAsync(vex, 3);
        var approved = await _data.Encryption.ApprovedAsync(kira, vex, file);
        using var moved = await _data.Encryption.MoveAsync(kira, file, null, 2, 0);

        using var response = await _data.Encryption.ConfirmAsync(kira, file,
            await _data.Encryption.CheckAsync(kira, approved.Id));

        Assert.Equal((HttpStatusCode.OK, ContentGrew), (moved.StatusCode, await ErrorAsync(response)));
    }

    [Fact]
    public async Task SameApprovalWorksAfterTheNewFilesWereTakenOut()
    {
        var (kira, vex) = await _data.OwnerAndHelperAsync();
        var folder = await _data.Encryption.FolderAsync(kira);
        var approved = await _data.Encryption.ApprovedAsync(kira, vex, folder);
        var files = await AddFilesAsync(kira, 3, folder.Id);
        using var refused = await _data.Encryption.ConfirmAsync(kira, folder, approved);
        foreach (var file in files)
        {
            (await _data.Encryption.MoveAsync(kira, file, null, 0, 0)).Dispose();
        }

        using var response = await _data.Encryption.ConfirmAsync(kira, folder, approved);

        Assert.Equal((HttpStatusCode.Conflict, HttpStatusCode.OK), (refused.StatusCode, response.StatusCode));
    }

    [Fact]
    public async Task FilesBeyondTheMinimumRefuseTheConfirmationOfTheStorage()
    {
        var (kira, vex) = await _data.OwnerAndHelperAsync();
        var approved = await _data.Encryption.ApprovedAsync(kira, vex, ProtectionLevelTestData.Storage);
        await AddFilesAsync(kira, 11);

        using var response = await _data.Encryption.ConfirmAsync(kira, ProtectionLevelTestData.Storage, approved);

        Assert.Equal(ContentGrew, await ErrorAsync(response));
    }

    [Fact]
    public async Task MessageThatArrivesMeanwhileRefusesNothing()
    {
        var (kira, vex) = await _data.OwnerAndHelperAsync();
        await _data.Encryption.SaveSettingsAsync(HackingSettings.Default with { EncryptionMinimumItems = 1 });
        var approved = await _data.Encryption.ApprovedAsync(kira, vex, ProtectionLevelTestData.Inbox);
        await SendAsync(vex, "#kira@public");
        await SendAsync(vex, "#kira@public");

        using var response = await _data.Encryption.ConfirmAsync(kira, ProtectionLevelTestData.Inbox, approved);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    private async Task<IReadOnlyDictionary<int, long>> TimesAsync(SignedInCharacter owner, SignedInCharacter helper,
        ItemSnapshot item) =>
        await _data.Encryption.ChoicesAsync(helper, (await _data.Encryption.RequestAsync(owner, item)).Code);

    private async Task<List<ItemSnapshot>> AddFilesAsync(SignedInCharacter owner, int count, Guid? folderId = null)
    {
        var files = new List<ItemSnapshot>();
        for (var index = 0; index < count; index++)
        {
            files.Add(await _data.Encryption.FileAsync(owner, $"File {index}", folderId));
        }

        return files;
    }

    private async Task<Guid> SendAsync(SignedInCharacter sender, string address)
    {
        using var response = await _data.Encryption.PostAsync(sender, $"{MailboxPath}/sent",
            new { requestId = Guid.NewGuid(), addresses = new[] { address }, title = "Supply run", body = "Meet at the dock." });
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return (await ReadAsync(response)).Property("messageId").GetGuid();
    }

    private async Task HideAsync(SignedInCharacter owner, Guid messageId)
    {
        using var response = await _data.Encryption.PostAsync(owner, $"{MailboxPath}/inbox/{messageId:D}/hidden",
            new { requestId = Guid.NewGuid() });
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }
}
