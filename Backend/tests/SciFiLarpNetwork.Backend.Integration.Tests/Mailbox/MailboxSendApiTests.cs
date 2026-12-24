using System.Net;
using SciFiLarpNetwork.Backend.Tests.Integration.Api;
using SciFiLarpNetwork.Backend.Tests.Integration.Devices;
using static SciFiLarpNetwork.Backend.Tests.Integration.Devices.DeviceApi;
using static SciFiLarpNetwork.Backend.Tests.Integration.Mailbox.MailboxTestData;

namespace SciFiLarpNetwork.Backend.Tests.Integration.Mailbox;

/// <summary>Sending from the player mailbox, and closing a send whose answer never arrived (WEBFORM-33).</summary>
[Collection("Mailbox database")]
public sealed class MailboxSendApiTests(AdministratorAuthenticationFactory factory) : IAsyncLifetime
{
    private static readonly Guid RequestId = new("6d0c2b8e-61f4-4a3f-9a0e-2b7d4c9e1f05");

    private readonly MailboxTestData data = new(factory);

    public async ValueTask InitializeAsync() => await factory.ResetAsync();

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;

    [Fact]
    public async Task SendIsCreatedAtItsSentMessage()
    {
        var kira = await data.Characters.SignedInAsync();

        using var response = await data.SendAsync(kira);

        var sent = await ReadAsync(response);
        Assert.Equal(
            (HttpStatusCode.Created, $"{MailboxPath}/sent/{sent.Property("messageId").GetGuid():D}"),
            (response.StatusCode, response.Headers.Location?.OriginalString));
    }

    [Fact]
    public async Task RepeatedSendReturnsTheFirstResult()
    {
        var kira = await data.Characters.SignedInAsync();
        var first = await data.SentAsync(kira, RequestId);

        Assert.Equal(first, await data.SentAsync(kira, RequestId));
    }

    [Fact]
    public async Task ReusedRequestIdWithAnotherTitleIsRefused()
    {
        var kira = await data.Characters.SignedInAsync();
        await data.SentAsync(kira, RequestId);

        using var response = await data.SendAsync(kira, RequestId, title: "Another run");

        Assert.Equal(new ErrorSnapshot(HttpStatusCode.Conflict, "errors.requestIdInUse"), await ErrorAsync(response));
    }

    [Fact]
    public async Task ClosingASentRequestGivesItsMessage()
    {
        var kira = await data.Characters.SignedInAsync();
        var sent = await data.SentAsync(kira, RequestId);

        using var response = await data.CloseAsync(kira, RequestId);

        var closed = await ReadAsync(response);
        Assert.Equal(
            (true, (Guid?)sent.MessageId),
            (closed.Property("succeeded").GetBoolean(), (Guid?)closed.Property("messageId").GetGuid()));
    }

    [Fact]
    public async Task ClosingAnUnsentRequestSaysItNeverSucceeded()
    {
        var kira = await data.Characters.SignedInAsync();

        using var response = await data.CloseAsync(kira, RequestId);

        Assert.False((await ReadAsync(response)).Property("succeeded").GetBoolean());
    }

    [Fact]
    public async Task SendArrivingAfterItsIdWasClosedIsRefused()
    {
        var kira = await data.Characters.SignedInAsync();
        using (await data.CloseAsync(kira, RequestId))
        {
        }

        using var response = await data.SendAsync(kira, RequestId);

        Assert.Equal(new ErrorSnapshot(HttpStatusCode.Conflict, "errors.requestCancelled"), await ErrorAsync(response));
    }

    [Fact]
    public async Task BodyWithAPictureIsRefused()
    {
        var kira = await data.Characters.SignedInAsync();

        using var response = await data.SendAsync(kira,
            body: "![Dock map](media:5b7e3c1a-9d2f-4e8b-a6c0-1f3d5e7a9b2c)");

        Assert.Equal(new ErrorSnapshot(HttpStatusCode.BadRequest, "errors.playerMediaNotAllowed"), await ErrorAsync(response));
    }

    [Theory]
    [InlineData("sent")]
    [InlineData("closed-requests")]
    public async Task EveryRequestIsRefusedWithoutAnInbox(string path)
    {
        var kira = await data.Characters.SignedInAsync(inbox: null);

        using var response = await PostAsync(kira, path);

        Assert.Equal(new ErrorSnapshot(HttpStatusCode.Conflict, "errors.noSenderInbox"), await ErrorAsync(response));
    }

    [Theory]
    [InlineData("sent")]
    [InlineData("closed-requests")]
    public async Task EveryRequestIsRefusedOnceTheInboxIsClosedDuringTheSession(string path)
    {
        var kira = await data.Characters.SignedInAsync();
        await data.Characters.ChangeInboxAsync(kira, "kira", isOpen: false);

        using var response = await PostAsync(kira, path);

        Assert.Equal(new ErrorSnapshot(HttpStatusCode.Conflict, "errors.noSenderInbox"), await ErrorAsync(response));
    }

    [Fact]
    public async Task SendWithoutASessionIsRefused()
    {
        var kira = await data.Characters.SignedInAsync();

        using var response = await data.SendAsync(kira with { Cookies = kira.Cookies.Split(';')[0] });

        Assert.Equal(new ErrorSnapshot(HttpStatusCode.Unauthorized, "errors.characterSessionEnded"), await ErrorAsync(response));
    }

    private Task<HttpResponseMessage> PostAsync(Contacts.SignedInCharacter character, string path) =>
        path == "sent" ? data.SendAsync(character, RequestId) : data.CloseAsync(character, RequestId);
}
