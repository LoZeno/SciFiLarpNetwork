using SciFiLarpNetwork.Backend.Domain.Identifiers;

namespace SciFiLarpNetwork.Backend.Domain.News;

/// <summary>Rules for flagging the stories that hackers planted (SPEC-71).</summary>
public static class FakeNewsRules
{
    private static readonly Guid ChecksNamespace = new("6f0f6a0c-9f0e-4b54-8f43-0d9d5b7a1c2e");

    /// <summary>The stream of one character's checks of one story.</summary>
    public static Guid ChecksId(Guid characterId, Guid storyId) =>
        NameBasedIds.Create(ChecksNamespace, $"{characterId:D}/{storyId:D}");

    /// <param name="plantedAtLevel">The hacker's hacking level when the story was planted; <see langword="null"/> for a
    /// story that was not planted.</param>
    public static bool IsProvenFake(int? plantedAtLevel, int cybersecurityLevel) => cybersecurityLevel >= plantedAtLevel;
}
