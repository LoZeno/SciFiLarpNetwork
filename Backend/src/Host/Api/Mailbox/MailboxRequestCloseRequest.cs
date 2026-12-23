using System.Text.Json.Serialization;

namespace SciFiLarpNetwork.Backend.Api.Mailbox;

/// <param name="RequestId">The client request id of the send whose answer never arrived.</param>
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record MailboxRequestCloseRequest([property: JsonRequired] Guid RequestId);
