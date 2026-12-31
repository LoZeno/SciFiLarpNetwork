using SciFiLarpNetwork.Common.ContentMarkdown.Blocks;

namespace SciFiLarpNetwork.Backend.Application.Breaches;

/// <param name="Body">The Markdown body, which only a hacker who may change the story gets to see.</param>
public sealed record BreachStoryDetails(BreachStory Story, string Body, IReadOnlyList<ContentBlock> BodyBlocks);
