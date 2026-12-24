using System.Net;
using Marten;
using Microsoft.Extensions.DependencyInjection;
using SciFiLarpNetwork.Backend.Domain.Events.DatapadEvents;
using SciFiLarpNetwork.Backend.Tests.Integration.Api;
using SciFiLarpNetwork.Backend.Tests.Integration.Devices;
using static SciFiLarpNetwork.Backend.Tests.Integration.Datapads.DatapadReaderTestData;
using static SciFiLarpNetwork.Backend.Tests.Integration.Devices.DeviceApi;

namespace SciFiLarpNetwork.Backend.Tests.Integration.Datapads;

/// <summary>Opening datapads with a typed access code over HTTP, and the limit on wrong codes (WEBFORM-17).</summary>
[Collection("Datapads database")]
public sealed class DatapadOpeningApiTests(AdministratorAuthenticationFactory factory) : IAsyncLifetime
{
    private readonly DatapadReaderTestData data = new(factory);

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    public async ValueTask InitializeAsync() => await factory.ResetAsync();

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;

    [Fact]
    public async Task HomeOffersTheDatapadsWithoutASkillOrAnInbox()
    {
        var kira = await data.Characters.SignedInAsync(inbox: null);

        var session = await ReadAsync(await data.Characters.SendAsync(kira, HttpMethod.Get,
            "/local/api/v1/device/character-session"));

        Assert.Equal(ReaderPath, session.LinkHref("urn:scifilarnetwork:rels:datapad-reader"));
    }

    [Fact]
    public async Task ReaderOffersOpeningADatapad()
    {
        var kira = await data.Characters.SignedInAsync();

        var reader = await ReadAsync(await data.Characters.SendAsync(kira, HttpMethod.Get, ReaderPath));

        Assert.Equal(["open-datapad"], reader.ActionNames());
    }

    [Theory]
    [InlineData("ABC123")]
    [InlineData(" abc123 ")]
    public async Task AccessCodeOpensItsDatapad(string typed)
    {
        var kira = await data.Characters.SignedInAsync();
        await data.DatapadAsync();

        var opened = await data.OpenedAsync(kira, typed);

        Assert.Equal("Captain's log", opened.Property("name").GetString());
    }

    [Theory]
    [InlineData("NOTHERE")]
    [InlineData("A-1")]
    [InlineData("")]
    [InlineData(null)]
    public async Task UnknownOrMalformedCodeIsNotRecognized(string? typed)
    {
        var kira = await data.Characters.SignedInAsync();
        await data.DatapadAsync();

        using var response = await data.OpenAsync(kira, typed);

        Assert.Equal(new ErrorSnapshot(HttpStatusCode.NotFound, "errors.codeNotRecognized"), await ErrorAsync(response));
    }

    [Fact]
    public async Task ArchivedDatapadStillOpens()
    {
        var kira = await data.Characters.SignedInAsync();
        await data.Datapads.ArchivedAsync(await data.DatapadAsync());

        using var response = await data.OpenAsync(kira);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
    }

    [Fact]
    public async Task OpeningIsRecordedWithTheCharacterTheDatapadAndTheTime()
    {
        var kira = await data.Characters.SignedInAsync();
        var datapad = await data.DatapadAsync();
        var before = factory.Clock.GetUtcNow();

        var openingId = await data.OpeningIdAsync(kira);

        await using var session = factory.Services.GetRequiredService<IDocumentStore>().QuerySession();
        var opened = Assert.IsType<DatapadOpened>(
            Assert.Single(await session.Events.FetchStreamAsync(openingId, token: Token)).Data);
        Assert.Equal((kira.Summary.CharacterId, datapad.DatapadId, Code, true),
            (opened.CharacterId, opened.DatapadId, opened.AccessCode, opened.OccurredAtUtc >= before));
    }

    [Fact]
    public async Task RightCodeIsRefusedAfterTenWrongOnes()
    {
        var kira = await data.Characters.SignedInAsync();
        await data.DatapadAsync();
        await data.TypeWrongCodesAsync(kira, 10);

        using var response = await data.OpenAsync(kira);

        Assert.Equal(new ErrorSnapshot(HttpStatusCode.TooManyRequests, "errors.tooManyAccessCodeAttempts"),
            await ErrorAsync(response));
    }

