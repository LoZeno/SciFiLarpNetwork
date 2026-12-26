using Marten;
using Microsoft.Extensions.DependencyInjection;
using SciFiLarpNetwork.Backend.Application.Messages;
using SciFiLarpNetwork.Backend.Application.Networks;
using SciFiLarpNetwork.Backend.Application.Players;
using SciFiLarpNetwork.Backend.Domain.Characters;
using SciFiLarpNetwork.Backend.Domain.Events.MessageEvents;
using SciFiLarpNetwork.Backend.Domain.Messages;
using SciFiLarpNetwork.Backend.Tests.Integration.Api;

namespace SciFiLarpNetwork.Backend.Tests.Integration.Messages;

[Collection("Messages database")]
public sealed class MessageServiceTests(AdministratorAuthenticationFactory factory) : IAsyncLifetime
{
    private readonly MessageTestData _data = new(factory);

    private IMessageService Messages => _data.Messages;

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    public async ValueTask InitializeAsync() => await factory.ResetAsync();

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;

    [Fact]
    public async Task SentMessageHasItsSenderInboxRecipientsAndUntouchedBody()
    {
        var sender = await _data.CreateCharacterAsync("Kira");
        var recipient = await _data.CreateCharacterAsync("Jon");
        var draft = MessageTestData.Draft(sender, recipient) with { Title = "  Supply run ", Body = "  Meet at the dock.\r\n\r\n— K.  " };

        var result = await Messages.SendMessageAsync(draft, Token);

        Assert.Equivalent(
            new MessageDetails(
                draft.MessageId,
                new MessageInbox(MessageTestData.InboxOf(sender), "#kira@core", true,
                    new MessageCharacter(sender.CharacterId, true, sender.Number, "Kira", false)),
                [
                    new MessageRecipientDetails("#jon@core", true, new MessageInbox(MessageTestData.InboxOf(recipient), "#jon@core", true,
                        new MessageCharacter(recipient.CharacterId, true, recipient.Number, "Jon", false)))
                ],
                "Supply run",
                "  Meet at the dock.\r\n\r\n— K.  ",
                result.Value!.SentAtUtc,
                null,
                null,
                [],
                false,
                [],
                0),
            result.Value,
            strict: true);
    }

    [Fact]
    public async Task SentMessageCarriesTheTimeItWasSent()
    {
        var kira = await _data.CreateCharacterAsync();
        factory.Clock.Advance(TimeSpan.FromDays(3));
        var before = factory.Clock.GetUtcNow();

        var sent = await _data.SendAsync(MessageTestData.Draft(kira, kira));

        Assert.InRange(sent.SentAtUtc, before, factory.Clock.GetUtcNow());
    }

    [Fact]
    public async Task RecipientListedTwiceIsKeptOnce()
    {
        var sender = await _data.CreateCharacterAsync("Kira");
        var recipient = await _data.CreateCharacterAsync("Jon");

        var sent = await _data.SendAsync(MessageTestData.Draft(sender, recipient, sender, recipient));

        Assert.Equal(["#jon@core", "#kira@core"], sent.Recipients.Select(listed => listed.Address));
    }

    [Theory]
    [InlineData(CharacterStatus.Retired)]
    [InlineData(CharacterStatus.Dead)]
    public async Task CharactersOfAnyStatusCanSendAndReceive(CharacterStatus status)
    {
        var sender = await _data.CreateCharacterAsync("Kira", status);
        var recipient = await _data.CreateCharacterAsync("Jon", status);

        var sent = await _data.SendAsync(MessageTestData.Draft(sender, recipient));

        Assert.True(Assert.Single(sent.Recipients).IsDelivered);
    }

