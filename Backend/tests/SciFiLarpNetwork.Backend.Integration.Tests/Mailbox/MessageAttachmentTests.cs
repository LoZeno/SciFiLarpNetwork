using Marten;
using Microsoft.Extensions.DependencyInjection;
using SciFiLarpNetwork.Backend.Application.Mailbox;
using SciFiLarpNetwork.Backend.Application.Media;
using SciFiLarpNetwork.Backend.Application.Messages;
using SciFiLarpNetwork.Backend.Application.Storages;
using SciFiLarpNetwork.Backend.Domain.Mailbox;
using SciFiLarpNetwork.Backend.Domain.Storages;
using SciFiLarpNetwork.Backend.Infrastructure.Messages.MessageDocuments;
using SciFiLarpNetwork.Backend.Tests.Integration.Api;
using SciFiLarpNetwork.Backend.Tests.Integration.News;
using SciFiLarpNetwork.Backend.Tests.Integration.Storages;

namespace SciFiLarpNetwork.Backend.Tests.Integration.Mailbox;

/// <summary>Attachments copied from the sender's Storage, and <b>Save to Storage</b> (WEBFORM-33, WEBFORM-08).</summary>
[Collection("Mailbox database")]
public sealed class MessageAttachmentTests(AdministratorAuthenticationFactory factory) : IAsyncLifetime
{
    private readonly StorageTestData storage = new(factory);

    private static CancellationToken Token => StorageTestData.Token;

    private IPlayerMessageService Messages => storage.Roster.PlayerMessages;

    private IMailboxCommandService Mailbox => factory.Services.GetRequiredService<IMailboxCommandService>();

    public async ValueTask InitializeAsync() => await factory.ResetAsync();

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;

    [Fact]
    public async Task MessageKeepsTheFileAsItWasWhenSent()
    {
        var kira = await storage.OwnerAsync();
        var file = await storage.FileAsync(kira, "Dock plan", "Pier *four*.");

        var sent = await SendAsync(kira, file.ItemId);
        await storage.Commands.EditFileAsync(kira, Guid.NewGuid(), file.ItemId,
            new StorageItemEdit(file.Version, "Changed", "Gone."), Token);

        var attachment = Assert.Single((await StoredAsync(sent)).AttachmentList);
        Assert.Equal((file.ItemId, "Dock plan", "Pier *four*."), (attachment.SourceFileId, attachment.Title, attachment.Body));
    }

    [Fact]
    public async Task RemovedAttachmentRefusesTheWholeSendAndNamesTheFile()
    {
        var kira = await storage.OwnerAsync();
        var kept = await storage.FileAsync(kira, "Kept");
        var removed = await storage.FileAsync(kira, "Removed");
        await RemoveAsync(kira, removed);

        var result = await Messages.SendMessageAsync(Owner(kira), Guid.NewGuid(), Draft(kept.ItemId, removed.ItemId), Token);

        Assert.Equal((MessageOutcome.AttachmentNotFound, removed.ItemId.ToString("D"), 0),
            (result.Outcome, string.Join(",", result.Subjects), await SentCountAsync()));
    }

    [Fact]
    public async Task FileOfAnotherCharacterIsNotFound()
    {
        var kira = await storage.OwnerAsync();
        var vex = await storage.OwnerAsync("Vex");
        var file = await storage.FileAsync(vex);

        var result = await Messages.SendMessageAsync(Owner(kira), Guid.NewGuid(), Draft(file.ItemId), Token);

        Assert.Equal(MessageOutcome.AttachmentNotFound, result.Outcome);
    }

    [Fact]
    public async Task MoreThanFiveAttachmentsAreRefused()
    {
        var kira = await storage.OwnerAsync();
        var files = new List<Guid>();
        for (var index = 0; index < 6; index++)
        {
            files.Add((await storage.FileAsync(kira, $"Memo {index}")).ItemId);
        }

        var result = await Messages.SendMessageAsync(Owner(kira), Guid.NewGuid(), Draft([.. files]), Token);

        Assert.Equal(MessageOutcome.InvalidAttachments, result.Outcome);
    }

