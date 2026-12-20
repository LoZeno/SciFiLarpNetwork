namespace SciFiLarpNetwork.Backend.Application.Contacts;

/// <param name="NotesText">The notes as plain text, without their formatting; empty when there are none.</param>
public sealed record ContactSummary(Guid ContactId, string Name, string Address, string NotesText, long Version);
