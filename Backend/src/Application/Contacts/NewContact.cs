namespace SciFiLarpNetwork.Backend.Application.Contacts;

/// <param name="Notes">Content Markdown, or blank for none.</param>
public sealed record NewContact(string? Name, string? Address, string? Notes);