    [Fact]
    public async Task InvalidDraftIsRejectedAndNotStored()
    {
        var sender = await _data.CreateCharacterAsync();

        var result = await Messages.SendMessageAsync(MessageTestData.Draft(sender, sender) with { Body = " " }, Token);

        var stored = await Messages.GetMessagesAsync(AllMessages, Token);
        Assert.Equal(new { Outcome = MessageOutcome.InvalidBody, Stored = 0L }, new { result.Outcome, Stored = stored.TotalCount });
    }

    [Fact]
    public async Task UnknownSenderInboxIsRejected()
    {
        var recipient = await _data.CreateCharacterAsync();
        var unknown = Guid.NewGuid();

        var result = await Messages.SendMessageAsync(MessageTestData.Draft(recipient, recipient) with { SenderInboxId = unknown }, Token);

        Assert.Equal(Failure(MessageOutcome.UnknownInboxes, unknown), Describe(result));
    }

    [Fact]
    public async Task UnknownRecipientInboxesAreListed()
    {
        var kira = await _data.CreateCharacterAsync();
        var unknown = Guid.NewGuid();

        var result = await Messages.SendMessageAsync(
            MessageTestData.Draft(kira, kira) with { RecipientInboxIds = [MessageTestData.InboxOf(kira), unknown] }, Token);

        Assert.Equal(Failure(MessageOutcome.UnknownInboxes, unknown), Describe(result));
    }

    [Fact]
    public async Task ArchivedSenderIsRejected()
    {
        var sender = await _data.CreateArchivedCharacterAsync();
        var recipient = await _data.CreateCharacterAsync();

        var result = await Messages.SendMessageAsync(MessageTestData.Draft(sender, recipient), Token);

        Assert.Equal(Failure(MessageOutcome.ArchivedCharacters, sender.CharacterId), Describe(result));
    }

    [Fact]
    public async Task ClosedSenderInboxIsRejected()
    {
        var sender = await _data.SetInboxOpenAsync(await _data.CreateCharacterAsync("Kira"), false);
        var recipient = await _data.CreateCharacterAsync("Jon");

        var result = await Messages.SendMessageAsync(MessageTestData.Draft(sender, recipient), Token);

        Assert.Equal(MessageOutcome.ClosedSenderInbox, result.Outcome);
    }

    [Fact]
    public async Task UnreachedRecipientsAreMarkedAndTheOthersStillGetTheMessage()
    {
        var kira = await _data.CreateCharacterAsync("Kira");
        var jon = await _data.CreateCharacterAsync("Jon");
        var closed = await _data.SetInboxOpenAsync(await _data.CreateCharacterAsync("Vex"), false);
        var archived = await _data.CreateArchivedCharacterAsync("Old Tom");

        var sent = await _data.SendAsync(MessageTestData.Draft(kira, jon, closed, archived));

        Assert.Equal(
            [("#jon@core", true), ("#vex@core", false), ("#old-tom@core", false)],
            sent.Recipients.Select(recipient => (recipient.Address, recipient.IsDelivered)));
    }

    [Fact]
    public async Task RecipientWithNoNetworkInCommonIsNotDelivered()
    {
        var kira = await _data.CreateCharacterAsync("Kira");
        var rim = await _data.CreateNetworkAsync("rim");
        var outsider = await _data.CreateCharacterInAsync("Vex", rim, hasDefaultNetwork: false);

        var sent = await _data.SendAsync(MessageTestData.Draft(kira, outsider));

        Assert.False(Assert.Single(sent.Recipients).IsDelivered);
    }

    [Fact]
    public async Task SharedDefaultNetworkDeliversBetweenGroupNetworkInboxes()
    {
        var corePlanets = await _data.CreateNetworkAsync("core-planets");
        var outerRim = await _data.CreateNetworkAsync("outer-rim");
        var a = await _data.CreateCharacterInAsync("Kira", corePlanets);
        var b = await _data.CreateCharacterInAsync("Vex", outerRim);

        var sent = await _data.SendAsync(MessageTestData.Draft(a, b));

        Assert.True(Assert.Single(sent.Recipients).IsDelivered);
    }

