namespace SciFiLarpNetwork.Common.ContentMarkdown.Blocks;

/// <summary>One drawn part of a content body.</summary>
/// <param name="Indent">How many list or quote levels the block sits in.</param>
public abstract record ContentBlock(int Indent);
