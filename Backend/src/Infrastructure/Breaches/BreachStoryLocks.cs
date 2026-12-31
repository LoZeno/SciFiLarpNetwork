using SciFiLarpNetwork.Backend.Infrastructure.Breaches.BreachDocuments;
using SciFiLarpNetwork.Backend.Infrastructure.News.NewsDocuments;

namespace SciFiLarpNetwork.Backend.Infrastructure.Breaches;

internal static class BreachStoryLocks
{
    extension(BreachDocument breach)
    {
        /// <summary>Whether a challenge at least as hard as the story is now was won in the breach.</summary>
        public bool CanChange(NewsStoryDocument story) =>
            breach.OpenedStories.Any(opened => opened.StoryId == story.Id && opened.Level >= story.HackingDifficulty);
    }
}
