namespace SciFiLarpNetwork.Backend.Application.Datapads;

/// <summary>The details of a datapad an administrator types.</summary>
/// <param name="AccessCode">Stored in upper case. When creating, a blank code asks the server for a random one.</param>
public sealed record DatapadDefinition(string? Name, string? Description, string? AccessCode, int HackingDifficulty);
