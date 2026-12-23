using SciFiLarpNetwork.Backend.Application.Messages;
using SciFiLarpNetwork.Backend.Tests.Integration.Api;

namespace SciFiLarpNetwork.Backend.Tests.Integration.Messages;

/// <summary>Replies whose filled-in recipient the player left unedited (WEBFORM-33).</summary>
[Collection("Messages database")]
public sealed class PlayerReplyTests(AdministratorAuthenticationFactory factory) : IAsyncLifetime
{
    private readonly MessageTestData _data = new(factory);

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    public async ValueTask InitializeAsync() => await factory.ResetAsync();

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;

    [Fact]
    public async Task UneditedReplyReachesTheSenderAfterARename()
    {
        var kira = await _data.CreateCharacterAsync("Kira");
        var jon = await _data.CreateCharacterAsync("Jon");
        var source = await _data.SendAsync(MessageTestData.Draft(jon, kira));
        await _data.RenameInboxAsync(jon, "shadow");

        var reply = await _data.SendAsPlayerAsync(kira, MessageTestData.UneditedReply(source));

        Assert.Equal([(MessageTestData.InboxOf(jon), "#shadow@core", true)], await RecipientsAsync(reply));
    }

    [Fact]
    public async Task UneditedReplyNeverReachesAnotherInboxThatTookTheOldName()
    {
        var kira = await _data.CreateCharacterAsync("Kira");
        var jon = await _data.CreateCharacterAsync("Jon");
        var source = await _data.SendAsync(MessageTestData.Draft(jon, kira));
        await _data.RenameInboxAsync(jon, "shadow");
        await _data.RenameInboxAsync(await _data.CreateCharacterAsync("Zed"), "jon");

        var reply = await _data.SendAsPlayerAsync(kira, MessageTestData.UneditedReply(source));

        Assert.Equal([(MessageTestData.InboxOf(jon), "#shadow@core", true)], await RecipientsAsync(reply));
    }

    [Fact]
    public async Task EditedReplyRecipientGoesToTheAddressAsTyped()
    {
        var kira = await _data.CreateCharacterAsync("Kira");
        var jon = await _data.CreateCharacterAsync("Jon");
        var source = await _data.SendAsync(MessageTestData.Draft(jon, kira));
        await _data.RenameInboxAsync(jon, "shadow");
        var zed = await _data.RenameInboxAsync(await _data.CreateCharacterAsync("Zed"), "jon");

        var reply = await _data.SendAsPlayerAsync(kira,
            MessageTestData.UneditedReply(source, "#jon@core") with { ToReplySender = false });

        Assert.Equal([(MessageTestData.InboxOf(zed), "#jon@core", true)], await RecipientsAsync(reply));
    }

    [Fact]
    public async Task RepeatedUneditedReplyAfterARenameReturnsTheFirstReceiptAndSendsNothingMore()
    {
        var kira = await _data.CreateCharacterAsync("Kira");
        var jon = await _data.CreateCharacterAsync("Jon");
        var source = await _data.SendAsync(MessageTestData.Draft(jon, kira));
        var requestId = Guid.NewGuid();
        var first = await SendAsync(kira, requestId, MessageTestData.UneditedReply(source));
        await _data.RenameInboxAsync(jon, "shadow");

        var repeated = await SendAsync(kira, requestId, MessageTestData.UneditedReply(source));

        Assert.Equal(new { Receipt = first.Value, Stored = 2L }, new { Receipt = repeated.Value, Stored = await StoredAsync() });
    }

    [Fact]
    public async Task InboxNamedByTheReplyAndByATypedAddressGetsTheMessageOnce()
    {
        var kira = await _data.CreateCharacterAsync("Kira");
        var jon = await _data.CreateCharacterAsync("Jon");
        var source = await _data.SendAsync(MessageTestData.Draft(jon, kira));

        var reply = await _data.SendAsPlayerAsync(kira, MessageTestData.UneditedReply(source, "#JON@core"));

        Assert.Equal([(MessageTestData.InboxOf(jon), "#jon@core", true)], await RecipientsAsync(reply));
    }

    [Fact]
    public async Task UneditedReplyToAMessageThatNeverReachedTheInboxIsRefused()
    {
        var kira = await _data.CreateCharacterAsync("Kira");
        var jon = await _data.CreateCharacterAsync("Jon");
        var source = await _data.SendAsync(MessageTestData.Draft(jon, await _data.CreateCharacterAsync("Zed")));

        var reply = await _data.SendAsPlayerAsync(kira, MessageTestData.UneditedReply(source));

        Assert.Equal(MessageOutcome.UnknownReplySource, reply.Outcome);
    }

    private Task<MessageResult<SentMessageReceipt>> SendAsync(
        Application.Players.CharacterSummary sender, Guid requestId, PlayerMessageDraft draft) =>
        _data.PlayerMessages.SendMessageAsync(MessageTestData.OwnerOf(sender), requestId, draft, Token);

    private async Task<long> StoredAsync() =>
        (await _data.Messages.GetMessagesAsync(new MessageQuery(null, null, false, 1), Token)).TotalCount;

    private async Task<(Guid? InboxId, string Address, bool IsDelivered)[]> RecipientsAsync(
        MessageResult<SentMessageReceipt> receipt)
    {
        var opened = await _data.Messages.OpenMessageAsync(receipt.Value!.MessageId, Token);
        return [.. opened.Value!.Recipients.Select(recipient => (recipient.Inbox?.InboxId, recipient.Address, recipient.IsDelivered))];
    }
}
