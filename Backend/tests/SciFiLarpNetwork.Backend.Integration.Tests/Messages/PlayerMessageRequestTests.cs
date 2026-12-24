using SciFiLarpNetwork.Backend.Application.Messages;
using SciFiLarpNetwork.Backend.Application.Players;
using SciFiLarpNetwork.Backend.Domain.Events.MessageEvents;
using SciFiLarpNetwork.Backend.Tests.Integration.Api;

namespace SciFiLarpNetwork.Backend.Tests.Integration.Messages;

/// <summary>Client request ids of player sends (WEBFORM-33).</summary>
[Collection("Messages database")]
public sealed class PlayerMessageRequestTests(AdministratorAuthenticationFactory factory) : IAsyncLifetime
{
    private readonly MessageTestData _data = new(factory);

    private IPlayerMessageService PlayerMessages => _data.PlayerMessages;

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    public async ValueTask InitializeAsync() => await factory.ResetAsync();

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;

    [Fact]
    public async Task RepeatedRequestReturnsTheFirstReceiptAndSendsNothingMore()
    {
        var kira = await _data.CreateCharacterAsync("Kira");
        var requestId = Guid.NewGuid();
        var first = await SendAsync(kira, requestId, MessageTestData.Addressed("#kira@core"));

        var repeated = await SendAsync(kira, requestId, MessageTestData.Addressed("#kira@core"));

        Assert.Equal(new { Receipt = first.Value, Stored = 1L }, new { Receipt = repeated.Value, Stored = await StoredAsync() });
    }

    [Fact]
    public async Task RequestIdReusedForAnotherDraftIsInUse()
    {
        var kira = await _data.CreateCharacterAsync("Kira");
        var requestId = Guid.NewGuid();
        await SendAsync(kira, requestId, MessageTestData.Addressed("#kira@core"));

        var result = await SendAsync(kira, requestId, MessageTestData.Addressed("#nobody@core"));

        Assert.Equal(MessageOutcome.RequestIdInUse, result.Outcome);
    }

    [Fact]
    public async Task EmptyRequestIdIsRefused()
    {
        var kira = await _data.CreateCharacterAsync("Kira");

        var result = await SendAsync(kira, Guid.Empty, MessageTestData.Addressed("#kira@core"));

        Assert.Equal(MessageOutcome.InvalidRequestId, result.Outcome);
    }

    [Fact]
    public async Task ClosingASentRequestGivesItsMessage()
    {
        var kira = await _data.CreateCharacterAsync("Kira");
        var requestId = Guid.NewGuid();
        var sent = await SendAsync(kira, requestId, MessageTestData.Addressed("#kira@core"));

        var closed = await PlayerMessages.CloseSendRequestAsync(MessageTestData.OwnerOf(kira), requestId, Token);

        Assert.Equal(new ClosedMessageRequest(sent.Value), closed.Value);
    }

    [Fact]
    public async Task ClosingARequestThatNeverArrivedGivesNoMessage()
    {
        var kira = await _data.CreateCharacterAsync("Kira");

        var closed = await PlayerMessages.CloseSendRequestAsync(MessageTestData.OwnerOf(kira), Guid.NewGuid(), Token);

        Assert.Equal(new ClosedMessageRequest(null), closed.Value);
    }

    [Fact]
    public async Task SendArrivingAfterItsIdWasClosedIsRefused()
    {
        var kira = await _data.CreateCharacterAsync("Kira");
        var requestId = Guid.NewGuid();
        await PlayerMessages.CloseSendRequestAsync(MessageTestData.OwnerOf(kira), requestId, Token);

        var late = await SendAsync(kira, requestId, MessageTestData.Addressed("#kira@core"));

        Assert.Equal(new { Outcome = MessageOutcome.RequestCancelled, Stored = 0L }, new { late.Outcome, Stored = await StoredAsync() });
    }

