namespace SciFiLarpNetwork.Common.ContentMarkdown.Blocks;

/// <summary>A dividing line.</summary>
public sealed record ContentRuleBlock(int Indent) : ContentBlock(Indent);
