using System.Text.Json.Serialization;
using SciFiLarpNetwork.Backend.Application.Messages;

namespace SciFiLarpNetwork.Backend.Api.Messages;

/// <param name="SenderInboxId">The inbox the message would be sent from.</param>
/// <param name="RecipientInboxIds">The inboxes it would be sent to; one listed twice is checked once.</param>
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record DeliveryCheckRequest(
    [property: JsonRequired] Guid SenderInboxId,
    [property: JsonRequired] IReadOnlyList<Guid> RecipientInboxIds)
{
    public DeliveryCheck ToCheck() => new(SenderInboxId, RecipientInboxIds);
}