    [Fact]
    public async Task SharedGroupNetworkDeliversWithoutTheDefaultNetwork()
    {
        var corePlanets = await _data.CreateNetworkAsync("core-planets");
        var outerRim = await _data.CreateNetworkAsync("outer-rim");
        var spice = await _data.CreateNetworkAsync("spice-trade");
        var a = await _data.CreateCharacterInAsync("Kira", corePlanets, false, spice);
        var b = await _data.CreateCharacterInAsync("Vex", outerRim, false, spice);

        var sent = await _data.SendAsync(MessageTestData.Draft(a, b));

        Assert.True(Assert.Single(sent.Recipients).IsDelivered);
    }

    [Fact]
    public async Task SharedDisabledNetworkStillDelivers()
    {
        var (a, b) = await CharactersSharingOnlyADisabledNetworkAsync();

        var sent = await _data.SendAsync(MessageTestData.Draft(a, b));

        Assert.True(Assert.Single(sent.Recipients).IsDelivered);
    }

    [Fact]
    public async Task DeliveryCheckCountsASharedDisabledNetwork()
    {
        var (a, b) = await CharactersSharingOnlyADisabledNetworkAsync();

        var report = await Messages.CheckDeliveryAsync(Check(a, b), Token);

        Assert.Equal([new RecipientCheck(MessageTestData.InboxOf(b), RecipientDelivery.Delivered)], report.Value!.Recipients);
    }

    [Fact]
    public async Task InboxReopenedLaterNeverGetsEarlierMessages()
    {
        var kira = await _data.CreateCharacterAsync("Kira");
        var jon = await _data.SetInboxOpenAsync(await _data.CreateCharacterAsync("Jon"), false);
        await _data.SendAsync(MessageTestData.Draft(kira, jon));

        await _data.SetInboxOpenAsync(jon, true);

        var page = await Messages.GetMessagesAsync(AllMessages with { InboxId = MessageTestData.InboxOf(jon) }, Token);
        Assert.Empty(page.Items);
    }

    [Fact]
    public async Task RenamedInboxShowsItsNewNameInEarlierMessages()
    {
        var kira = await _data.CreateCharacterAsync("Kira");
        var jon = await _data.CreateCharacterAsync("Jon");
        var sent = await _data.SendAsync(MessageTestData.Draft(kira, jon));

        await _data.RenameInboxAsync(jon, "jon-solo");

        var opened = await Messages.OpenMessageAsync(sent.MessageId, Token);
        Assert.Equal("#jon-solo@core", Assert.Single(opened.Value!.Recipients).Inbox!.Address);
    }

    [Fact]
    public async Task ReplyRecordsItsSource()
    {
        var kira = await _data.CreateCharacterAsync("Kira");
        var jon = await _data.CreateCharacterAsync("Jon");
        var source = await _data.SendAsync(MessageTestData.Draft(kira, jon));

        var reply = await _data.SendAsync(MessageTestData.Draft(jon, kira) with
        {
            Title = "Re: Supply run",
            ReplyToMessageId = source.MessageId
        });

        Assert.Equal(new MessageReference(source.MessageId, "Supply run"), reply.ReplyTo);
    }

    [Fact]
    public async Task AdministratorCanReplyFromAnInboxTheSourceNeverReached()
    {
        var kira = await _data.CreateCharacterAsync("Kira");
        var jon = await _data.CreateCharacterAsync("Jon");
        var zed = await _data.CreateCharacterAsync("Zed");
        var source = await _data.SendAsync(MessageTestData.Draft(kira, jon));

        var result = await Messages.SendMessageAsync(MessageTestData.Draft(zed, kira) with { ReplyToMessageId = source.MessageId }, Token);

        Assert.Equal(MessageOutcome.Succeeded, result.Outcome);
    }

