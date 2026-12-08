using SciFiLarpNetwork.Backend.Domain.Characters;

namespace SciFiLarpNetwork.Backend.Domain.Events.CharacterEvents;

public sealed record CharacterKindChanged(Guid CharacterId, CharacterKind Kind, DateTimeOffset OccurredAtUtc);
