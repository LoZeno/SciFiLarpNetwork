using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;
using SciFiLarpNetwork.Backend.Application.Players;

namespace SciFiLarpNetwork.Backend.Api.Players;

/// <summary>The wanted state of the character's inbox in one of its networks.</summary>
/// <param name="Name">The inbox name; it renames an existing inbox.</param>
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record InboxRequest(
    [property: JsonRequired] Guid NetworkId,
    [property: JsonRequired] bool IsOpen,
    [Required] string Name)
{
    public InboxInput ToInput() => new(NetworkId, IsOpen, Name);
}