    [Fact]
    public async Task SendWhoseIdIsClosedJustBeforeItCommitsIsRefused()
    {
        var kira = await _data.CreateCharacterAsync("Kira");
        var requestId = Guid.NewGuid();
        factory.NextCommit.ArmBeforeSaveOf<MessageSent>(async () =>
            await PlayerMessages.CloseSendRequestAsync(MessageTestData.OwnerOf(kira), requestId, Token));

        var late = await SendAsync(kira, requestId, MessageTestData.Addressed("#kira@core"));

        Assert.Equal(new { Outcome = MessageOutcome.RequestCancelled, Stored = 0L }, new { late.Outcome, Stored = await StoredAsync() });
    }

    [Fact]
    public async Task TwoOverlappingCopiesOfOneSendReturnTheSameReceiptAndSendOnce()
    {
        var kira = await _data.CreateCharacterAsync("Kira");
        var requestId = Guid.NewGuid();
        MessageResult<SentMessageReceipt>? copy = null;
        factory.NextCommit.ArmBeforeSaveOf<MessageSent>(async () =>
            copy = await SendAsync(kira, requestId, MessageTestData.Addressed("#kira@core")));

        var first = await SendAsync(kira, requestId, MessageTestData.Addressed("#kira@core"));

        Assert.Equal(new { Receipt = copy!.Value, Stored = 1L }, new { Receipt = first.Value, Stored = await StoredAsync() });
    }

    [Fact]
    public async Task ClosingWithoutAnOpenInboxIsRefused()
    {
        var kira = await _data.SetInboxOpenAsync(await _data.CreateCharacterAsync("Kira"), false);

        var closed = await PlayerMessages.CloseSendRequestAsync(MessageTestData.OwnerOf(kira), Guid.NewGuid(), Token);

        Assert.Equal(MessageOutcome.NoSenderInbox, closed.Outcome);
    }

    [Theory]
    [InlineData("#jon@core")]
    [InlineData("#nobody@core")]
    [InlineData("#zed@core")]
    public async Task SendItsRepeatAndItsClosingAnswerAlikeWhateverTheAddressNames(string address)
    {
        var kira = await _data.CreateCharacterAsync("Kira");
        await _data.CreateCharacterAsync("Jon");
        await _data.SetInboxOpenAsync(await _data.CreateCharacterAsync("Zed"), false);
        var requestId = Guid.NewGuid();

        var sent = await SendAsync(kira, requestId, MessageTestData.Addressed(address));
        var repeated = await SendAsync(kira, requestId, MessageTestData.Addressed(address));
        var closed = await PlayerMessages.CloseSendRequestAsync(MessageTestData.OwnerOf(kira), requestId, Token);

        Assert.Equal(
            new { Outcomes = (MessageOutcome.Succeeded, MessageOutcome.Succeeded, MessageOutcome.Succeeded), Same = true },
            new
            {
                Outcomes = (sent.Outcome, repeated.Outcome, closed.Outcome),
                Same = sent.Value == repeated.Value && sent.Value == closed.Value!.FirstResult
            });
    }

    [Fact]
    public async Task BodyWithAPictureIsRefused()
    {
        var kira = await _data.CreateCharacterAsync("Kira");
        var picture = await _data.UploadPictureAsync();

        var result = await _data.SendAsPlayerAsync(kira,
            MessageTestData.Addressed("#kira@core") with { Body = $"![Dock map](media:{picture.MediaId:D})" });

        Assert.Equal(MessageOutcome.PlayerMediaNotAllowed, result.Outcome);
    }

    private Task<MessageResult<SentMessageReceipt>> SendAsync(CharacterSummary sender, Guid requestId, PlayerMessageDraft draft) =>
        PlayerMessages.SendMessageAsync(MessageTestData.OwnerOf(sender), requestId, draft, Token);

    private async Task<long> StoredAsync() =>
        (await _data.Messages.GetMessagesAsync(new MessageQuery(null, null, false, 1), Token)).TotalCount;
}