    [Fact]
    public async Task ReplyToAnUnknownMessageIsRejected()
    {
        var kira = await _data.CreateCharacterAsync();

        var result = await Messages.SendMessageAsync(MessageTestData.Draft(kira, kira) with { ReplyToMessageId = Guid.NewGuid() }, Token);

        Assert.Equal(MessageOutcome.UnknownReplySource, result.Outcome);
    }

    [Fact]
    public async Task RepeatedSubmissionReturnsTheMessageAlreadySent()
    {
        var kira = await _data.CreateCharacterAsync();
        var draft = MessageTestData.Draft(kira, kira);
        var first = await _data.SendAsync(draft);

        var repeated = await Messages.SendMessageAsync(draft, Token);

        Assert.Equivalent(first, repeated.Value, strict: true);
    }

    [Fact]
    public async Task RepeatedSubmissionSendsNothingNew()
    {
        var kira = await _data.CreateCharacterAsync();
        var draft = MessageTestData.Draft(kira, kira);
        await _data.SendAsync(draft);

        await Messages.SendMessageAsync(draft, Token);

        Assert.Single(await factory.LoadStreamEventsAsync(draft.MessageId));
    }

    [Fact]
    public async Task RepeatedSubmissionSucceedsAfterARecipientInboxWasClosed()
    {
        var kira = await _data.CreateCharacterAsync("Kira");
        var jon = await _data.CreateCharacterAsync("Jon");
        var draft = MessageTestData.Draft(kira, jon);
        await _data.SendAsync(draft);
        await _data.SetInboxOpenAsync(jon, false);

        var repeated = await Messages.SendMessageAsync(draft, Token);

        Assert.True(Assert.Single(repeated.Value!.Recipients).IsDelivered);
    }

    [Fact]
    public async Task IdentifierOfAMessageWithDifferentContentIsInUse()
    {
        var kira = await _data.CreateCharacterAsync();
        var draft = MessageTestData.Draft(kira, kira);
        await _data.SendAsync(draft);

        var result = await Messages.SendMessageAsync(draft with { Body = "Changed my mind." }, Token);

        Assert.Equal(MessageOutcome.MessageIdInUse, result.Outcome);
    }

    [Fact]
    public async Task IdentifierOfAMessageWithOtherRecipientsIsInUse()
    {
        var kira = await _data.CreateCharacterAsync("Kira");
        var jon = await _data.CreateCharacterAsync("Jon");
        var draft = MessageTestData.Draft(kira, kira);
        await _data.SendAsync(draft);

        var result = await Messages.SendMessageAsync(draft with { RecipientInboxIds = [MessageTestData.InboxOf(jon)] }, Token);

        Assert.Equal(MessageOutcome.MessageIdInUse, result.Outcome);
    }

    [Fact]
    public async Task IdentifierOfAnotherStreamIsInUse()
    {
        var kira = await _data.CreateCharacterAsync();

        var result = await Messages.SendMessageAsync(MessageTestData.Draft(kira, kira) with { MessageId = kira.CharacterId }, Token);

        Assert.Equal(MessageOutcome.MessageIdInUse, result.Outcome);
    }

    [Fact]
    public async Task OverlappingRepeatedSubmissionsSendOnce()
    {
        var kira = await _data.CreateCharacterAsync();
        var draft = MessageTestData.Draft(kira, kira);

        var results = await Task.WhenAll(Enumerable.Range(0, 4).Select(_ => Messages.SendMessageAsync(draft, Token)));

        Assert.Equivalent(
            new { Outcomes = Enumerable.Repeat(MessageOutcome.Succeeded, 4).ToArray(), Events = 1 },
            new { Outcomes = results.Select(result => result.Outcome).ToArray(), Events = (await factory.LoadStreamEventsAsync(draft.MessageId)).Count },
            strict: true);
    }

