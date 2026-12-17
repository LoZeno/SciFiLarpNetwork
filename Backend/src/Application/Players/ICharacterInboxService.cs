namespace SciFiLarpNetwork.Backend.Application.Players;

/// <summary>Reads a character's inboxes (SPEC-48).</summary>
public interface ICharacterInboxService
{
    /// <returns>The name of the character's open inbox in the network, or <see langword="null"/> without one.</returns>
    Task<string?> FindOpenInboxNameAsync(
        Guid characterId,
        Guid networkId,
        CancellationToken cancellationToken = default);
}
