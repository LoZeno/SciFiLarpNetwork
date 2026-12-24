using System.Net;
using SciFiLarpNetwork.Backend.Tests.Integration.Api;
using SciFiLarpNetwork.Backend.Tests.Integration.Devices;
using static SciFiLarpNetwork.Backend.Tests.Integration.Devices.DeviceApi;
using static SciFiLarpNetwork.Backend.Tests.Integration.Mailbox.MailboxTestData;

namespace SciFiLarpNetwork.Backend.Tests.Integration.Mailbox;

/// <summary>The Inbox and Sent views, read marks, and what players never learn (WEBFORM-33).</summary>
[Collection("Mailbox database")]
public sealed class MailboxViewsApiTests(AdministratorAuthenticationFactory factory) : IAsyncLifetime
{
    private const string InboxPath = $"{MailboxPath}/inbox";
    private const string SentPath = $"{MailboxPath}/sent";

    private readonly MailboxTestData data = new(factory);

    public async ValueTask InitializeAsync() => await factory.ResetAsync();

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;

    [Fact]
    public async Task ReceivedMessageShowsItsSenderTitleTimeAndUnreadState()
    {
        var kira = await data.Characters.SignedInAsync();
        var vex = await data.Characters.SignedInAsync("Vex", "vex");
        var sent = await data.SentAsync(kira, addresses: "#vex@public");

        var entry = Assert.Single((await data.DocumentAsync(vex, InboxPath)).Entities()).GetProperty("properties");

        Assert.Equal(
            (sent.MessageId, "Supply run", "#kira@public", sent.SentAtUtc, false),
            (entry.GetProperty("messageId").GetGuid(), entry.GetProperty("title").GetString(),
                entry.GetProperty("senderAddress").GetString(), entry.GetProperty("sentAtUtc").GetDateTimeOffset(),
                entry.GetProperty("isRead").GetBoolean()));
    }

    [Fact]
    public async Task SentViewListsTheAddressesAsGiven()
    {
        var kira = await data.Characters.SignedInAsync();
        await data.SentAsync(kira, addresses: ["#Vex@public", "#nobody@public"]);

        var entry = Assert.Single((await data.DocumentAsync(kira, SentPath)).Entities()).GetProperty("properties");

        Assert.Equal(["#Vex@public", "#nobody@public"],
            entry.GetProperty("recipientAddresses").EnumerateArray().Select(address => address.GetString()));
    }

    [Fact]
    public async Task ReceivedMessageNeverShowsItsOtherRecipients()
    {
        var kira = await data.Characters.SignedInAsync();
        var vex = await data.Characters.SignedInAsync("Vex", "vex");
        await data.Characters.SignedInAsync("Jon", "jon");
        var sent = await data.SentAsync(kira, addresses: ["#vex@public", "#jon@public"]);

        var answers = await data.BodyAsync(vex, InboxPath) + await data.BodyAsync(vex, $"{InboxPath}/{sent.MessageId:D}");

        Assert.Equal(
            (false, false, false),
            (answers.Contains("jon", StringComparison.OrdinalIgnoreCase),
                answers.Contains("\"recipientAddresses\"", StringComparison.Ordinal),
                answers.Contains("\"recipientCount\"", StringComparison.Ordinal)));
    }

    [Fact]
    public async Task NoMailboxAnswerHoldsTheSendersCharacterName()
    {
        var kira = await data.Characters.SignedInAsync();
        var ilsa = await data.Characters.SignedInAsync("Ilsa Marrow", "shadow");
        var sent = await data.SentAsync(ilsa, addresses: "#kira@public");

        var answers = await data.BodyAsync(kira, InboxPath) + await data.BodyAsync(kira, $"{InboxPath}/{sent.MessageId:D}");

        Assert.Equal((false, true), (answers.Contains("Ilsa", StringComparison.OrdinalIgnoreCase), answers.Contains("#shadow@public", StringComparison.Ordinal)));
    }

    [Fact]
    public async Task SentViewIsUnchangedAfterTheReachedInboxIsRenamedAndClosed()
    {
        var kira = await data.Characters.SignedInAsync();
        var vex = await data.Characters.SignedInAsync("Vex", "vex");
        var sent = await data.SentAsync(kira, addresses: "#vex@public");
        var detailsPath = $"{SentPath}/{sent.MessageId:D}";
        var before = await data.BodyAsync(kira, SentPath) + await data.BodyAsync(kira, detailsPath);

        await data.Characters.ChangeInboxAsync(vex, "other", isOpen: false);

        Assert.Equal(before, await data.BodyAsync(kira, SentPath) + await data.BodyAsync(kira, detailsPath));
    }

    [Fact]
    public async Task NoSentAnswerHoldsTheReachedInboxOrItsDelivery()
    {
        var kira = await data.Characters.SignedInAsync();
        var vex = await data.Characters.SignedInAsync("Vex", "vex");
        var sent = await data.SentAsync(kira, addresses: "#vex@public");
        var vexInboxId = (await data.Characters.ChangeInboxAsync(vex, "vex", isOpen: true)).Inboxes.Single().InboxId;

        var answers = await data.BodyAsync(kira, SentPath) + await data.BodyAsync(kira, $"{SentPath}/{sent.MessageId:D}");

        Assert.Equal((false, false), (answers.Contains(vexInboxId.ToString("D"), StringComparison.OrdinalIgnoreCase), answers.Contains("deliver", StringComparison.OrdinalIgnoreCase)));
    }

