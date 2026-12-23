using System.Net;
using SciFiLarpNetwork.Backend.Tests.Integration.Api;
using SciFiLarpNetwork.Backend.Tests.Integration.Contacts;
using static SciFiLarpNetwork.Backend.Tests.Integration.Devices.DeviceApi;

namespace SciFiLarpNetwork.Backend.Tests.Integration.Mailbox;

/// <summary>Characters signed in to the default network, and the mailbox requests they send.</summary>
internal sealed class MailboxTestData(AdministratorAuthenticationFactory factory)
{
    public const string MailboxPath = "/local/api/v1/device/mailbox";

    public ContactsTestData Characters { get; } = new(factory);

    public Task<HttpResponseMessage> SendAsync(SignedInCharacter sender, Guid? requestId = null, string title = "Supply run",
        string body = "Meet at the dock.", params string[] addresses) =>
        Characters.SendAsync(sender, HttpMethod.Post, $"{MailboxPath}/sent", new
        {
            requestId = requestId ?? Guid.NewGuid(),
            addresses = addresses.Length == 0 ? ["#kira@public"] : addresses,
            title,
            body
        });

    public Task<HttpResponseMessage> CloseAsync(SignedInCharacter sender, Guid requestId) =>
        Characters.SendAsync(sender, HttpMethod.Post, $"{MailboxPath}/closed-requests", new { requestId });

    /// <summary>Sends a message and checks that it worked.</summary>
    public async Task<SentSnapshot> SentAsync(SignedInCharacter sender, Guid? requestId = null, params string[] addresses)
    {
        using var response = await SendAsync(sender, requestId, addresses: addresses);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var document = await ReadAsync(response);
        return new SentSnapshot(document.Property("messageId").GetGuid(), document.Property("sentAtUtc").GetDateTimeOffset());
    }
}

internal sealed record SentSnapshot(Guid MessageId, DateTimeOffset SentAtUtc);