    [Fact]
    public async Task FiveAttachmentsAreSentInTheOrderGiven()
    {
        var kira = await storage.OwnerAsync();
        var files = new List<Guid>();
        for (var index = 0; index < 5; index++)
        {
            files.Add((await storage.FileAsync(kira, $"Memo {index}")).ItemId);
        }

        var sent = await SendAsync(kira, [.. files.AsEnumerable().Reverse()]);

        Assert.Equal(files.AsEnumerable().Reverse(),
            (await StoredAsync(sent)).AttachmentList.Select(attachment => attachment.SourceFileId));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task RepeatAfterTheOriginalChangedReturnsTheFirstResult(bool removeOriginal)
    {
        var kira = await storage.OwnerAsync();
        var file = await storage.FileAsync(kira);
        var requestId = Guid.NewGuid();
        var first = await Messages.SendMessageAsync(Owner(kira), requestId, Draft(file.ItemId), Token);
        if (removeOriginal)
        {
            await RemoveAsync(kira, file);
        }
        else
        {
            await storage.Commands.EditFileAsync(kira, Guid.NewGuid(), file.ItemId,
                new StorageItemEdit(file.Version, "Changed", "Gone."), Token);
        }

        var repeated = await Messages.SendMessageAsync(Owner(kira), requestId, Draft(file.ItemId), Token);

        Assert.Equal((first.Value, 1), (repeated.Value, await SentCountAsync()));
    }

    [Fact]
    public async Task PictureOnlyAnAttachmentStillUsesCannotBeRemoved()
    {
        var kira = await storage.OwnerAsync();
        var picture = await storage.UploadPictureAsync();
        var file = await CopyWithPictureAsync(kira, picture);
        await SendAsync(kira, file.ItemId);
        await RemoveAsync(kira, file);

        Assert.Equal(MediaOutcome.InUse, await storage.Media.RemoveMediaAsync(picture.MediaId, Token));
    }

    [Fact]
    public async Task MessageRecordsTheMediaOfItsAttachments()
    {
        var kira = await storage.OwnerAsync();
        var picture = await storage.UploadPictureAsync();
        var file = await CopyWithPictureAsync(kira, picture);

        var sent = await SendAsync(kira, file.ItemId);

        Assert.Equal([picture.MediaId], (await StoredAsync(sent)).MediaIds);
    }

    [Fact]
    public async Task ThirtySendsWithTheSamePictureAtOnceAreAllSent()
    {
        var picture = await storage.UploadPictureAsync();
        var owners = await storage.OwnersAsync(30);
        var files = new List<SavedStorageItem>();
        foreach (var owner in owners)
        {
            files.Add(await CopyWithPictureAsync(owner, picture));
        }

        var results = await Task.WhenAll(owners.Select((owner, index) =>
            Messages.SendMessageAsync(Owner(owner), Guid.NewGuid(), Draft(files[index].ItemId), Token)));

        Assert.Equal((30, 30), (results.Count(result => result.Outcome == MessageOutcome.Succeeded), await SentCountAsync()));
    }

    [Fact]
    public async Task SavedMessageIsAFileAtTheTopOfTheRecipientsStorage()
    {
        var kira = await storage.OwnerAsync();
        var vex = await storage.OwnerAsync("Vex");
        var sent = await SendToVexAsync(kira);

        var saved = await Mailbox.SaveToStorageAsync(Owner(vex), Guid.NewGuid(), MailboxView.Inbox, sent, null, false, Token);

        var read = (await storage.Storages.GetFileAsync(vex, saved.Value!.ItemId, Token)).Value!;
        Assert.Equal(("Supply run", null, "Meet at the dock."), (read.File.Title, read.File.ParentFolderId, read.Body));
    }

    [Fact]
    public async Task SavedAttachmentIsTheCopyTheMessageKeeps()
    {
        var kira = await storage.OwnerAsync();
        var vex = await storage.OwnerAsync("Vex");
        var file = await storage.FileAsync(kira, "Dock plan", "Pier *four*.");
        var sent = await SendToVexAsync(kira, file.ItemId);
        await RemoveAsync(kira, file);
        var attachment = Assert.Single((await StoredAsync(sent)).AttachmentList);

        var saved = await Mailbox.SaveToStorageAsync(Owner(vex), Guid.NewGuid(), MailboxView.Inbox, sent,
            attachment.AttachmentId, false, Token);

        var stored = Assert.Single((await storage.StoredAsync(vex))!.Files);
        Assert.Equal(("Dock plan", "Pier *four*.", new StorageCopySource(StorageCopySourceKind.Attachment, attachment.AttachmentId)),
            (stored.Title, stored.Body, stored.CopiedFrom));
        Assert.Equal(saved.Value!.ItemId, stored.Id);
    }

    [Fact]
    public async Task RepeatedSaveMakesOneFile()
    {
        var kira = await storage.OwnerAsync();
        var vex = await storage.OwnerAsync("Vex");
        var sent = await SendToVexAsync(kira);
        var requestId = Guid.NewGuid();

        var first = await Mailbox.SaveToStorageAsync(Owner(vex), requestId, MailboxView.Inbox, sent, null, false, Token);
        var repeated = await Mailbox.SaveToStorageAsync(Owner(vex), requestId, MailboxView.Inbox, sent, null, false, Token);

        Assert.Equal((first.Value, 1), (repeated.Value, (await storage.StoredAsync(vex))!.Files.Length));
    }

    [Fact]
    public async Task SenderCanSaveTheirSentMessage()
    {
        var kira = await storage.OwnerAsync();
        await storage.OwnerAsync("Vex");
        var sent = await SendToVexAsync(kira);

        var saved = await Mailbox.SaveToStorageAsync(Owner(kira), Guid.NewGuid(), MailboxView.Sent, sent, null, false, Token);

        Assert.Equal(StorageOutcome.Succeeded, saved.Outcome);
    }

    [Fact]
    public async Task MessageNotInTheViewCannotBeSaved()
    {
        var kira = await storage.OwnerAsync();
        var vex = await storage.OwnerAsync("Vex");
        var jon = await storage.OwnerAsync("Jon");
        var sent = await SendToVexAsync(kira);

        StorageOutcome[] outcomes =
        [
            (await Mailbox.SaveToStorageAsync(Owner(jon), Guid.NewGuid(), MailboxView.Inbox, sent, null, false, Token)).Outcome,
            (await Mailbox.SaveToStorageAsync(Owner(vex), Guid.NewGuid(), MailboxView.Sent, sent, null, false, Token)).Outcome,
            (await Mailbox.SaveToStorageAsync(Owner(vex), Guid.NewGuid(), MailboxView.Inbox, sent, Guid.NewGuid(), false, Token)).Outcome
        ];

        Assert.All(outcomes, outcome => Assert.Equal(StorageOutcome.NotFound, outcome));
    }

    [Fact]
    public async Task HiddenMessageCannotBeSaved()
    {
        var kira = await storage.OwnerAsync();
        var vex = await storage.OwnerAsync("Vex");
        var sent = await SendToVexAsync(kira);
        await Mailbox.HideAsync(Owner(vex), Guid.NewGuid(), MailboxView.Inbox, sent, Token);

        var saved = await Mailbox.SaveToStorageAsync(Owner(vex), Guid.NewGuid(), MailboxView.Inbox, sent, null, false, Token);

        Assert.Equal(StorageOutcome.NotFound, saved.Outcome);
    }

    private static MessageOwner Owner(StorageOwner owner) => new(owner.CharacterId, owner.NetworkId);

    private static PlayerMessageDraft Draft(params Guid[] fileIds) =>
        new(["#kira@core"], "Supply run", "Meet at the dock.", AttachmentFileIds: fileIds);

    private async Task<Guid> SendAsync(StorageOwner sender, params Guid[] fileIds) =>
        (await Messages.SendMessageAsync(Owner(sender), Guid.NewGuid(), Draft(fileIds), Token)).Value!.MessageId;

    private async Task<Guid> SendToVexAsync(StorageOwner sender, params Guid[] fileIds) =>
        (await Messages.SendMessageAsync(Owner(sender), Guid.NewGuid(),
            Draft(fileIds) with { RecipientAddresses = ["#vex@core"] }, Token)).Value!.MessageId;

    private async Task<SavedStorageItem> CopyWithPictureAsync(StorageOwner owner, MediaSummary picture) =>
        StorageTestData.Saved(await storage.Copies.CopyAsync(owner, Guid.NewGuid(),
            StorageTestData.Copy("Dock map", NewsTestData.Embed(picture)), Token));

    private async Task RemoveAsync(StorageOwner owner, SavedStorageItem file) =>
        Assert.Equal(StorageOutcome.Succeeded,
            (await storage.Commands.RemoveAsync(owner, StorageAction.RemoveFile, Guid.NewGuid(), file.ItemId, file.Version,
                Token)).Outcome);

    private async Task<MessageDocument> StoredAsync(Guid messageId)
    {
        await using var session = storage.Store.QuerySession();
        return (await session.LoadAsync<MessageDocument>(messageId, Token))!;
    }

    private async Task<int> SentCountAsync()
    {
        await using var session = storage.Store.QuerySession();
        return await session.Query<MessageDocument>().CountAsync(Token);
    }
}
