using System.Net;
using SciFiLarpNetwork.Backend.Tests.Integration.Api;
using SciFiLarpNetwork.Backend.Tests.Integration.Contacts;
using SciFiLarpNetwork.Backend.Tests.Integration.Messages;

namespace SciFiLarpNetwork.Backend.Tests.Integration.Breaches;

/// <summary>Which pictures and videos the media route of a breach serves (SPEC-68).</summary>
[Collection("Breaches database")]
public sealed class BreachMediaApiTests(AdministratorAuthenticationFactory factory) : IAsyncLifetime
{
    private readonly BreachTestData _data = new(factory);
    private readonly MessageTestData _library = new(factory);

    public async ValueTask InitializeAsync() => await factory.ResetAsync();

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;

    [Fact]
    public async Task PictureOfAnOpenSourceIsServed()
    {
        var hacker = await _data.BreachedAsync();
        var picture = await PlacedPictureAsync(isOpen: true);

        Assert.Equal(HttpStatusCode.OK, await MediaStatusAsync(hacker, picture));
    }

    [Fact]
    public async Task ServedPictureIsKeptNowhere()
    {
        var hacker = await _data.BreachedAsync();
        var picture = await PlacedPictureAsync(isOpen: true);

        using var response = await _data.SendAsync(hacker, HttpMethod.Get, MediaPath(picture));

        Assert.Equal("no-store", response.Headers.CacheControl?.ToString());
    }

    [Fact]
    public async Task PictureOfALockedSourceIsMissing()
    {
        var hacker = await _data.BreachedAsync();
        var picture = await PlacedPictureAsync(isOpen: false);

        Assert.Equal(HttpStatusCode.NotFound, await MediaStatusAsync(hacker, picture));
    }

    [Fact]
    public async Task PictureOnlyInTheLibraryIsMissing()
    {
        var hacker = await _data.BreachedAsync();
        var picture = (await _library.UploadPictureAsync()).MediaId;

        Assert.Equal(HttpStatusCode.NotFound, await MediaStatusAsync(hacker, picture));
    }

    [Fact]
    public async Task NothingIsServedAfterTheBreachEnded()
    {
        var hacker = await _data.BreachedAsync();
        var picture = await PlacedPictureAsync(isOpen: true);
        await _data.LeaveAsync(hacker);

        Assert.Equal(HttpStatusCode.Unauthorized, await MediaStatusAsync(hacker, picture));
    }

    [Fact]
    public async Task NothingIsServedBeforeTheBreachStarted()
    {
        var hacker = await _data.HackingAsync(await _data.Challenges.HackerAsync(), await _data.NetworkAsync());
        var picture = await PlacedPictureAsync(isOpen: true);

        Assert.Equal(HttpStatusCode.Forbidden, await MediaStatusAsync(hacker, picture));
    }

    private async Task<Guid> PlacedPictureAsync(bool isOpen)
    {
        var picture = (await _library.UploadPictureAsync()).MediaId;
        factory.StolenSources.Add(isOpen: isOpen, mediaIds: picture);
        return picture;
    }

    private Task<HttpStatusCode> MediaStatusAsync(SignedInCharacter hacker, Guid mediaId) =>
        _data.StatusAsync(hacker, MediaPath(mediaId));

    private static string MediaPath(Guid mediaId) => $"{BreachTestData.BreachPath}/media/{mediaId:D}/content";
}
