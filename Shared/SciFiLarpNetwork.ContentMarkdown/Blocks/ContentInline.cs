namespace SciFiLarpNetwork.Common.ContentMarkdown.Blocks;

/// <summary>A run of body text with its emphasis.</summary>
/// <param name="IsLineBreak">Whether the author started a new line here; drawn as a space unless it is a hard break.</param>
public sealed record ContentInline(
    string Text, bool IsBold = false, bool IsItalic = false, bool IsCode = false, bool IsLineBreak = false);
