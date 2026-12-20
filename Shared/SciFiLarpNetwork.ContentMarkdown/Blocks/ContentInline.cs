namespace SciFiLarpNetwork.Common.ContentMarkdown.Blocks;

/// <summary>A run of body text with its emphasis.</summary>
public sealed record ContentInline(string Text, bool IsBold = false, bool IsItalic = false, bool IsCode = false);
