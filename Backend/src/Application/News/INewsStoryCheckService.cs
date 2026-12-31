namespace SciFiLarpNetwork.Backend.Application.News;

/// <summary>Checks whether a story is fake, for a character with Access Cybersecurity (SPEC-71).</summary>
public interface INewsStoryCheckService
{
    /// <summary>
    /// Checks the story and flags it for every reader when the character can prove that it was planted. Every check goes to
    /// the Hacking log.
    /// </summary>
    /// <param name="deviceId">The device the character is signed in on.</param>
    Task<NewsStoryCheckOutcome> CheckAsync(NewsReader reader, Guid deviceId, Guid storyId,
        CancellationToken cancellationToken = default);
}
