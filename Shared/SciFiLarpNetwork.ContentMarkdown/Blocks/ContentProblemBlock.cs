namespace SciFiLarpNetwork.Common.ContentMarkdown.Blocks;

/// <summary>An image the body cannot show.</summary>
public sealed record ContentProblemBlock(ContentBlockProblem Problem, int Indent) : ContentBlock(Indent);
