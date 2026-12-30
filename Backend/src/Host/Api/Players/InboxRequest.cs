using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;
using SciFiLarpNetwork.Backend.Application.Players;

namespace SciFiLarpNetwork.Backend.Api.Players;

/// <summary>The wanted state of the character's inbox in one of its networks.</summary>
/// <param name="Name">The inbox name; it renames an existing inbox.</param>
/// <param name="ProtectionLevel">The level of the whole inbox, 0 or more; left out, it stays as it is.</param>
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record InboxRequest(
    [property: JsonRequired] Guid NetworkId,
    [property: JsonRequired] bool IsOpen,
    [Required] string Name,
    int? ProtectionLevel = null)
{
    public InboxInput ToInput() => new(NetworkId, IsOpen, Name, ProtectionLevel);
}
