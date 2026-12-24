using System.Text.Json.Serialization;

namespace SciFiLarpNetwork.Backend.Api.Mailbox;

/// <param name="RequestId">Chosen by the client; sending it again returns the first result.</param>
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record MailboxHideRequest([property: JsonRequired] Guid RequestId);
