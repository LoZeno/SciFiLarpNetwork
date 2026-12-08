using SciFiLarpNetwork.Backend.Domain.CharacterCategories;

namespace SciFiLarpNetwork.Backend.Domain.Events.CharacterEvents;

/// <param name="CharacterType">
/// The new character type with its current baseline talent; <see langword="null"/> is no character type.
/// </param>
public sealed record CharacterTypeChanged(Guid CharacterId, CharacterCategoryPick? CharacterType, DateTimeOffset OccurredAtUtc);
