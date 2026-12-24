using System.Net;
using SciFiLarpNetwork.Backend.Tests.Integration.Api;
using SciFiLarpNetwork.Backend.Tests.Integration.Devices;
using static SciFiLarpNetwork.Backend.Tests.Integration.Devices.DeviceApi;
using static SciFiLarpNetwork.Backend.Tests.Integration.Mailbox.MailboxTestData;

namespace SciFiLarpNetwork.Backend.Tests.Integration.Mailbox;

/// <summary><b>Hide</b> takes a message out of one view of one inbox only (WEBFORM-33).</summary>
[Collection("Mailbox database")]
public sealed class MailboxHideApiTests(AdministratorAuthenticationFactory factory) : IAsyncLifetime
{
    private static readonly Guid RequestId = new("3e9a7c41-0b6d-4f28-8e15-7c2a9d4b6f03");

    private readonly MailboxTestData data = new(factory);

    public async ValueTask InitializeAsync() => await factory.ResetAsync();

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;

    [Fact]
    public async Task HiddenMessageLeavesTheInboxView()
    {
        var (_, vex, sent) = await ReceivedAsync();
        using (await data.HideAsync(vex, "inbox", sent.MessageId))
        {
        }

        Assert.Empty((await data.DocumentAsync(vex, $"{MailboxPath}/inbox")).Entities());
    }

    [Fact]
    public async Task HidingAnUnreadMessageTakesItOutOfTheUnreadCount()
    {
        var (_, vex, sent) = await ReceivedAsync();

        using var response = await data.HideAsync(vex, "inbox", sent.MessageId);

        Assert.Equal((HttpStatusCode.OK, 0), (response.StatusCode, (await ReadAsync(response)).Property("unreadCount").GetInt32()));
    }

    [Fact]
    public async Task HidingOnTheInboxSideLeavesTheSentView()
    {
        var (kira, vex, sent) = await ReceivedAsync();
        using (await data.HideAsync(vex, "inbox", sent.MessageId))
        {
        }

        Assert.Single((await data.DocumentAsync(kira, $"{MailboxPath}/sent")).Entities());
    }

    [Fact]
    public async Task HidingInTheSentViewLeavesTheRecipientsInbox()
    {
        var (kira, vex, sent) = await ReceivedAsync();
        using (await data.HideAsync(kira, "sent", sent.MessageId))
        {
        }

        Assert.Equal((0, 1),
            ((await data.DocumentAsync(kira, $"{MailboxPath}/sent")).Entities().Length,
                (await data.DocumentAsync(vex, $"{MailboxPath}/inbox")).Entities().Length));
    }

    [Fact]
    public async Task HiddenMessageCannotBeOpened()
    {
        var (_, vex, sent) = await ReceivedAsync();
        using (await data.HideAsync(vex, "inbox", sent.MessageId))
        {
        }

        using var response = await data.GetAsync(vex, $"{MailboxPath}/inbox/{sent.MessageId:D}");

        Assert.Equal(new ErrorSnapshot(HttpStatusCode.NotFound, "errors.notFound"), await ErrorAsync(response));
    }

    [Fact]
    public async Task RepeatedHideReturnsTheFirstResult()
    {
        var (_, vex, sent) = await ReceivedAsync();
        using (await data.HideAsync(vex, "inbox", sent.MessageId, RequestId))
        {
        }

        using var response = await data.HideAsync(vex, "inbox", sent.MessageId, RequestId);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task HideArrivingAfterItsIdWasClosedIsRefused()
    {
        var (_, vex, sent) = await ReceivedAsync();
        using (await data.CloseHideAsync(vex, RequestId))
        {
        }

        using var response = await data.HideAsync(vex, "inbox", sent.MessageId, RequestId);

        Assert.Equal(new ErrorSnapshot(HttpStatusCode.Conflict, "errors.requestCancelled"), await ErrorAsync(response));
    }

    [Fact]
    public async Task ClosingAHideThatArrivedSaysItSucceeded()
    {
        var (_, vex, sent) = await ReceivedAsync();
        using (await data.HideAsync(vex, "inbox", sent.MessageId, RequestId))
        {
        }

        using var response = await data.CloseHideAsync(vex, RequestId);

        Assert.True((await ReadAsync(response)).Property("succeeded").GetBoolean());
    }

    [Fact]
    public async Task AnotherCharacterCannotHideAMessageItNeverReceived()
    {
        var (kira, _, sent) = await ReceivedAsync();

        using var response = await data.HideAsync(kira, "inbox", sent.MessageId);

        Assert.Equal(new ErrorSnapshot(HttpStatusCode.NotFound, "errors.notFound"), await ErrorAsync(response));
    }

    [Fact]
    public async Task OverlappingReadAndHideMarksOnOneInboxAllSucceed()
    {
        var kira = await data.Characters.SignedInAsync();
        var vex = await data.Characters.SignedInAsync("Vex", "vex");
        var sent = new List<SentSnapshot>();
        for (var index = 0; index < 8; index++)
        {
            sent.Add(await data.SentAsync(kira, addresses: "#vex@public"));
        }

        var responses = await Task.WhenAll(sent.Select((message, index) => index % 2 == 0
            ? data.MarkReadAsync(vex, message.MessageId)
            : data.HideAsync(vex, "inbox", message.MessageId)));
        var statuses = string.Join(",", responses.Select(response => (int)response.StatusCode));
        foreach (var response in responses)
        {
            response.Dispose();
        }

        Assert.Equal((string.Join(",", Enumerable.Repeat(200, 8)), 0, 4),
            (statuses, await data.UnreadCountAsync(vex), await data.ReceivedCountAsync(vex)));
    }

    private async Task<(Contacts.SignedInCharacter Kira, Contacts.SignedInCharacter Vex, SentSnapshot Sent)> ReceivedAsync()
    {
        var kira = await data.Characters.SignedInAsync();
        var vex = await data.Characters.SignedInAsync("Vex", "vex");
        return (kira, vex, await data.SentAsync(kira, addresses: "#vex@public"));
    }
}
