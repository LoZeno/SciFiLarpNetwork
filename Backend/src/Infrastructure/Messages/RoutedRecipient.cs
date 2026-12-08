using SciFiLarpNetwork.Backend.Domain.Messages;

namespace SciFiLarpNetwork.Backend.Infrastructure.Messages;

internal sealed record RoutedRecipient(MessageRecipient Recipient, RecipientDelivery Delivery);
