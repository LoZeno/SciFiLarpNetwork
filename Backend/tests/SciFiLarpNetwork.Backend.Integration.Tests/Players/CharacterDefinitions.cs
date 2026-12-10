using SciFiLarpNetwork.Backend.Application.Players;
using SciFiLarpNetwork.Backend.Domain.Characters;

namespace SciFiLarpNetwork.Backend.Tests.Integration.Players;

internal static class CharacterDefinitions
{
    public static CharacterDefinition Named(string name) =>
        new(name, null, null, null, null, 0, CharacterStatus.Active, null, null, true, [], [], [], []);

    /// <summary>The definition that saves the character unchanged.</summary>
    public static CharacterDefinition From(CharacterSummary character) =>
        new(
            character.Name,
            character.Title,
            character.Species?.Name,
            character.Gender,
            character.CharacterType?.Name,
            character.ExperiencePoints,
            character.Status,
            character.DeathDate,
            character.Kind,
            character.HasDefaultNetwork,
            character.NetworkIds,
            character.Inboxes.Select(inbox => new InboxInput(inbox.NetworkId, inbox.IsOpen, inbox.Name)).ToArray(),
            [],
            []);
}