    [Fact]
    public async Task RightCodeWorksAgainOnceTheMinuteHasPassed()
    {
        var kira = await data.Characters.SignedInAsync();
        await data.DatapadAsync();
        await data.TypeWrongCodesAsync(kira, 10);
        factory.Clock.Advance(TimeSpan.FromMinutes(1));

        using var response = await data.OpenAsync(kira);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
    }

    [Fact]
    public async Task RefusedCodesDoNotMakeTheWaitLonger()
    {
        var kira = await data.Characters.SignedInAsync();
        await data.DatapadAsync();
        await data.TypeWrongCodesAsync(kira, 10);
        factory.Clock.Advance(TimeSpan.FromSeconds(40));
        for (var index = 0; index < 10; index++)
        {
            using var refused = await data.OpenAsync(kira, "NOTHERE");
        }

        factory.Clock.Advance(TimeSpan.FromSeconds(20));

        using var response = await data.OpenAsync(kira);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
    }

    [Fact]
    public async Task RefusedCodeSaysHowLongIsLeftToWait()
    {
        var kira = await data.Characters.SignedInAsync();
        await data.TypeWrongCodesAsync(kira, 10);
        factory.Clock.Advance(TimeSpan.FromSeconds(40));

        using var response = await data.OpenAsync(kira);

        Assert.InRange(response.Headers.RetryAfter?.Delta ?? TimeSpan.Zero, TimeSpan.FromSeconds(1), TimeSpan.FromSeconds(20));
    }

    [Fact]
    public async Task RefusedCodesWriteOneWarningPerMinuteWithoutTheCode()
    {
        var kira = await data.Characters.SignedInAsync();
        await data.TypeWrongCodesAsync(kira, 10);
        for (var index = 0; index < 3; index++)
        {
            using var refused = await data.OpenAsync(kira, "GUESSED");
        }

        Assert.Equal(
            [$"Too many datapad access code attempts from character \"Kira\" ({kira.Summary.CharacterId}) at {factory.ClientAddress} on {ReaderPath}/openings; refusing them for up to 60 seconds."],
            factory.LogMessages.Messages.Where(message =>
                message.StartsWith("Too many", StringComparison.Ordinal) || message.Contains("GUESSED", StringComparison.Ordinal)));
    }

    [Fact]
    public async Task EachRefusedCharacterHasItsOwnWarning()
    {
        var kira = await data.Characters.SignedInAsync();
        var vex = await data.Characters.SignedInAsync("Vex", "vex");
        foreach (var character in new[] { kira, vex })
        {
            await data.TypeWrongCodesAsync(character, 10);
            using var refused = await data.OpenAsync(character, "NOTHERE");
        }

        Assert.Equal(2, factory.LogMessages.Messages.Count(message =>
            message.StartsWith("Too many datapad access code attempts", StringComparison.Ordinal)));
    }

    [Fact]
    public async Task AnotherCharacterIsNotHeldBackByWrongCodes()
    {
        var kira = await data.Characters.SignedInAsync();
        var vex = await data.Characters.SignedInAsync("Vex", "vex");
        await data.DatapadAsync();
        await data.TypeWrongCodesAsync(kira, 10);

        using var response = await data.OpenAsync(vex);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
    }

    [Fact]
    public async Task KnownCodesAreNeverLimited()
    {
        var kira = await data.Characters.SignedInAsync();
        await data.DatapadAsync();
        await data.TypeWrongCodesAsync(kira, 9);
        for (var index = 0; index < 11; index++)
        {
            await data.OpenedAsync(kira);
        }

        using var response = await data.OpenAsync(kira);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
    }

    [Fact]
    public async Task WrongCodesSentTogetherGetOnlyTenAnswers()
    {
        var kira = await data.Characters.SignedInAsync();

        var responses = await Task.WhenAll(
            Enumerable.Range(0, 20).Select(index => data.OpenAsync(kira, $"WRONG{index}")));

        Assert.Equal(10, responses.Count(response => response.StatusCode == HttpStatusCode.NotFound));
    }

    [Theory]
    [InlineData("GET", "")]
    [InlineData("POST", "/openings")]
    [InlineData("GET", "/openings/00000000-0000-0000-0000-000000000000")]
    public async Task EveryRequestNeedsACharacterSession(string method, string path)
    {
        var kira = await data.Characters.SignedInAsync();

        using var response = await data.Characters.SendAsync(kira with { Cookies = kira.Cookies.Split(';')[0] },
            HttpMethod.Parse(method), ReaderPath + path, method == "POST" ? new { accessCode = Code } : null);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }
}