    [Fact]
    public async Task MessagesAreListedNewestFirst()
    {
        var kira = await _data.CreateCharacterAsync();
        foreach (var title in new[] { "One", "Two", "Three" })
        {
            await _data.SendAsync(MessageTestData.Draft(kira, kira) with { Title = title });
            factory.Clock.Advance(TimeSpan.FromMinutes(1));
        }

        var page = await Messages.GetMessagesAsync(AllMessages, Token);

        Assert.Equal(["Three", "Two", "One"], page.Items.Select(message => message.Title));
    }

    [Fact]
    public async Task ListShowsTheSenderAndRecipientCounts()
    {
        var kira = await _data.CreateCharacterAsync("Kira");
        var jon = await _data.SetInboxOpenAsync(await _data.CreateCharacterAsync("Jon"), false);
        var sent = await _data.SendAsync(MessageTestData.Draft(kira, kira, jon));

        var page = await Messages.GetMessagesAsync(AllMessages, Token);

        Assert.Equivalent(
            new MessageSummary(sent.MessageId, sent.Sender, 2, 1, "Supply run", sent.SentAtUtc, null),
            Assert.Single(page.Items),
            strict: true);
    }

    [Theory]
    [InlineData(2)]
    [InlineData(4)]
    public async Task MessagesArePagedByFiftyAndALaterPageIsTheLastOne(int pageNumber)
    {
        var kira = await _data.CreateCharacterAsync();
        for (var index = 0; index < 51; index++)
        {
            await _data.SendAsync(MessageTestData.Draft(kira, kira));
        }

        var page = await Messages.GetMessagesAsync(AllMessages with { PageNumber = pageNumber }, Token);

        Assert.Equal(
            new { Count = 1, PageNumber = 2, PageCount = 2, Total = 51L },
            new { page.Items.Count, page.PageNumber, page.PageCount, Total = page.TotalCount });
    }

    [Fact]
    public async Task EmptyListHasOneEmptyPage()
    {
        var page = await Messages.GetMessagesAsync(AllMessages, Token);

        Assert.Equal(new { Count = 0, PageCount = 1 }, new { page.Items.Count, page.PageCount });
    }

    [Fact]
    public async Task CharacterFilterKeepsOnlyMessagesThatReachedIt()
    {
        var kira = await _data.CreateCharacterAsync("Kira");
        var jon = await _data.CreateCharacterAsync("Jon");
        await _data.SendAsync(MessageTestData.Draft(kira, jon) with { Title = "To Jon" });
        await _data.SendAsync(MessageTestData.Draft(jon, kira) with { Title = "To Kira" });
        await _data.SendAsync(MessageTestData.Draft(jon, jon, kira) with { Title = "To both" });

        var page = await Messages.GetMessagesAsync(AllMessages with { CharacterId = kira.CharacterId }, Token);

        Assert.Equal(["To both", "To Kira"], page.Items.Select(message => message.Title).Order());
    }

    [Fact]
    public async Task InboxFilterKeepsOnlyMessagesThatReachedThatInbox()
    {
        var rim = await _data.CreateNetworkAsync("rim");
        var kira = await _data.CreateCharacterAsync("Kira");
        var agent = await AddInboxAsync(await _data.CreateCharacterAsync("Vex"), rim, "shade");
        var coreInbox = agent.Inboxes.Single(inbox => inbox.Name == "vex").InboxId;
        var rimInbox = agent.Inboxes.Single(inbox => inbox.Name == "shade").InboxId;
        await _data.SendAsync(MessageTestData.Draft(kira, kira) with { Title = "To core", RecipientInboxIds = [coreInbox] });
        await _data.SendAsync(MessageTestData.Draft(kira, kira) with { Title = "To rim", RecipientInboxIds = [rimInbox] });

        var page = await Messages.GetMessagesAsync(AllMessages with { InboxId = rimInbox }, Token);

        Assert.Equal(["To rim"], page.Items.Select(message => message.Title));
    }

