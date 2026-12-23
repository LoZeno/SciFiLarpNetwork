namespace SciFiLarpNetwork.Backend.Application.Contacts;

/// <summary>A contact for the sender of a received message, which gives its address and inbox.</summary>
/// <param name="Notes">Content Markdown, or blank for none.</param>
public sealed record NewContactFromMessage(Guid MessageId, string? Name, string? Notes);
