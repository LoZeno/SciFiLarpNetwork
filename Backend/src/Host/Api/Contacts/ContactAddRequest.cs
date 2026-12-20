using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;
using SciFiLarpNetwork.Backend.Application.Contacts;

namespace SciFiLarpNetwork.Backend.Api.Contacts;

/// <param name="RequestId">Chosen by the client; sending it again with the same content returns the first result.</param>
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record ContactAddRequest(
    [property: JsonRequired] Guid RequestId,
    [Required(AllowEmptyStrings = true)] string Name,
    [Required(AllowEmptyStrings = true)] string Address,
    string? Notes)
{
    public NewContact ToContact() => new(Name, Address, Notes);
}