    [Fact]
    public async Task UndeliveredFilterKeepsOnlyMessagesWithAnUnreachedRecipient()
    {
        var kira = await _data.CreateCharacterAsync("Kira");
        var closed = await _data.SetInboxOpenAsync(await _data.CreateCharacterAsync("Jon"), false);
        await _data.SendAsync(MessageTestData.Draft(kira, kira) with { Title = "Delivered" });
        await _data.SendAsync(MessageTestData.Draft(kira, kira, closed) with { Title = "Partly delivered" });

        var page = await Messages.GetMessagesAsync(AllMessages with { OnlyUndelivered = true }, Token);

        Assert.Equal(["Partly delivered"], page.Items.Select(message => message.Title));
    }

    [Fact]
    public async Task ArchivedCharacterIsMarkedInTheDetails()
    {
        var kira = await _data.CreateCharacterAsync("Kira");
        var jon = await _data.CreateCharacterAsync("Jon");
        var sent = await _data.SendAsync(MessageTestData.Draft(kira, jon));
        var current = await _data.Characters.GetCharacterAsync(jon.CharacterId, Token);
        await _data.Characters.UpdateCharacterAsync(jon.CharacterId, current!.Version,
            Players.CharacterDefinitions.From(current) with { Status = CharacterStatus.Retired }, Token);
        await _data.Characters.ArchiveCharacterAsync(jon.CharacterId, Token);

        var opened = await Messages.OpenMessageAsync(sent.MessageId, Token);

        Assert.True(Assert.Single(opened.Value!.Recipients).Inbox!.Character.IsArchived);
    }

    [Fact]
    public async Task InboxThatCannotBeFoundIsShownWithoutAddressAndUnknownCharacter()
    {
        var kira = await _data.CreateCharacterAsync();
        var missingInbox = Guid.NewGuid();
        var missingCharacter = Guid.NewGuid();
        var messageId = Guid.NewGuid();
        await using (var session = factory.Services.GetRequiredService<IDocumentStore>().LightweightSession())
        {
            // History written before an inbox could be found, for example by a later import.
            session.Events.StartStream(messageId, new MessageSent(messageId, MessageTestData.InboxOf(kira), kira.CharacterId,
                [new MessageRecipient("#ghost@core", missingInbox, missingCharacter, true)], "Lost", "Body", null, [],
                factory.Clock.GetUtcNow()));
            await session.SaveChangesAsync(Token);
        }

        var opened = await Messages.OpenMessageAsync(messageId, Token);

        Assert.Equal(
            new MessageInbox(missingInbox, null, false, new MessageCharacter(missingCharacter, false, null, null, false)),
            Assert.Single(opened.Value!.Recipients).Inbox);
    }

    [Fact]
    public async Task OpeningAnUnknownMessageIsNotFound()
    {
        var result = await Messages.OpenMessageAsync(Guid.NewGuid(), Token);

        Assert.Equal(MessageOutcome.NotFound, result.Outcome);
    }

    [Fact]
    public async Task EveryOpeningIsRecorded()
    {
        var kira = await _data.CreateCharacterAsync();
        var sent = await _data.SendAsync(MessageTestData.Draft(kira, kira));

        await Messages.OpenMessageAsync(sent.MessageId, Token);
        await Messages.OpenMessageAsync(sent.MessageId, Token);

        Assert.Equal(
            [typeof(MessageSent), typeof(MessageOpened), typeof(MessageOpened)],
            (await factory.LoadStreamEventsAsync(sent.MessageId)).Select(stored => stored.EventType));
    }