    [Fact]
    public async Task ReadingAMessageDoesNotMarkItRead()
    {
        var kira = await data.Characters.SignedInAsync();
        var vex = await data.Characters.SignedInAsync("Vex", "vex");
        var sent = await data.SentAsync(kira, addresses: "#vex@public");

        await data.BodyAsync(vex, $"{InboxPath}/{sent.MessageId:D}");

        Assert.Equal(1, await data.UnreadCountAsync(vex));
    }

    [Fact]
    public async Task MarkingAMessageReadLowersTheUnreadCount()
    {
        var kira = await data.Characters.SignedInAsync();
        var vex = await data.Characters.SignedInAsync("Vex", "vex");
        var first = await data.SentAsync(kira, addresses: "#vex@public");
        await data.SentAsync(kira, addresses: "#vex@public");

        using var response = await data.MarkReadAsync(vex, first.MessageId);

        Assert.Equal((HttpStatusCode.OK, 1), (response.StatusCode, (await ReadAsync(response)).Property("unreadCount").GetInt32()));
    }

    [Fact]
    public async Task MarkingAMessageReadAgainChangesNothing()
    {
        var kira = await data.Characters.SignedInAsync();
        var vex = await data.Characters.SignedInAsync("Vex", "vex");
        var sent = await data.SentAsync(kira, addresses: "#vex@public");
        using (await data.MarkReadAsync(vex, sent.MessageId))
        {
        }

        using var response = await data.MarkReadAsync(vex, sent.MessageId);

        Assert.Equal(0, (await ReadAsync(response)).Property("unreadCount").GetInt32());
    }

    [Fact]
    public async Task MessageReadByOneRecipientStaysUnreadForAnother()
    {
        var kira = await data.Characters.SignedInAsync();
        var vex = await data.Characters.SignedInAsync("Vex", "vex");
        var jon = await data.Characters.SignedInAsync("Jon", "jon");
        var sent = await data.SentAsync(kira, addresses: ["#vex@public", "#jon@public"]);

        using (await data.MarkReadAsync(vex, sent.MessageId))
        {
        }

        Assert.Equal(1, await data.UnreadCountAsync(jon));
    }

    [Fact]
    public async Task AMessageNotReceivedCannotBeMarkedRead()
    {
        var kira = await data.Characters.SignedInAsync();
        var sent = await data.SentAsync(kira, addresses: "#vex@public");

        using var response = await data.MarkReadAsync(kira, sent.MessageId);

        Assert.Equal(new ErrorSnapshot(HttpStatusCode.NotFound, "errors.notFound"), await ErrorAsync(response));
    }

    [Fact]
    public async Task ViewsShowTwentyMessagesAPageNewestFirst()
    {
        var kira = await data.Characters.SignedInAsync();
        List<Guid> sent = [];
        for (var index = 0; index < 21; index++)
        {
            sent.Add((await data.SentAsync(kira)).MessageId);
        }

        var second = await data.DocumentAsync(kira, $"{SentPath}?page=2");

        Assert.Equal(
            (sent[0].ToString("D"), 2, 21L),
            (string.Join(',', second.Entities().Select(entity => entity.GetProperty("properties").GetProperty("messageId").GetGuid().ToString("D"))),
                second.Property("pageCount").GetInt32(), second.Property("totalCount").GetInt64()));
    }

    [Fact]
    public async Task APagePastTheEndAnswersWithTheLastPage()
    {
        var kira = await data.Characters.SignedInAsync();
        List<Guid> sent = [];
        for (var index = 0; index < 21; index++)
        {
            sent.Add((await data.SentAsync(kira)).MessageId);
        }

        using (await data.HideAsync(kira, "sent", sent[0]))
        {
        }

        var page = await data.DocumentAsync(kira, $"{SentPath}?page=2");

        Assert.Equal((1, 1, 20, true),
            (page.Property("pageNumber").GetInt32(), page.Property("pageCount").GetInt32(), page.Entities().Length,
                page.LinkHref("self")?.EndsWith("/sent?page=1", StringComparison.Ordinal)));
    }

    [Theory]
    [InlineData("")]
    [InlineData("/inbox")]
    [InlineData("/sent")]
    [InlineData("/inbox/5b7e3c1a-9d2f-4e8b-a6c0-1f3d5e7a9b2c")]
    [InlineData("/sent/5b7e3c1a-9d2f-4e8b-a6c0-1f3d5e7a9b2c")]
    public async Task EveryReadIsRefusedOnceTheInboxIsClosed(string path)
    {
        var kira = await data.Characters.SignedInAsync();
        await data.Characters.ChangeInboxAsync(kira, "kira", isOpen: false);

        using var response = await data.GetAsync(kira, MailboxPath + path);

        Assert.Equal(new ErrorSnapshot(HttpStatusCode.Conflict, "errors.noSenderInbox"), await ErrorAsync(response));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task SessionLinksTheMailboxOnlyWithAnOpenInbox(bool isOpen)
    {
        var kira = await data.Characters.SignedInAsync();
        await data.Characters.ChangeInboxAsync(kira, "kira", isOpen);

        using var response = await data.GetAsync(kira, $"{DevicePath}/character-session");

        Assert.Equal(isOpen ? MailboxPath : null, (await ReadAsync(response)).LinkHref("urn:scifilarnetwork:rels:mailbox"));
    }
}
