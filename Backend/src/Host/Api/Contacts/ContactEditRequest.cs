using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;
using SciFiLarpNetwork.Backend.Application.Contacts;

namespace SciFiLarpNetwork.Backend.Api.Contacts;

/// <param name="RequestId">Chosen by the client; sending it again with the same content returns the first result.</param>
/// <param name="Version">The contact version the edit is based on; a stale version is rejected.</param>
/// <param name="Address">Sent only when the player edited the address.</param>
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record ContactEditRequest(
    [property: JsonRequired] Guid RequestId,
    [Range(1, long.MaxValue)][property: JsonRequired] long Version,
    [Required(AllowEmptyStrings = true)] string Name,
    string? Address,
    string? Notes)
{
    public ContactEdit ToEdit() => new(Version, Name, Address, Notes);
}
