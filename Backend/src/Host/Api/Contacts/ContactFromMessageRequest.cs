using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;
using SciFiLarpNetwork.Backend.Application.Contacts;

namespace SciFiLarpNetwork.Backend.Api.Contacts;

/// <summary>
/// <b>Add to contacts</b>: adds the sender of a received message as a contact linked to the sender's inbox. The inbox
/// and address come from the message only; the address can be changed afterwards in Contacts, which drops the link.
/// </summary>
/// <param name="RequestId">Chosen by the client; sending it again with the same content returns the first result.</param>
/// <param name="MessageId">The received message whose sender is added.</param>
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record ContactFromMessageRequest(
    [property: JsonRequired] Guid RequestId,
    [property: JsonRequired] Guid MessageId,
    [Required(AllowEmptyStrings = true)] string Name,
    string? Notes)
{
    public NewContactFromMessage ToContact() => new(MessageId, Name, Notes);
}
