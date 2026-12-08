namespace SciFiLarpNetwork.Backend.Domain.Characters;

/// <summary>Whether a character is played by a player (PC) or is a non-playing character (NPC).</summary>
/// <remarks>Members are persisted by name, so renaming a member is a breaking change to stored events.</remarks>
public enum CharacterKind
{
    Pc,
    Npc
}
