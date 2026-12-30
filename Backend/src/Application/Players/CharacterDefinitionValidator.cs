using SciFiLarpNetwork.Backend.Domain.Breaches;
using SciFiLarpNetwork.Backend.Domain.Characters;
using SciFiLarpNetwork.Backend.Domain.Inboxes;
using SciFiLarpNetwork.Backend.Domain.Skills;

namespace SciFiLarpNetwork.Backend.Application.Players;

/// <summary>
/// Every method returns <see langword="null"/> when its input is valid; otherwise the outcome of the first failed check.
/// </summary>
public static class CharacterDefinitionValidator
{
    public static RosterOutcome? Validate(CharacterDefinition definition) =>
        !CatalogNames.IsValid(definition.Name) ? RosterOutcome.InvalidName
        : !new[] { definition.Title, definition.Gender }.All(CharacterTexts.IsValidOptional)
            ? RosterOutcome.InvalidCharacterText
        : !new[] { definition.Species, definition.CharacterType }.All(CharacterTexts.IsValidOptional)
            ? RosterOutcome.InvalidCategoryName
        : definition.ExperiencePoints < 0 ? RosterOutcome.InvalidExperiencePoints
        : !Enum.IsDefined(definition.Status) ? RosterOutcome.InvalidCharacterStatus
        : definition is { Status: CharacterStatus.Dead, DeathDate: null } ? RosterOutcome.DeathDateRequired
        : ValidateNetworks(definition);

    /// <summary>Like <see cref="Validate"/>, and a new character must also be Active.</summary>
    public static RosterOutcome? ValidateCreation(CharacterDefinition definition) =>
        Validate(definition)
        ?? (definition.Status != CharacterStatus.Active ? RosterOutcome.InvalidCharacterStatus : null);

    /// <summary>
    /// Checks the stats typed by name. Values for existing stats depend on the stored stat types, so the service
    /// checks those first and calls this afterwards.
    /// </summary>
    public static RosterOutcome? ValidateNewStats(IReadOnlyList<NewCharacterStat> newStats) =>
        newStats.Any(stat => !CatalogNames.IsValid(stat.Name)) ? RosterOutcome.InvalidStatName
        : newStats.Any(stat => !Enum.IsDefined(stat.Type)) ? RosterOutcome.InvalidStatType
        : newStats.Any(stat => !CharacterStatValues.IsValid(stat.Type, stat.Number, stat.Text)) ? RosterOutcome.InvalidStatValue
        : null;

    private static RosterOutcome? ValidateNetworks(CharacterDefinition definition) =>
        definition.Kind is { } kind && !Enum.IsDefined(kind) ? RosterOutcome.InvalidCharacterKind
        : definition is { Kind: CharacterKind.Pc, HasDefaultNetwork: false } ? RosterOutcome.DefaultNetworkRequired
        : definition.NetworkIds.Distinct().Count() != definition.NetworkIds.Count ? RosterOutcome.DuplicateNetwork
        : definition.Inboxes.DistinctBy(inbox => inbox.NetworkId).Count() != definition.Inboxes.Count
            ? RosterOutcome.DuplicateInbox
        : !definition.Inboxes.All(inbox => InboxNames.IsValid(inbox.Name)) ? RosterOutcome.InvalidInboxName
        : definition.Inboxes.Any(inbox => inbox.ProtectionLevel is { } level && !NodeProtection.IsValidLevel(level))
            ? RosterOutcome.InvalidProtectionLevel
        : null;
}
