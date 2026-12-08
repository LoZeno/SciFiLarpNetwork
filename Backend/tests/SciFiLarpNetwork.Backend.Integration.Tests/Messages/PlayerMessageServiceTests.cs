using SciFiLarpNetwork.Backend.Application.Messages;
using SciFiLarpNetwork.Backend.Tests.Integration.Api;

namespace SciFiLarpNetwork.Backend.Tests.Integration.Messages;

[Collection("Backend database integration")]
public sealed class PlayerMessageServiceTests(AdministratorAuthenticationFactory factory) : IAsyncLifetime
{
    private readonly MessageTestData _data = new(factory);

    private IPlayerMessageService PlayerMessages => _data.PlayerMessages;

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    public async ValueTask InitializeAsync() => await factory.ResetAsync();

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;

    [Fact]
    public async Task AddressOfAnInboxSharingANetworkIsDelivered()
    {
        var kira = await _data.CreateCharacterAsync("Kira");
        await _data.CreateCharacterAsync("Jon");

        var receipt = await PlayerMessages.SendMessageAsync(MessageTestData.Addressed(kira, "#JON@Core"), Token);

        Assert.Equal([("#JON@Core", true)], await RecipientsAsync(receipt));
    }

    [Theory]
    [InlineData("#nobody@core")]
    [InlineData("#jon@nowhere")]
    [InlineData("#vex@rim")]
    [InlineData("#zed@core")]
    public async Task EveryUnreachedAddressLooksSentToThePlayer(string address)
    {
        var kira = await _data.CreateCharacterAsync("Kira");
        await _data.CreateCharacterInAsync("Vex", await _data.CreateNetworkAsync("rim"), hasDefaultNetwork: false);
        await _data.SetInboxOpenAsync(await _data.CreateCharacterAsync("Zed"), false);
        var draft = MessageTestData.Addressed(kira, address);

        var receipt = await PlayerMessages.SendMessageAsync(draft, Token);

        Assert.Equal(
            new { Outcome = MessageOutcome.Succeeded, Receipt = new SentMessageReceipt(draft.MessageId, receipt.Value!.SentAtUtc), Subjects = 0 },
            new { receipt.Outcome, Receipt = receipt.Value, Subjects = receipt.Subjects.Count });
    }

    [Fact]
    public async Task UnreachedAddressIsKeptAsGivenAndMarkedNotDelivered()
    {
        var kira = await _data.CreateCharacterAsync("Kira");

        var receipt = await PlayerMessages.SendMessageAsync(MessageTestData.Addressed(kira, " #High-Council@evronian-empire "), Token);

        Assert.Equal([("#High-Council@evronian-empire", false)], await RecipientsAsync(receipt));
    }

    [Fact]
    public async Task MalformedAddressesAreRefusedAndNothingIsSent()
    {
        var kira = await _data.CreateCharacterAsync("Kira");

        var result = await PlayerMessages.SendMessageAsync(MessageTestData.Addressed(kira, "#kira@core", "jon@core", "#vex tarn@core"), Token);

        var stored = await _data.Messages.GetMessagesAsync(new MessageQuery(null, null, false, 1), Token);
        Assert.Equivalent(
            new { Outcome = MessageOutcome.InvalidAddresses, Subjects = (string[])["jon@core", "#vex tarn@core"], Stored = 0L },
            new { result.Outcome, Subjects = result.Subjects.ToArray(), Stored = stored.TotalCount },
            strict: true);
    }

    [Fact]
    public async Task AddressGivenTwiceInAnyCaseIsKeptOnce()
    {
        var kira = await _data.CreateCharacterAsync("Kira");

        var receipt = await PlayerMessages.SendMessageAsync(MessageTestData.Addressed(kira, "#kira@core", "#KIRA@core"), Token);

        Assert.Equal([("#kira@core", true)], await RecipientsAsync(receipt));
    }

    [Fact]
    public async Task ClosedSenderInboxIsRefused()
    {
        var kira = await _data.SetInboxOpenAsync(await _data.CreateCharacterAsync("Kira"), false);

        var result = await PlayerMessages.SendMessageAsync(MessageTestData.Addressed(kira, "#kira@core"), Token);

        Assert.Equal(MessageOutcome.ClosedSenderInbox, result.Outcome);
    }