    [Fact]
    public async Task DeliveryCheckGivesEachRecipientItsReason()
    {
        var kira = await _data.CreateCharacterAsync("Kira");
        var jon = await _data.CreateCharacterAsync("Jon");
        var closed = await _data.SetInboxOpenAsync(await _data.CreateCharacterAsync("Vex"), false);
        var archived = await _data.CreateArchivedCharacterAsync("Old Tom");
        var outsider = await _data.CreateCharacterInAsync("Zed", await _data.CreateNetworkAsync("rim"), hasDefaultNetwork: false);

        var report = await Messages.CheckDeliveryAsync(Check(kira, jon, closed, archived, outsider, jon), Token);

        Assert.Equal(
            [
                new RecipientCheck(MessageTestData.InboxOf(jon), RecipientDelivery.Delivered),
                new RecipientCheck(MessageTestData.InboxOf(closed), RecipientDelivery.ClosedInbox),
                new RecipientCheck(MessageTestData.InboxOf(archived), RecipientDelivery.ArchivedCharacter),
                new RecipientCheck(MessageTestData.InboxOf(outsider), RecipientDelivery.NoCommonNetwork)
            ],
            report.Value!.Recipients);
    }

    [Fact]
    public async Task DeliveryCheckSendsNothing()
    {
        var kira = await _data.CreateCharacterAsync("Kira");

        await Messages.CheckDeliveryAsync(Check(kira, kira), Token);

        Assert.Equal(0L, (await Messages.GetMessagesAsync(AllMessages, Token)).TotalCount);
    }

    [Fact]
    public async Task DeliveryCheckFromAClosedInboxIsRejected()
    {
        var kira = await _data.SetInboxOpenAsync(await _data.CreateCharacterAsync("Kira"), false);

        var report = await Messages.CheckDeliveryAsync(Check(kira, kira), Token);

        Assert.Equal(MessageOutcome.ClosedSenderInbox, report.Outcome);
    }

    [Fact]
    public async Task DeliveryCheckListsUnknownInboxes()
    {
        var kira = await _data.CreateCharacterAsync("Kira");
        var unknown = Guid.NewGuid();

        var report = await Messages.CheckDeliveryAsync(new DeliveryCheck(MessageTestData.InboxOf(kira), [unknown]), Token);

        Assert.Equal(Failure(MessageOutcome.UnknownInboxes, unknown), Describe(report));
    }

    private static MessageQuery AllMessages => new(null, null, false, 1);

    private static DeliveryCheck Check(CharacterSummary sender, params CharacterSummary[] recipients) =>
        new(MessageTestData.InboxOf(sender), [.. recipients.Select(MessageTestData.InboxOf)]);

    private static string Failure(MessageOutcome outcome, Guid subject) => $"{outcome}: {subject:D}";

    /// <summary>Two NPCs without the default network whose only shared network, without inboxes, is then disabled.</summary>
    private async Task<(CharacterSummary A, CharacterSummary B)> CharactersSharingOnlyADisabledNetworkAsync()
    {
        var corePlanets = await _data.CreateNetworkAsync("core-planets");
        var outerRim = await _data.CreateNetworkAsync("outer-rim");
        var spice = await _data.CreateNetworkAsync("spice-trade");
        var a = await _data.CreateCharacterInAsync("Kira", corePlanets, false, spice);
        var b = await _data.CreateCharacterInAsync("Vex", outerRim, false, spice);
        Assert.Equal(NetworkOutcome.Succeeded, (await _data.Networks.DisableNetworkAsync(spice.NetworkId, Token)).Outcome);
        return (a, b);
    }

    private static string Describe<T>(MessageResult<T> result)
        where T : class =>
        $"{result.Outcome}: {string.Join(", ", result.Subjects)}";

    private async Task<CharacterSummary> AddInboxAsync(
        CharacterSummary character,
        NetworkSummary network,
        string name)
    {
        var definition = Players.CharacterDefinitions.From(character) with
        {
            NetworkIds = [.. character.NetworkIds, network.NetworkId],
            Inboxes =
            [
                .. character.Inboxes.Select(inbox => new InboxInput(inbox.NetworkId, inbox.IsOpen, inbox.Name)),
                new InboxInput(network.NetworkId, true, name)
            ]
        };
        return (await _data.Characters.UpdateCharacterAsync(character.CharacterId, character.Version, definition, Token)).Value!;
    }
}
