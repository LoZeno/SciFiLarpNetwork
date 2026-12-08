namespace SciFiLarpNetwork.Backend.Application.Messages;

/// <summary>Whether a message sent now would reach each recipient, and why not.</summary>
/// <param name="Recipients">The recipients in the order they were given, each once.</param>
public sealed record DeliveryReport(IReadOnlyList<RecipientCheck> Recipients);
