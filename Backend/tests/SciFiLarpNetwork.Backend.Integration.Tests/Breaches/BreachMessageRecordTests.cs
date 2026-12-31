using System.Net;
using SciFiLarpNetwork.Backend.Application.Datapads;
using SciFiLarpNetwork.Backend.Application.HackingLog;
using SciFiLarpNetwork.Backend.Application.Players;
using SciFiLarpNetwork.Backend.Domain.Events.BreachEvents;
using SciFiLarpNetwork.Backend.Domain.Hacking;
using SciFiLarpNetwork.Backend.Domain.HackingLog;
using SciFiLarpNetwork.Backend.Domain.Mailbox;
using SciFiLarpNetwork.Backend.Tests.Integration.Api;
using SciFiLarpNetwork.Backend.Tests.Integration.Datapads;
using SciFiLarpNetwork.Backend.Tests.Integration.HackingLog;

namespace SciFiLarpNetwork.Backend.Tests.Integration.Breaches;

/// <summary>Copies of stolen messages, and what the hacking log keeps of openings and copies (WEBFORM-12).</summary>
[Collection("BreachMessages database")]
public sealed class BreachMessageRecordTests(AdministratorAuthenticationFactory factory) : IAsyncLifetime
{
    private readonly BreachMessageTestData _data = new(factory);
    private readonly DatapadReaderTestData _datapads = new(factory);
    private readonly HackingLogTestData _log = new(factory);

    public async ValueTask InitializeAsync()
    {
        await factory.ResetAsync();
        await _data.StartAsync();
    }

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;

    [Fact]
    public async Task HackedMessageIsCopiedWithoutItsLevel()
    {
        var place = _data.PlaceOf(await _data.MessageInAsync(MailboxView.Inbox, 2));
        await _data.OpenInboxAsync();
        await _data.HackAsync(place);
        var datapad = await ChosenAsync();
        await CopiedAsync(place);

        var copy = Assert.Single((await StoredAsync(datapad)).Files);
        Assert.Equal((BreachMessageTestData.Title, 0), (copy.Title, copy.EncryptionLevel));
    }

    [Fact]
    public async Task MessageCopyKeepsItsPicture()
    {
        var picture = (await _data.Nodes.Storages.UploadPictureAsync()).MediaId;
        var message = await _data.SendAsync(_data.Kael, [_data.Raven], body: $"![Map](media:{picture:D})", mediaIds: [picture]);
        await _data.OpenInboxAsync();
        var datapad = await ChosenAsync();
        await CopiedAsync(_data.PlaceOf(message));

        Assert.Equal([picture], await MediaOfOnlyFileAsync(datapad));
    }

    [Fact]
    public async Task AttachmentCopyKeepsItsPicture()
    {
        var picture = (await _data.Nodes.Storages.UploadPictureAsync()).MediaId;
        var attachment = BreachMessageTestData.Attachment(body: $"![Map](media:{picture:D})");
        var message = await _data.SendAsync(_data.Kael, [_data.Raven], attachments: [attachment], mediaIds: [picture]);
        await _data.OpenInboxAsync();
        var datapad = await ChosenAsync();
        await CopiedAsync(_data.PlaceOf(message), attachment.AttachmentId);

        Assert.Equal([picture], await MediaOfOnlyFileAsync(datapad));
    }

    [Fact]
    public async Task OnlyTheChosenAttachmentIsCopied()
    {
        var (place, attachmentId) = await OpenWithAttachmentAsync();
        var datapad = await ChosenAsync();
        await CopiedAsync(place, attachmentId);

        Assert.Equal(["Dock map"], (await StoredAsync(datapad)).Files.Select(file => file.Title));
    }

