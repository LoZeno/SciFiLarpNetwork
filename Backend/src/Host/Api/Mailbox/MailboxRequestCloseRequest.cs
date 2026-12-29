using System.Text.Json.Serialization;

namespace SciFiLarpNetwork.Backend.Api.Mailbox;

/// <param name="RequestId">The client request id whose answer never arrived.</param>
/// <param name="Action">What that request was for: <c>send</c>, <c>hide</c> or <c>encryptInbox</c>.</param>
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record MailboxRequestCloseRequest(
    [property: JsonRequired] Guid RequestId,
    [property: JsonRequired] MailboxAction Action);
