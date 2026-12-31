using System.Net;
using Marten;
using SciFiLarpNetwork.Backend.Domain.GameSettings;
using SciFiLarpNetwork.Backend.Domain.Mailbox;
using SciFiLarpNetwork.Backend.Infrastructure.Mailbox.MailboxDocuments;
using SciFiLarpNetwork.Backend.Tests.Integration.Api;
using SciFiLarpNetwork.Backend.Tests.Integration.Devices;
using SciFiLarpNetwork.Backend.Tests.Integration.HackingPlugs;

namespace SciFiLarpNetwork.Backend.Tests.Integration.Breaches;

/// <summary>What a hacker sees and reads of an open inbox, and what its locks hold back (WEBFORM-12).</summary>
[Collection("BreachMessages database")]
public sealed class BreachMessagesApiTests(AdministratorAuthenticationFactory factory) : IAsyncLifetime
{
    private static readonly ErrorSnapshot Gone = new(HttpStatusCode.NotFound, "errors.breachMessageGone");
    private static readonly ErrorSnapshot Locked = new(HttpStatusCode.Forbidden, "errors.breachMessageLocked");
    private static readonly ErrorSnapshot InboxNotOpen = new(HttpStatusCode.Forbidden, "errors.nodeNotOpen");

    private readonly BreachMessageTestData _data = new(factory);

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    public async ValueTask InitializeAsync()
    {
        await factory.ResetAsync();
        await _data.StartAsync();
    }

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;

    [Theory]
    [InlineData(MailboxView.Inbox, "Received")]
    [InlineData(MailboxView.Sent, "Sent")]
    public async Task ViewListsOnlyItsOwnMessages(MailboxView view, string expected)
    {
        await _data.MessageInAsync(MailboxView.Inbox, title: "Received");
        await _data.MessageInAsync(MailboxView.Sent, title: "Sent");
        await _data.OpenInboxAsync();

        Assert.Equal([expected], await TitlesAsync(view));
    }

    [Fact]
    public async Task MessagesOfOtherInboxesAreNotListed()
    {
        var other = await _data.Nodes.TargetAsync(_data.Network.NetworkId, "vex", name: "Vex Three");
        await _data.SendAsync(_data.Kael, [other]);
        await _data.OpenInboxAsync();

        Assert.Empty(await _data.RowsAsync());
    }

    [Fact]
    public async Task NewestMessageComesFirst()
    {
        await _data.MessageInAsync(MailboxView.Inbox, title: "Old");
        await _data.MessageInAsync(MailboxView.Inbox, title: "New");
        await _data.OpenInboxAsync();

        Assert.Equal(["New", "Old"], await TitlesAsync(MailboxView.Inbox));
    }

    [Fact]
    public async Task TwentyMessagesFillAPage()
    {
        for (var index = 0; index < 21; index++)
        {
            await _data.MessageInAsync(MailboxView.Inbox);
        }

        await _data.OpenInboxAsync();

        Assert.Equal((20, 1), ((await _data.RowsAsync()).Length, (await _data.RowsAsync(page: 2)).Length));
    }

    [Fact]
    public async Task ClosedInboxListsNothing()
    {
        await _data.MessageInAsync(MailboxView.Inbox);

        Assert.Equal(InboxNotOpen,
            await _data.Nodes.Breaches.RefusalAsync(_data.Hacker, HttpMethod.Get, _data.ViewPath(MailboxView.Inbox)));
    }

    [Fact]
    public async Task MessageOfAClosedInboxIsNotRead()
    {
        var message = await _data.MessageInAsync(MailboxView.Inbox);

        Assert.Equal(InboxNotOpen, await _data.OpenRefusalAsync(_data.PlaceOf(message)));
    }

    [Fact]
    public async Task StorageHasNoMessages()
    {
        var node = await _data.Nodes.FilledStorageAsync(new(_data.Raven.CharacterId, _data.Network.NetworkId));
        await _data.Nodes.OpenAsync(_data.Hacker, node);

        Assert.Equal(HttpStatusCode.NotFound,
            await _data.Nodes.Breaches.StatusAsync(_data.Hacker, _data.ViewPath(MailboxView.Inbox, node)));
    }

