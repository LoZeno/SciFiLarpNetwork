using SciFiLarpNetwork.Backend.Domain.Skills;

namespace SciFiLarpNetwork.Backend.Api.CharacterFeatures;

/// <summary>What decides which features a character may open now.</summary>
/// <param name="GameFlags">The game flags that have an effect for the character.</param>
/// <param name="HasProductToCollect">Whether a workbench product waits for the character (WEBFORM-23).</param>
public sealed record CharacterAccess(IReadOnlySet<GameFlag> GameFlags, bool HasOpenInbox, bool HasProductToCollect);
