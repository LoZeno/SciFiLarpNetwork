using SciFiLarpNetwork.Common.ContentMarkdown.Blocks;

namespace SciFiLarpNetwork.Management.ViewModels.ContentBodies.Preview;

/// <summary>An image the story cannot show: from outside the library, or no longer in it.</summary>
/// <param name="Message">What is wrong, in the user's language.</param>
public sealed record ContentPreviewProblem(string Message, int Indent) : ContentBlock(Indent);
