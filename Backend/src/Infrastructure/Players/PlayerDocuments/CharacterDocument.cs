using SciFiLarpNetwork.Backend.Domain.CharacterCategories;
using SciFiLarpNetwork.Backend.Domain.Characters;
using SciFiLarpNetwork.Backend.Domain.CharacterSkills;
using SciFiLarpNetwork.Backend.Domain.Conditions;

namespace SciFiLarpNetwork.Backend.Infrastructure.Players.PlayerDocuments;

/// <param name="NetworkIds">The stored non-default networks; one of them may since have become the default.</param>
/// <param name="DefaultNetworkRemoved">Whether an administrator removed the default network from this NPC.</param>
/// <param name="Species">The species with the baseline skills stored for the character.</param>
/// <param name="StatValues">Only the stats this character has a value for, keyed by stat identifier.</param>
public sealed record CharacterDocument(
    Guid Id,
    int Number,
    Guid PlayerId,
    string Name,
    string NormalizedName,
    string? Title,
    CharacterCategoryPick? Species,
    string? Gender,
    CharacterCategoryPick? CharacterType,
    int ExperiencePoints,
    CharacterStatus Status,
    DateOnly? DeathDate,
    CharacterKind Kind,
    Guid[] NetworkIds,
    bool DefaultNetworkRemoved,
    string QrIdentifier,
    CharacterStatValue[] StatValues,
    bool IsArchived)
{
    /// <summary>The character stream version, set by Marten for aggregate projection documents.</summary>
    public long Version { get; set; }

    /// <summary>The character's talents, in the order they were picked.</summary>
    public Guid[] TalentIds { get; init; } = [];

    public SkillPurchase[] SkillPurchases { get; init; } = [];

    /// <summary>The character's sign-in credentials, or <see langword="null"/> when it has none.</summary>
    public CharacterCredentials? Credentials { get; init; }

    /// <summary>The character's conditions, in the order they were assigned.</summary>
    public ConditionAssignment[] Conditions { get; init; } = [];
}
