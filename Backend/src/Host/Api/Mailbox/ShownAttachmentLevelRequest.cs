using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;
using SciFiLarpNetwork.Backend.Application.Messages;

namespace SciFiLarpNetwork.Backend.Api.Mailbox;

/// <param name="Level">The effective level of the attached file the draft showed; it is only compared.</param>
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record ShownAttachmentLevelRequest(
    [property: JsonRequired] Guid FileId,
    [Range(0, int.MaxValue)][property: JsonRequired] int Level)
{
    public ShownAttachmentLevel ToShownLevel() => new(FileId, Level);
}
