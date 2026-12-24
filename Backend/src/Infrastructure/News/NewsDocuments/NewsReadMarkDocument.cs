namespace SciFiLarpNetwork.Backend.Infrastructure.News.NewsDocuments;

/// <summary>The latest version of a story that a character has read.</summary>
/// <param name="Id">Made by <c>NewsFeedRules.ReadMarkId</c>.</param>
public sealed record NewsReadMarkDocument(Guid Id, Guid CharacterId, Guid StoryId, long StoryVersion);