    [Theory]
    [InlineData(MailboxView.Inbox, 0, 0, false)]
    [InlineData(MailboxView.Inbox, 0, 3, false)]
    [InlineData(MailboxView.Inbox, 5, 3, true)]
    [InlineData(MailboxView.Sent, 0, 0, false)]
    [InlineData(MailboxView.Sent, 0, 3, false)]
    [InlineData(MailboxView.Sent, 5, 3, true)]
    public async Task OnlyAMessageAboveTheInboxLevelIsLocked(MailboxView view, int messageLevel, int inboxLevel, bool isLocked)
    {
        await _data.MessageInAsync(view, messageLevel);
        await _data.OpenInboxAsync(inboxLevel);

        Assert.Equal([(false, isLocked)], await _data.MarksAsync(view));
    }

    [Theory]
    [InlineData(MailboxView.Inbox, 0, 0, 1)]
    [InlineData(MailboxView.Inbox, 0, 3, 4)]
    [InlineData(MailboxView.Inbox, 5, 3, 6)]
    [InlineData(MailboxView.Sent, 0, 0, 1)]
    [InlineData(MailboxView.Sent, 0, 3, 4)]
    [InlineData(MailboxView.Sent, 5, 3, 6)]
    public async Task HiddenMessageIsOneLevelHarder(MailboxView view, int messageLevel, int inboxLevel, int expected)
    {
        await ShowLevelsAsync();
        await _data.HideAsync(await _data.MessageInAsync(view, messageLevel), view);
        await _data.OpenInboxAsync(inboxLevel);

        Assert.Equal(expected, Assert.Single(await _data.RowsAsync(view)).GetProperty("level").GetInt32());
    }

    [Theory]
    [InlineData(MailboxView.Inbox)]
    [InlineData(MailboxView.Sent)]
    public async Task HiddenMessageIsMarkedAndLocked(MailboxView view)
    {
        await _data.HideAsync(await _data.MessageInAsync(view), view);
        await _data.OpenInboxAsync();

        Assert.Equal([(true, true)], await _data.MarksAsync(view));
    }

    [Theory]
    [InlineData(MailboxView.Inbox)]
    [InlineData(MailboxView.Sent)]
    public async Task HidingIsNoHarderForTheOtherSide(MailboxView view)
    {
        var otherView = view == MailboxView.Inbox ? MailboxView.Sent : MailboxView.Inbox;
        await _data.HideAsync(await _data.MessageInAsync(view), view);
        await _data.Nodes.OpenAsync(_data.Hacker, _data.KaelInbox);

        Assert.Equal([(false, false)], await _data.MarksAsync(otherView, _data.KaelInbox));
    }