    [Fact]
    public async Task CopySentAgainIsRecordedOnce()
    {
        var (place, _) = await OpenWithAttachmentAsync();
        await ChosenAsync();
        var requestId = Guid.NewGuid();
        await CopiedAsync(place, requestId: requestId);
        await CopiedAsync(place, requestId: requestId);

        Assert.Single((await _data.EventsAsync()).OfType<BreachItemCopied>());
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task NothingOfALockedMessageIsCopied(bool isAttachment)
    {
        var attachment = BreachMessageTestData.Attachment();
        var message = await _data.MessageInAsync(MailboxView.Inbox, 2, attachments: attachment);
        await _data.OpenInboxAsync();
        await ChosenAsync();

        Assert.Equal(HttpStatusCode.NotFound,
            await CopyStatusAsync(_data.PlaceOf(message), isAttachment ? attachment.AttachmentId : null));
    }

    [Fact]
    public async Task UnknownAttachmentIsNotCopied()
    {
        var (place, _) = await OpenWithAttachmentAsync();
        await ChosenAsync();

        Assert.Equal(HttpStatusCode.NotFound, await CopyStatusAsync(place, Guid.NewGuid()));
    }

    [Fact]
    public async Task CopyMadeWhileTheBreachEndsIsRefused()
    {
        var (place, _) = await OpenWithAttachmentAsync();
        await ChosenAsync();
        factory.NextCommit.ArmBeforeSaveOf<BreachItemCopied>(() => _data.Nodes.Breaches.LeaveAsync(_data.Hacker));

        Assert.Equal(HttpStatusCode.Unauthorized, await CopyStatusAsync(place));
    }

    [Theory]
    [InlineData(MailboxView.Inbox, "#raven@enemy (Mira Sol) ← #kael@enemy · ")]
    [InlineData(MailboxView.Sent, "#raven@enemy (Mira Sol) → #kael@enemy · ")]
    public async Task HackingLogTellsWhichMessageWasRead(MailboxView view, string expected)
    {
        var message = await _data.MessageInAsync(view);
        await _data.OpenInboxAsync();
        await _data.OpenedAsync(_data.PlaceOf(message, view));

        Assert.StartsWith(expected, Assert.Single(await OpeningsAsync()).TargetName, StringComparison.Ordinal);
    }

    [Fact]
    public async Task HackingLogNamesThreeRecipientsAndCountsTheOthers()
    {
        List<CharacterSummary> recipients = [_data.Kael];
        foreach (var name in (string[])["ada", "bo1", "cy1", "di1"])
        {
            recipients.Add(await _data.Nodes.TargetAsync(_data.Network.NetworkId, name, name: $"Name {name}"));
        }

        var message = await _data.SendAsync(_data.Raven, [.. recipients]);
        await _data.OpenInboxAsync();
        await _data.OpenedAsync(_data.PlaceOf(message, MailboxView.Sent));

        Assert.StartsWith("#raven@enemy (Mira Sol) → #kael@enemy, #ada@enemy, #bo1@enemy +2 · ",
            Assert.Single(await OpeningsAsync()).TargetName, StringComparison.Ordinal);
    }

    [Fact]
    public async Task HackingLogTellsTheDifficultyOfAHackedMessage()
    {
        var message = await _data.MessageInAsync(MailboxView.Inbox, 2);
        await _data.HideAsync(message);
        await _data.OpenInboxAsync();
        await _data.HackAsync(_data.PlaceOf(message));

        Assert.Equal(3, Assert.Single(await OpeningsAsync()).Difficulty);
    }

    [Fact]
    public async Task HackingLogGivesAMessageThatOpenedWithItsInboxItsOwnDifficulty()
    {
        var message = await _data.MessageInAsync(MailboxView.Inbox);
        await _data.OpenInboxAsync(level: 3);
        await _data.OpenedAsync(_data.PlaceOf(message));

        Assert.Equal(0, Assert.Single(await OpeningsAsync()).Difficulty);
    }

    [Fact]
    public async Task MessageReadTwiceIsRecordedOnce()
    {
        var (place, _) = await OpenWithAttachmentAsync();
        await _data.OpenedAsync(place);
        await _data.OpenedAsync(place);

        Assert.Single(await OpeningsAsync());
    }

    [Fact]
    public async Task HackingLogTellsWhichMessageWasCopied()
    {
        var (place, _) = await OpenWithAttachmentAsync();
        await ChosenAsync();
        await CopiedAsync(place);

        Assert.StartsWith("#raven@enemy (Mira Sol) ← #kael@enemy · ", await CopiedNameAsync(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task HackingLogTellsWhichAttachmentOfWhichMessageWasCopied()
    {
        var (place, attachmentId) = await OpenWithAttachmentAsync();
        await ChosenAsync();
        await CopiedAsync(place, attachmentId);

        Assert.StartsWith("Dock map · #raven@enemy (Mira Sol) ← #kael@enemy · ", await CopiedNameAsync(),
            StringComparison.Ordinal);
    }

    [Fact]
    public async Task HackingLogHoldsNoTitleOrText()
    {
        var (place, attachmentId) = await OpenWithAttachmentAsync();
        await ChosenAsync();
        await _data.OpenedAsync(place);
        await CopiedAsync(place);
        await CopiedAsync(place, attachmentId);

        await _log.AssertHoldsNoneOfAsync(BreachMessageTestData.Title, BreachMessageTestData.Body, "Gate 4.",
            DatapadReaderTestData.Code);
    }

    private async Task<(Guid PlaceId, Guid AttachmentId)> OpenWithAttachmentAsync()
    {
        var attachment = BreachMessageTestData.Attachment();
        var message = await _data.MessageInAsync(MailboxView.Inbox, attachments: attachment);
        await _data.OpenInboxAsync();
        return (_data.PlaceOf(message), attachment.AttachmentId);
    }

    private async Task<DatapadDetails> ChosenAsync()
    {
        var datapad = await _datapads.ReadWriteAsync();
        await _data.ChooseDatapadAsync(DatapadReaderTestData.Code);
        return datapad;
    }

    private async Task CopiedAsync(Guid placeId, Guid? attachmentId = null, Guid? requestId = null)
    {
        using var response = await _data.SendCopyAsync(placeId, attachmentId, requestId);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    private async Task<HttpStatusCode> CopyStatusAsync(Guid placeId, Guid? attachmentId = null)
    {
        using var response = await _data.SendCopyAsync(placeId, attachmentId);
        return response.StatusCode;
    }

    private async Task<DatapadDetails> StoredAsync(DatapadDetails datapad) =>
        (await _datapads.Datapads.Datapads.GetDatapadAsync(datapad.DatapadId, DatapadTestData.Token))!;

    private async Task<IEnumerable<Guid>> MediaOfOnlyFileAsync(DatapadDetails datapad)
    {
        var fileId = Assert.Single((await StoredAsync(datapad)).Files).FileId;
        var file = await _datapads.Datapads.Tree.GetFileAsync(datapad.DatapadId, fileId, DatapadTestData.Token);
        return file!.Media.Select(media => media.MediaId);
    }

    private async Task<string> CopiedNameAsync() =>
        Assert.Single(await _log.EntriesAsync(), entry => entry.Kind == HackingLogEntryKind.ItemCopied).TargetName;

    private async Task<IEnumerable<HackingLogEntry>> OpeningsAsync() =>
        (await _log.EntriesAsync()).Where(entry =>
            entry.Kind == HackingLogEntryKind.TargetOpened && entry.Target == HackingTarget.Message);
}
