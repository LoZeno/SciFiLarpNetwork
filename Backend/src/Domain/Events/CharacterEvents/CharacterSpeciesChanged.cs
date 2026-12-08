using SciFiLarpNetwork.Backend.Domain.CharacterCategories;

namespace SciFiLarpNetwork.Backend.Domain.Events.CharacterEvents;

/// <param name="Species">The new species with its current baseline talent; <see langword="null"/> is no species.</param>
public sealed record CharacterSpeciesChanged(Guid CharacterId, CharacterCategoryPick? Species, DateTimeOffset OccurredAtUtc);
