using System.Text.Json.Serialization;
using SciFiLarpNetwork.Backend.Application.Messages;

namespace SciFiLarpNetwork.Backend.Api.Mailbox;

/// <param name="LinkVersion">The contact's link version the draft showed.</param>
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record PickedContactRequest([property: JsonRequired] Guid ContactId, [property: JsonRequired] long LinkVersion)
{
    public PickedContact ToContact() => new(ContactId, LinkVersion);
}
