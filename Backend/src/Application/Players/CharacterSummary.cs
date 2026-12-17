using SciFiLarpNetwork.Backend.Application.CharacterCategories;
using SciFiLarpNetwork.Backend.Domain.Characters;

namespace SciFiLarpNetwork.Backend.Application.Players;

/// <param name="HasDefaultNetwork">Whether the character has the default network; only an NPC can be without it.</param>
/// <param name="NetworkIds">The stored non-default networks; one of them may since have become the default.</param>
/// <param name="Inboxes">Every inbox of the character, open or closed.</param>
/// <param name="QrIdentifier">The public, printed QR identifier. It is never an authentication credential.</param>
/// <param name="Stats">Every stat, in name order, with this character's value.</param>
public sealed record CharacterSummary(
    Guid CharacterId,
    int Number,
    Guid PlayerId,
    string PlayerDisplayName,
    string Name,
    string? Title,
    CharacterCategoryReference? Species,
    string? Gender,
    CharacterCategoryReference? CharacterType,
    int ExperiencePoints,
    CharacterStatus Status,
    DateOnly? DeathDate,
    CharacterKind Kind,
    bool HasDefaultNetwork,
    IReadOnlyList<Guid> NetworkIds,
    IReadOnlyList<InboxSummary> Inboxes,
    string QrIdentifier,
    IReadOnlyList<CharacterStatValueSummary> Stats,
    bool IsArchived,
    long Version)
{
    /// <summary>The username of the character's sign-in credentials, or <see langword="null"/> when it has none.</summary>
    public string? SignInUserName { get; init; }
}