    [Fact]
    public async Task HackedCopyLeavesTheHiddenCopyLocked()
    {
        var message = await EncryptedInTwoOpenInboxesAsync();
        await _data.HideAsync(message);
        await _data.HackAsync(KaelPlaceOf(message));

        Assert.Equal(Locked, await _data.OpenRefusalAsync(_data.PlaceOf(message)));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task FailureInOneInboxMakesTheOtherWait(bool failsInHidden)
    {
        var message = await EncryptedInTwoOpenInboxesAsync();
        await _data.HideAsync(message);
        Guid[] places = [_data.PlaceOf(message), KaelPlaceOf(message)];
        await _data.FailAsync(places[failsInHidden ? 0 : 1]);

        Assert.Equal("errors.challengeCooldown", (await _data.ChallengeRefusalAsync(places[failsInHidden ? 1 : 0])).Code);
    }

    [Fact]
    public async Task FailureMakesNoOtherMessageWait()
    {
        var first = _data.PlaceOf(await _data.MessageInAsync(MailboxView.Inbox, 1));
        var second = _data.PlaceOf(await _data.MessageInAsync(MailboxView.Inbox, 1));
        await _data.OpenInboxAsync();
        await _data.FailAsync(first);
        await _data.HackAsync(second);

        Assert.True(await _data.IsReadableAsync(second));
    }

    [Theory]
    [InlineData(MailboxView.Inbox)]
    [InlineData(MailboxView.Sent)]
    public async Task ListTellsNothingOfALockedMessage(MailboxView view)
    {
        await SecretInAsync(view);
        await _data.OpenInboxAsync();

        AssertTellsNothing((await _data.ListAsync(view)).Root.GetRawText());
    }

    [Theory]
    [InlineData(MailboxView.Inbox)]
    [InlineData(MailboxView.Sent)]
    public async Task RefusalTellsNothingOfALockedMessage(MailboxView view)
    {
        var message = await SecretInAsync(view);
        await _data.OpenInboxAsync();
        using var response = await _data.SendOpenAsync(_data.PlaceOf(message, view));

        AssertTellsNothing(await response.Content.ReadAsStringAsync(Token));
    }

    [Fact]
    public async Task LockedMessageIsRefused()
    {
        var message = await _data.MessageInAsync(MailboxView.Inbox, 2);
        await _data.OpenInboxAsync();

        Assert.Equal(Locked, await _data.OpenRefusalAsync(_data.PlaceOf(message)));
    }

    [Theory]
    [InlineData(MailboxView.Inbox)]
    [InlineData(MailboxView.Sent)]
    public async Task LocksSayNoLevelWhileTheSettingsHideThem(MailboxView view)
    {
        await _data.MessageInAsync(view, 4);
        await _data.OpenInboxAsync();

        Assert.DoesNotContain("\"level\":4", (await _data.ListAsync(view)).Root.GetRawText());
    }

    [Fact]
    public async Task HackedMessageShowsItsAttachmentsToo()
    {
        var message = await SecretInAsync(MailboxView.Inbox);
        await _data.OpenInboxAsync();
        await _data.HackAsync(_data.PlaceOf(message));

        Assert.Contains("Secret map", (await _data.OpenedAsync(_data.PlaceOf(message))).Root.GetRawText());
    }

    [Theory]
    [InlineData(0, HttpStatusCode.OK)]
    [InlineData(4, HttpStatusCode.NotFound)]
    public async Task OnlyThePictureOfAnOpenMessageIsServed(int level, HttpStatusCode expected)
    {
        var picture = (await _data.Nodes.Storages.UploadPictureAsync()).MediaId;
        await _data.SendAsync(_data.Kael, [_data.Raven], level, $"![Map](media:{picture:D})", mediaIds: [picture]);
        await _data.OpenInboxAsync();

        Assert.Equal(expected, await PictureStatusAsync(picture));
    }

    [Theory]
    [InlineData(0, HttpStatusCode.OK)]
    [InlineData(4, HttpStatusCode.NotFound)]
    public async Task OnlyThePictureOfAnOpenAttachmentIsServed(int level, HttpStatusCode expected)
    {
        var picture = (await _data.Nodes.Storages.UploadPictureAsync()).MediaId;
        await _data.SendAsync(_data.Kael, [_data.Raven], level,
            attachments: [BreachMessageTestData.Attachment(body: $"![Map](media:{picture:D})")], mediaIds: [picture]);
        await _data.OpenInboxAsync();

        Assert.Equal(expected, await PictureStatusAsync(picture));
    }

    [Fact]
    public async Task PictureOfAMessageInAnInboxThatIsNotOpenIsNotServed()
    {
        var picture = (await _data.Nodes.Storages.UploadPictureAsync()).MediaId;
        await _data.SendAsync(_data.Kael, [_data.Raven], body: $"![Map](media:{picture:D})", mediaIds: [picture]);
        var other = await _data.Nodes.TargetAsync(_data.Network.NetworkId, "vex", name: "Vex Three");
        await _data.SendAsync(_data.Kael, [other]);
        await _data.Nodes.OpenAsync(_data.Hacker, BreachMessageTestData.InboxOf(other));

        Assert.Equal(HttpStatusCode.NotFound, await PictureStatusAsync(picture));
    }

    [Fact]
    public async Task ReceivedMessageNamesOnlyItsSender()
    {
        var other = await _data.Nodes.TargetAsync(_data.Network.NetworkId, "vex", name: "Vex Three");
        var message = await _data.SendAsync(_data.Kael, [_data.Raven, other]);
        await _data.OpenInboxAsync();

        Assert.DoesNotContain("vex", (await _data.OpenedAsync(_data.PlaceOf(message))).Root.GetRawText());
    }

    [Fact]
    public async Task SentMessageNamesItsRecipients()
    {
        await _data.MessageInAsync(MailboxView.Sent);
        await _data.OpenInboxAsync();

        Assert.Equal(["#kael@enemy"], Assert.Single(await _data.RowsAsync(MailboxView.Sent)).GetProperty("addresses")
            .EnumerateArray().Select(address => address.GetString()));
    }

    [Fact]
    public async Task SentMessageSaysNothingOfDelivery()
    {
        var message = await _data.MessageInAsync(MailboxView.Sent);
        await _data.OpenInboxAsync();

        Assert.DoesNotContain("deliver", (await _data.OpenedAsync(_data.PlaceOf(message, MailboxView.Sent))).Root.GetRawText(),
            StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task ReadMessageStaysUnreadForItsOwner()
    {
        var message = await _data.MessageInAsync(MailboxView.Inbox);
        await _data.OpenInboxAsync();
        await _data.OpenedAsync(_data.PlaceOf(message));

        await using var session = _data.Nodes.Storages.Store.QuerySession();
        var entry = await session.LoadAsync<MailboxEntryDocument>(
            MailboxRules.EntryId(_data.RavenInbox, MailboxView.Inbox, message), Token);
        Assert.False(entry!.IsRead);
    }

    [Fact]
    public async Task MessageHiddenDuringTheBreachLocks()
    {
        var message = await _data.MessageInAsync(MailboxView.Inbox);
        await _data.OpenInboxAsync();
        await _data.OpenedAsync(_data.PlaceOf(message));
        await _data.HideAsync(message);

        Assert.Equal(Locked, await _data.OpenRefusalAsync(_data.PlaceOf(message)));
    }

    [Fact]
    public async Task HackedMessageHiddenLaterLocksAgain()
    {
        var message = await _data.MessageInAsync(MailboxView.Inbox, 2);
        await _data.OpenInboxAsync();
        await _data.HackAsync(_data.PlaceOf(message));
        await _data.HideAsync(message);

        Assert.Equal(Locked, await _data.OpenRefusalAsync(_data.PlaceOf(message)));
    }

    [Fact]
    public async Task RaisedInboxClosesItsMessages()
    {
        var message = await _data.MessageInAsync(MailboxView.Inbox);
        await _data.OpenInboxAsync(level: 1);
        await _data.SetInboxLevelAsync(2);

        Assert.Equal(InboxNotOpen, await _data.OpenRefusalAsync(_data.PlaceOf(message)));
    }

    [Fact]
    public async Task HackedHiddenMessageCanBeRead()
    {
        var place = await HackedHiddenMessageAsync();

        Assert.True(await _data.IsReadableAsync(place));
    }

    [Fact]
    public async Task HackedHiddenMessageLocksAgainWhenItsInboxIsRaised()
    {
        var place = await HackedHiddenMessageAsync();
        await _data.OpenInboxAsync(level: 1);

        Assert.Equal(Locked, await _data.OpenRefusalAsync(place));
    }

    [Fact]
    public async Task LoweredInboxKeepsItsMessagesOpen()
    {
        await _data.MessageInAsync(MailboxView.Inbox, 2);
        await _data.OpenInboxAsync(level: 3);
        await _data.SetInboxLevelAsync(1);

        Assert.Equal([(false, false)], await _data.MarksAsync());
    }

    [Fact]
    public async Task InboxSavedBeforeItsLevelsWereKeptHasItsLocks()
    {
        await _data.MessageInAsync(MailboxView.Inbox, 4);
        await _data.MessageInAsync(MailboxView.Inbox, 2);
        await _data.SetInboxLevelAsync(3);
        await _data.ForgetInboxLevelsAsync();
        await _data.Nodes.WinAsync(_data.Hacker, _data.RavenInbox);

        Assert.Equal([(false, false), (false, true)], await _data.MarksAsync());
    }

    [Fact]
    public async Task UnknownMessageIsGone()
    {
        await _data.OpenInboxAsync();

        Assert.Equal(Gone, await _data.OpenRefusalAsync(Guid.NewGuid()));
    }

    [Fact]
    public async Task MessageIsNotReadThroughAnotherOpenInbox()
    {
        var message = await EncryptedInTwoOpenInboxesAsync(level: 0);

        Assert.Equal(Gone, await _data.OpenRefusalAsync(KaelPlaceOf(message)));
    }

    [Fact]
    public async Task ChallengeOfAMessageInAClosedInboxHasNoTarget()
    {
        var message = await _data.MessageInAsync(MailboxView.Inbox, 1);

        Assert.Equal(HttpStatusCode.NotFound, (await _data.ChallengeRefusalAsync(_data.PlaceOf(message))).Status);
    }

    [Fact]
    public async Task HackedMessageDecodesUntilItWasShown()
    {
        var place = _data.PlaceOf(await _data.MessageInAsync(MailboxView.Inbox, 1));
        await _data.OpenInboxAsync();
        await _data.HackAsync(place);
        var before = IsDecoding(await _data.OpenedAsync(place));
        using var marked = await _data.Nodes.Breaches.SendAsync(_data.Hacker, HttpMethod.Post,
            $"{_data.MessagePath(place)}/decoding");

        Assert.Equal((true, false), (before, IsDecoding(await _data.OpenedAsync(place))));
    }

    [Fact]
    public async Task MessageThatOpenedWithAProtectedInboxDecodes()
    {
        var message = await _data.MessageInAsync(MailboxView.Inbox);
        await _data.OpenInboxAsync(level: 1);

        Assert.True(IsDecoding(await _data.OpenedAsync(_data.PlaceOf(message))));
    }

    [Fact]
    public async Task GuaranteePlugOpensALockedMessageAtOnce()
    {
        var place = _data.PlaceOf(await _data.MessageInAsync(MailboxView.Inbox, 2));
        await _data.OpenInboxAsync();
        var plug = await new HackingPlugTestData(factory).CreateAsync();
        await _data.Nodes.Breaches.Challenges.StartedAsync(_data.Hacker, place, plug.Code, "message");

        Assert.True(await _data.IsReadableAsync(place));
    }

    [Fact]
    public async Task MessageThatNeededNoChallengeDoesNotDecode()
    {
        var message = await _data.MessageInAsync(MailboxView.Inbox);
        await _data.OpenInboxAsync();

        Assert.False(IsDecoding(await _data.OpenedAsync(_data.PlaceOf(message))));
    }

    [Fact]
    public async Task EndedBreachShowsNoMessages()
    {
        await _data.OpenInboxAsync();
        await _data.Nodes.Breaches.LeaveAsync(_data.Hacker);

        Assert.Equal(HttpStatusCode.Unauthorized,
            await _data.Nodes.Breaches.StatusAsync(_data.Hacker, _data.ViewPath(MailboxView.Inbox)));
    }

    private static bool IsDecoding(SirenDocument message) =>
        message.Root.GetProperty("actions").EnumerateArray()
            .Any(action => action.GetProperty("name").GetString() == "mark-decoded");

    private static void AssertTellsNothing(string answer) =>
        Assert.DoesNotContain("secret", answer, StringComparison.OrdinalIgnoreCase);

    private Guid KaelPlaceOf(Guid messageId) => _data.PlaceOf(messageId, MailboxView.Sent, _data.KaelInbox);

    /// <summary>From Kael to Raven, with both inboxes open to the hacker.</summary>
    private async Task<Guid> EncryptedInTwoOpenInboxesAsync(int level = 1)
    {
        var message = await _data.MessageInAsync(MailboxView.Inbox, level);
        await _data.OpenInboxAsync();
        await _data.Nodes.OpenAsync(_data.Hacker, _data.KaelInbox);
        return message;
    }

    private Task<Guid> SecretInAsync(MailboxView view) =>
        _data.MessageInAsync(view, 4, "Secret body", "Secret title",
            BreachMessageTestData.Attachment("Secret map", "Secret gate"));

    private Task ShowLevelsAsync() => _data.Nodes.Breaches.Challenges.SaveSettingsAsync(
        HackingSettings.Default with { ShowLevelsToHackers = true });

    private async Task<Guid> HackedHiddenMessageAsync()
    {
        var message = await _data.MessageInAsync(MailboxView.Inbox);
        await _data.HideAsync(message);
        await _data.OpenInboxAsync();
        var place = _data.PlaceOf(message);
        await _data.HackAsync(place);
        return place;
    }

    private Task<HttpStatusCode> PictureStatusAsync(Guid mediaId) =>
        _data.Nodes.Breaches.StatusAsync(_data.Hacker, $"{BreachTestData.BreachPath}/media/{mediaId:D}/content");

    private async Task<string?[]> TitlesAsync(MailboxView view) =>
        [.. (await _data.RowsAsync(view)).Select(row => row.GetProperty("title").GetString())];
}
