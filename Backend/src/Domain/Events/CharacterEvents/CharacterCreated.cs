using SciFiLarpNetwork.Backend.Domain.Characters;

namespace SciFiLarpNetwork.Backend.Domain.Events.CharacterEvents;

/// <summary>A new character is Active.</summary>
/// <param name="NetworkIds">The non-default networks; the default network is never stored on a character.</param>
public sealed record CharacterCreated(
    Guid CharacterId,
    int Number,
    Guid PlayerId,
    string Name,
    string NormalizedName,
    string? Title,
    string? Species,
    string? Gender,
    string? Type,
    int ExperiencePoints,
    CharacterKind Kind,
    IReadOnlyList<Guid> NetworkIds,
    bool DefaultNetworkRemoved,
    string QrIdentifier,
    IReadOnlyList<CharacterStatValue> StatValues,
    DateTimeOffset OccurredAtUtc);
