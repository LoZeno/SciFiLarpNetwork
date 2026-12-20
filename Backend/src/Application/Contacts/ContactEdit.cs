namespace SciFiLarpNetwork.Backend.Application.Contacts;

/// <param name="ExpectedVersion">The contact's version the edit started from.</param>
/// <param name="Address">The new address, or <see langword="null"/> when the player did not touch it.</param>
/// <param name="Notes">Content Markdown, or blank for none.</param>
public sealed record ContactEdit(long ExpectedVersion, string? Name, string? Address, string? Notes);
