using SciFiLarpNetwork.Backend.Api.CharacterFeatures;
using SciFiLarpNetwork.Backend.Domain.Skills;

namespace SciFiLarpNetwork.Backend.Tests.Integration.NetworkSignIn;

/// <summary>Made-up features, so the character home's rules are tested apart from the real features.</summary>
internal static class SampleCharacterFeatures
{
    /// <summary>A flag that game masters can waive with an Open to everyone switch (SPEC-55).</summary>
    public const GameFlag RequiredFlag = GameFlag.AccessTechnicalWorkbench;

    public static CharacterFeature OpenToEveryone { get; } =
        new("urn:scifilarnetwork:rels:sample-open", "/api/v1/contract-test/character-action", "networkSignIn.signIn");

    public static CharacterFeature NeedsASkill { get; } =
        new("urn:scifilarnetwork:rels:sample-skilled", "/api/v1/contract-test/character-action/skilled",
            "networkSignIn.accessCode", [RequiredFlag]);
}
