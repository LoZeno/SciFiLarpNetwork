using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.AspNetCore.Mvc;
using SciFiLarpNetwork.Backend.Api.Devices;
using SciFiLarpNetwork.Backend.Api.NetworkSignIn;
using SciFiLarpNetwork.Backend.Api.News;
using SciFiLarpNetwork.Backend.Application.NetworkSignIn;
using SciFiLarpNetwork.Backend.Application.News;
using SciFiLarpNetwork.Backend.Localization.Text;
using SciFiLarpNetwork.Common.Siren;

namespace SciFiLarpNetwork.Backend.Api.NewsFeeds;

/// <summary>
/// The news of the signed-in network, for its signed-in characters (WEBFORM-36). The character, the network and the time
/// are the server's own; a story that is not active now on that network answers as one that does not exist.
/// </summary>
[ApiController]
[Route("api/v1/device/news")]
[Produces(SirenMediaTypes.Json)]
[AllowAnonymous]
[RequireCharacterSession]
public sealed class NewsFeedController(INewsFeedService news, IApplicationText text) : ControllerBase
{
    private NewsFeedResources Resources => new(text, Request.PathBase);

    private NewsReader Reader
    {
        get
        {
            var current = HttpContext.Features.GetRequiredFeature<CurrentCharacterSession>();
            return new NewsReader(current.Session.CharacterId, current.Network.NetworkId);
        }
    }

    [HttpGet]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public async Task<ActionResult<SirenEntity<NewsFeedProperties>>> GetFeed(CancellationToken cancellationToken) =>
        Ok(Resources.Feed(await news.GetFeedAsync(Reader, cancellationToken)));

    [HttpGet("{storyId:guid}")]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public async Task<ActionResult<SirenEntity<NewsFeedStoryProperties>>> GetStory(
        Guid storyId,
        CancellationToken cancellationToken) =>
        await news.GetStoryAsync(Reader, storyId, cancellationToken) is { } story
            ? Ok(Resources.Story(story))
            : NotActive();

    /// <summary>Marks the version the character was shown read; marking it again changes nothing.</summary>
    [HttpPost("{storyId:guid}/read")]
    public async Task<ActionResult<SirenEntity<NewsFeedProperties>>> MarkRead(
        Guid storyId,
        [FromBody] NewsStoryReadRequest request,
        CancellationToken cancellationToken) =>
        await news.MarkReadAsync(Reader, storyId, request.Version, cancellationToken) is { } feed
            ? Ok(Resources.Feed(feed))
            : NotActive();

    private ObjectResult NotActive() =>
        DeviceErrorResults.Create(HttpContext, NewsErrors.ToApiException(NewsOutcome.NotFound));
}
