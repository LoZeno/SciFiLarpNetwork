using SciFiLarpNetwork.Backend.Domain.Messages;

namespace SciFiLarpNetwork.Backend.Application.Messages;

public sealed record RecipientCheck(Guid InboxId, RecipientDelivery Delivery);