    [Fact]
    public async Task MessageIsSentFromTheSignedInCharactersInboxOnThatNetwork()
    {
        var kira = await _data.CreateCharacterAsync("Kira");

        var receipt = await PlayerMessages.SendMessageAsync(MessageTestData.Addressed(kira, "#kira@core"), Token);

        var opened = await _data.Messages.OpenMessageAsync(receipt.Value!.MessageId, Token);
        Assert.Equal(MessageTestData.InboxOf(kira), opened.Value!.Sender.InboxId);
    }

    [Fact]
    public async Task CharacterWithoutAnInboxOnTheNetworkCannotSendFromAnotherCharactersInbox()
    {
        var kira = await _data.CreateCharacterAsync("Kira");
        var rim = await _data.CreateNetworkAsync("rim");
        await _data.CreateCharacterInAsync("Jon", rim);

        var result = await PlayerMessages.SendMessageAsync(
            MessageTestData.Addressed(kira, "#kira@core") with { SenderNetworkId = rim.NetworkId }, Token);

        Assert.Equal(MessageOutcome.NoSenderInbox, result.Outcome);
    }

    [Fact]
    public async Task ReplyToAMessageThatReachedTheInboxIsSent()
    {
        var kira = await _data.CreateCharacterAsync("Kira");
        var jon = await _data.CreateCharacterAsync("Jon");
        var source = await _data.SendAsync(MessageTestData.Draft(jon, kira));

        var result = await PlayerMessages.SendMessageAsync(
            MessageTestData.Addressed(kira, "#jon@core") with { ReplyToMessageId = source.MessageId }, Token);

        Assert.Equal(MessageOutcome.Succeeded, result.Outcome);
    }

    [Fact]
    public async Task ReplyToAMessageTheInboxNeverReceivedIsRefused()
    {
        var kira = await _data.CreateCharacterAsync("Kira");
        var jon = await _data.CreateCharacterAsync("Jon");
        var zed = await _data.CreateCharacterAsync("Zed");
        var source = await _data.SendAsync(MessageTestData.Draft(jon, zed));

        var result = await PlayerMessages.SendMessageAsync(
            MessageTestData.Addressed(kira, "#jon@core") with { ReplyToMessageId = source.MessageId }, Token);

        Assert.Equal(MessageOutcome.UnknownReplySource, result.Outcome);
    }

    [Fact]
    public async Task ReplyToAMessageNotDeliveredToTheInboxIsRefused()
    {
        var kira = await _data.SetInboxOpenAsync(await _data.CreateCharacterAsync("Kira"), false);
        var jon = await _data.CreateCharacterAsync("Jon");
        var source = await _data.SendAsync(MessageTestData.Draft(jon, kira));
        await _data.SetInboxOpenAsync(kira, true);

        var result = await PlayerMessages.SendMessageAsync(
            MessageTestData.Addressed(kira, "#jon@core") with { ReplyToMessageId = source.MessageId }, Token);

        Assert.Equal(MessageOutcome.UnknownReplySource, result.Outcome);
    }

    [Fact]
    public async Task RepeatedSubmissionReturnsTheSameReceiptAndSendsNothingNew()
    {
        var kira = await _data.CreateCharacterAsync("Kira");
        var draft = MessageTestData.Addressed(kira, "#kira@core", "#nobody@core");
        var first = await PlayerMessages.SendMessageAsync(draft, Token);

        var repeated = await PlayerMessages.SendMessageAsync(draft with { RecipientAddresses = ["#KIRA@core", "#Nobody@Core"] }, Token);

        Assert.Equal(
            new { Receipt = first.Value, Events = 1 },
            new { Receipt = repeated.Value, Events = (await factory.LoadStreamEventsAsync(draft.MessageId)).Count });
    }

    [Fact]
    public async Task RepeatedIdentifierWithOtherAddressesIsInUse()
    {
        var kira = await _data.CreateCharacterAsync("Kira");
        var draft = MessageTestData.Addressed(kira, "#kira@core");
        await PlayerMessages.SendMessageAsync(draft, Token);

        var result = await PlayerMessages.SendMessageAsync(draft with { RecipientAddresses = ["#nobody@core"] }, Token);

        Assert.Equal(MessageOutcome.MessageIdInUse, result.Outcome);
    }

    private async Task<(string Address, bool IsDelivered)[]> RecipientsAsync(MessageResult<SentMessageReceipt> receipt)
    {
        var opened = await _data.Messages.OpenMessageAsync(receipt.Value!.MessageId, Token);
        return [.. opened.Value!.Recipients.Select(recipient => (recipient.Address, recipient.IsDelivered))];
    }
}
