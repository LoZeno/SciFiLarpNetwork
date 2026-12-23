using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;
using SciFiLarpNetwork.Backend.Application.Contacts;

namespace SciFiLarpNetwork.Backend.Api.Contacts;

/// <summary>
/// <b>Add to contacts</b> with the address the player left as filled in. The sender's inbox comes from the message only;
/// a player who edits the address adds the contact by hand instead.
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
