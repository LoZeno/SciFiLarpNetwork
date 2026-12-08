namespace SciFiLarpNetwork.Management.Api.Messages;

/// <summary>Whether a message sent now would reach each chosen inbox.</summary>
internal sealed record DeliveryReportProperties(IReadOnlyList<RecipientCheckProperties> Recipients);
