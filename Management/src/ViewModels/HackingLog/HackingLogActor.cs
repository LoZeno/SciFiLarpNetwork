namespace SciFiLarpNetwork.Management.ViewModels.HackingLog;

/// <summary>Whose entries are listed: one character's, or every game master's.</summary>
/// <param name="CharacterId">The character; <see langword="null"/> for the game masters.</param>
public sealed record HackingLogActor(Guid? CharacterId);
