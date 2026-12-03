using SciFiLarpNetwork.Backend.Domain.Texts;

namespace SciFiLarpNetwork.Backend.Domain.Datapads;

/// <summary>
/// Rules for a datapad's hacking difficulty and its files' bodies. The name follows the catalog name rules, the
/// description the item text rules, and folder names and file titles the <see cref="ContentTrees.ContentTree"/> rules.
/// </summary>
public static class DatapadTexts
{
    public const int MaximumBodyLength = 20000;
    public const int MaximumMediaPerFile = 10;

    /// <summary>A whole number of 0 or more, with no maximum; 0 means the datapad is not protected.</summary>
    public static bool IsValidHackingDifficulty(int difficulty) => difficulty >= 0;

    /// <summary>
    /// A body is Markdown stored exactly as typed: up to 20,000 characters, not only whitespace, and without U+0000,
    /// which PostgreSQL <c>jsonb</c> cannot store.
    /// </summary>
    public static bool IsValidBody(string? body) =>
        !string.IsNullOrWhiteSpace(body) && body.Length <= MaximumBodyLength && FreeText.IsStorable(body);
}
