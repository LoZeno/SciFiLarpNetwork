using System.Net;
using Marten;
using Microsoft.Extensions.DependencyInjection;
using SciFiLarpNetwork.Backend.Application.GameSettings;
using SciFiLarpNetwork.Backend.Domain.Events.CardIdentificationEvents;
using SciFiLarpNetwork.Backend.Domain.GameSettings;
using SciFiLarpNetwork.Backend.Infrastructure.CardIdentifications.CardIdentificationDocuments;
using SciFiLarpNetwork.Backend.Tests.Integration.Api;
using SciFiLarpNetwork.Backend.Tests.Integration.Contacts;
using SciFiLarpNetwork.Backend.Tests.Integration.Datapads;
using SciFiLarpNetwork.Backend.Tests.Integration.Devices;
using SciFiLarpNetwork.Backend.Tests.Integration.Items;
using SciFiLarpNetwork.Backend.Tests.Integration.NetworkSignIn;
using static SciFiLarpNetwork.Backend.Tests.Integration.Devices.DeviceApi;

namespace SciFiLarpNetwork.Backend.Tests.Integration.Copies;

/// <summary>The rules of identifying a card and of the player route for its picture, run once for each kind of card.</summary>
/// <param name="kind">The kind of card in addresses and link relations, for example <c>item</c>.</param>
/// <param name="wrongKindCode">The error code for a known card of another kind.</param>
public abstract class CardIdentificationApiTestsBase(
    AdministratorAuthenticationFactory factory,
    string kind,
    string wrongKindCode) : IAsyncLifetime
{
    private static readonly TimeSpan DefaultWait = TimeSpan.FromSeconds(5);

    private protected static readonly ErrorSnapshot Stopped = new(HttpStatusCode.Gone, "errors.identificationStopped");

    private static readonly ErrorSnapshot TooMany = new(HttpStatusCode.TooManyRequests, "errors.tooManyIdentifications");

    private static readonly Guid RequestId = new("5f0d7a11-93c4-4c6e-9b1e-0f2f6f2f7a63");

    private static readonly ErrorSnapshot NotRecognized = new(HttpStatusCode.NotFound, "errors.codeNotRecognized");

    private protected string IdentificationPath => $"/local/api/v1/device/{kind}-identification";

    private protected string IdentificationRelation => $"urn:scifilarnetwork:rels:{kind}-identification";

    private protected ErrorSnapshot WrongKind => new(HttpStatusCode.Conflict, wrongKindCode);

    private protected ContactsTestData Characters { get; } = new(factory);

    private string PlayerImagesPath => $"/local/api/v1/device/{kind}-images";

    private string ImageRelation => $"urn:scifilarnetwork:rels:{kind}-image";

    public async ValueTask InitializeAsync() => await factory.ResetAsync();

    public ValueTask DisposeAsync()
    {
        GC.SuppressFinalize(this);
        return ValueTask.CompletedTask;
    }

    /// <summary>A signed-in character who may identify the cards of this kind.</summary>
    private protected abstract Task<SignedInCharacter> IdentifierAsync();

    /// <summary>Prints the only card of something new.</summary>
    private protected abstract Task<IdentifiableCard> CardAsync();

    /// <summary>Prints the only card of something new that has a picture.</summary>
    private protected abstract Task<(IdentifiableCard Card, Guid ImageId)> CardWithPictureAsync(byte[] picture);

    private protected abstract Task DeactivateAsync(IdentifiableCard card);

    /// <summary>The default wait times, with this wait for the cards of this kind.</summary>
    private protected abstract WaitTimes WithWait(int seconds);

    [Fact]
    public async Task RunningIdentificationTellsOnlyHowLongItStillTakes()
    {
        var kira = await IdentifierAsync();
        var card = await CardAsync();

        using var response = await IdentifyAsync(kira, card.QrCode);

        var body = await ReadAsync(response);
        Assert.Equal(
            ("identificationId, secondsLeft, startedAtUtc", 5, 0, "stop-identification"),
            (string.Join(", ", body.Root.GetProperty("properties").EnumerateObject().Select(property => property.Name).Order()),
                body.Property("secondsLeft").GetInt32(), body.Entities().Length, Assert.Single(body.ActionNames())));
    }

    [Fact]
    public async Task AskingTooEarlyReturnsTheSecondsLeftAndNothingOfTheCard()
    {
        var kira = await IdentifierAsync();
        var identificationId = await StartedAsync(kira, (await CardAsync()).QrCode);
        factory.Clock.Advance(TimeSpan.FromSeconds(2));

        using var response = await AskAsync(kira, identificationId);

        var body = await ReadAsync(response);
        Assert.InRange(body.Property("secondsLeft").GetInt32(), 1, 3);
        Assert.Empty(body.Entities());
    }

    [Fact]
    public async Task AskingTooEarlyDoesNotMakeTheWaitLonger()
    {
        var kira = await IdentifierAsync();
        var identificationId = await StartedAsync(kira, (await CardAsync()).QrCode);
        factory.Clock.Advance(TimeSpan.FromSeconds(3));
        using var early = await AskAsync(kira, identificationId);
        factory.Clock.Advance(TimeSpan.FromSeconds(2));

        Assert.False((await AskedCardAsync(kira, identificationId)).Property("isUsedUp").GetBoolean());
    }

    [Fact]
    public async Task ChangedWaitTimeLeavesARunningIdentificationAlone()
    {
        var kira = await IdentifierAsync();
        var identificationId = await StartedAsync(kira, (await CardAsync()).QrCode);
        await SaveWaitAsync(600);
        PassTheWait();

        Assert.False((await AskedCardAsync(kira, identificationId)).Property("isUsedUp").GetBoolean());
    }

    [Fact]
    public async Task ChangedWaitTimeAppliesToTheNextIdentification()
    {
        var kira = await IdentifierAsync();
        await SaveWaitAsync(600);

        using var response = await IdentifyAsync(kira, (await CardAsync()).QrCode);

        Assert.Equal(600, (await ReadAsync(response)).Property("secondsLeft").GetInt32());
    }

    [Fact]
    public async Task WaitOfZeroShowsTheCardAtOnce()
    {
        var kira = await IdentifierAsync();
        await SaveWaitAsync(0);

        using var response = await IdentifyAsync(kira, (await CardAsync()).QrCode);

        var body = await ReadAsync(response);
        Assert.Equal((HttpStatusCode.Created, 1, 0), (response.StatusCode, body.Entities().Length, body.ActionNames().Length));
    }

    [Fact]
    public async Task DeactivatingTheCardDuringTheWaitLeavesTheResultUnchanged()
    {
        var kira = await IdentifierAsync();
        var card = await CardAsync();
        var identificationId = await StartedAsync(kira, card.QrCode);
        await DeactivateAsync(card);
        PassTheWait();

        Assert.False((await AskedCardAsync(kira, identificationId)).Property("isUsedUp").GetBoolean());
    }

    [Fact]
    public async Task NewIdentificationStopsTheRunningOne()
    {
        var kira = await IdentifierAsync();
        var card = await CardAsync();
        var first = await StartedAsync(kira, card.QrCode);
        await StartedAsync(kira, card.QrCode);

        using var response = await AskAsync(kira, first);

        Assert.Equal(Stopped, await ErrorAsync(response));
    }

    [Fact]
    public async Task UnknownCodeLeavesTheRunningIdentificationAlone()
    {
        var kira = await IdentifierAsync();
        var running = await StartedAsync(kira, (await CardAsync()).QrCode);
        using var refused = await IdentifyAsync(kira, "ZZZZ-ZZZZ-ZZZZ");

        using var response = await AskAsync(kira, running);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task CardOfAnotherKindLeavesTheRunningIdentificationAlone()
    {
        var kira = await IdentifierAsync();
        var running = await StartedAsync(kira, (await CardAsync()).QrCode);
        using var refused = await IdentifyAsync(kira, kira.Summary.QrIdentifier);

        using var response = await AskAsync(kira, running);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task IdentificationOnASecondDeviceStopsTheFirst()
    {
        var kira = await IdentifierAsync();
        var card = await CardAsync();
        var first = await StartedAsync(kira, card.QrCode);
        await StartedAsync(await Characters.SignedInAgainAsync(kira), card.QrCode);

        using var response = await AskAsync(kira, first);

        Assert.Equal(Stopped, await ErrorAsync(response));
    }

    [Fact]
    public async Task AnotherSessionOfTheCharacterCannotReadTheIdentification()
    {
        var kira = await IdentifierAsync();
        var identificationId = await StartedAsync(kira, (await CardAsync()).QrCode);
        PassTheWait();

        using var response = await AskAsync(await Characters.SignedInAgainAsync(kira), identificationId);

        Assert.Equal(Stopped, await ErrorAsync(response));
    }

    [Fact]
    public async Task AnotherSessionOfTheCharacterCannotStopTheIdentification()
    {
        var kira = await IdentifierAsync();
        var identificationId = await StartedAsync(kira, (await CardAsync()).QrCode);
        using var stop = await StopAsync(await Characters.SignedInAgainAsync(kira), identificationId);

        using var response = await AskAsync(kira, identificationId);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task IdentificationCannotBeReadOnTheScreenOfTheOtherKind()
    {
        var kira = await IdentifierOfBothKindsAsync();
        var identificationId = await StartedAsync(kira, (await CardAsync()).QrCode);
        PassTheWait();

        using var response = await Characters.SendAsync(kira, HttpMethod.Get, OtherKindHref(identificationId));

        Assert.Equal(Stopped, await ErrorAsync(response));
    }

    [Fact]
    public async Task IdentificationCannotBeStoppedOnTheScreenOfTheOtherKind()
    {
        var kira = await IdentifierOfBothKindsAsync();
        var identificationId = await StartedAsync(kira, (await CardAsync()).QrCode);
        using var stop = await Characters.SendAsync(kira, HttpMethod.Delete, OtherKindHref(identificationId));

        using var response = await AskAsync(kira, identificationId);

        Assert.Equal((HttpStatusCode.NoContent, HttpStatusCode.OK), (stop.StatusCode, response.StatusCode));
    }

    [Fact]
    public async Task OfTwoOverlappingStartsTheSecondReplacesTheFirst()
    {
        var kira = await IdentifierAsync();
        var card = await CardAsync();
        Guid meanwhile = default;
        factory.NextCommit.ArmBeforeSaveOf<CardIdentificationStarted>(
            async () => meanwhile = await StartedAsync(kira, card.QrCode));

        var last = await StartedAsync(kira, card.QrCode);

        using var replaced = await AskAsync(kira, meanwhile);
        using var running = await AskAsync(kira, last);
        Assert.Equal((Stopped, HttpStatusCode.OK), (await ErrorAsync(replaced), running.StatusCode));
    }

    [Fact]
    public async Task LeavingTheScreenStopsTheIdentification()
    {
        var kira = await IdentifierAsync();
        var identificationId = await StartedAsync(kira, (await CardAsync()).QrCode);
        using var stop = await StopAsync(kira, identificationId);
        PassTheWait();

        using var response = await AskAsync(kira, identificationId);

        Assert.Equal((HttpStatusCode.NoContent, Stopped), (stop.StatusCode, await ErrorAsync(response)));
    }

    [Fact]
    public async Task StoppingACompletedIdentificationKeepsItsResult()
    {
        var kira = await IdentifierAsync();
        var identificationId = await StartedAsync(kira, (await CardAsync()).QrCode);
        PassTheWait();
        using var stop = await StopAsync(kira, identificationId);

        using var response = await AskAsync(kira, identificationId);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task RepeatedStartReturnsTheSameIdentificationAndStartTime()
    {
        var kira = await IdentifierAsync();
        var card = await CardAsync();
        using var first = await IdentifyAsync(kira, card.QrCode, RequestId);
        factory.Clock.Advance(TimeSpan.FromSeconds(2));

        using var repeated = await IdentifyAsync(kira, card.QrCode, RequestId);

        Assert.Equal(await IdentityAsync(first), await IdentityAsync(repeated));
    }

    [Fact]
    public async Task TwoOverlappingCopiesOfOneStartReturnTheSameIdentification()
    {
        var kira = await IdentifierAsync();
        var card = await CardAsync();
        Guid copy = default;
        factory.NextCommit.ArmBeforeSaveOf<CardIdentificationStarted>(
            async () => copy = await StartedAsync(kira, card.QrCode, RequestId));

        Assert.Equal(await StartedAsync(kira, card.QrCode, RequestId), copy);
    }

    [Fact]
    public async Task RepeatedStartOfAReplacedIdentificationSaysItWasStopped()
    {
        var kira = await IdentifierAsync();
        var card = await CardAsync();
        await StartedAsync(kira, card.QrCode, RequestId);
        await StartedAsync(kira, card.QrCode);

        using var repeated = await IdentifyAsync(kira, card.QrCode, RequestId);

        Assert.Equal(Stopped, await ErrorAsync(repeated));
    }

    [Fact]
    public async Task SameRequestIdWithAnotherCodeIsRefused()
    {
        var kira = await IdentifierAsync();
        await StartedAsync(kira, (await CardAsync()).QrCode, RequestId);

        using var response = await IdentifyAsync(kira, "ZZZZ-ZZZZ-ZZZZ", RequestId);

        Assert.Equal(new ErrorSnapshot(HttpStatusCode.Conflict, "errors.requestIdInUse"), await ErrorAsync(response));
    }

    [Theory]
    [InlineData(5)]
    [InlineData(0)]
    public async Task ThirtyFirstStartWithinAMinuteIsRefused(int waitSeconds)
    {
        var kira = await IdentifierAsync();
        var card = await CardAsync();
        await SaveWaitAsync(waitSeconds);
        await StartManyAsync(kira, card, 30);

        using var response = await IdentifyAsync(kira, card.QrCode);

        Assert.Equal((TooMany, true), (await ErrorAsync(response), response.Headers.RetryAfter?.Delta > TimeSpan.Zero));
    }

    [Fact]
    public async Task StartRefusedByTheLimitLeavesTheRunningIdentificationAlone()
    {
        var kira = await IdentifierAsync();
        var card = await CardAsync();
        await StartManyAsync(kira, card, 29);
        var running = await StartedAsync(kira, card.QrCode);
        using var refused = await IdentifyAsync(kira, card.QrCode);

        using var response = await AskAsync(kira, running);

        Assert.Equal((HttpStatusCode.TooManyRequests, HttpStatusCode.OK), (refused.StatusCode, response.StatusCode));
    }

    [Fact]
    public async Task StartWorksAgainOnceTheMinuteHasPassed()
    {
        var kira = await IdentifierAsync();
        var card = await CardAsync();
        await StartManyAsync(kira, card, 30);
        factory.Clock.Advance(TimeSpan.FromMinutes(1));

        using var response = await IdentifyAsync(kira, card.QrCode);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
    }

    [Fact]
    public async Task RepeatedStartIsAnsweredPastTheLimit()
    {
        var kira = await IdentifierAsync();
        var card = await CardAsync();
        await StartManyAsync(kira, card, 29);
        using var first = await IdentifyAsync(kira, card.QrCode, RequestId);

        using var repeated = await IdentifyAsync(kira, card.QrCode, RequestId);

        Assert.Equal(await IdentityAsync(first), await IdentityAsync(repeated));
    }

    [Fact]
    public async Task OverlappingCopyOfTheLastAllowedStartIsAnsweredPastTheLimit()
    {
        var kira = await IdentifierAsync();
        var card = await CardAsync();
        await StartManyAsync(kira, card, 29);
        Guid copy = default;
        factory.NextRead.ArmBeforeReadOf<CardIdentificationDocument>(
            factory.Services.GetRequiredService<IDocumentStore>(),
            async () => copy = await StartedAsync(kira, card.QrCode, RequestId));

        Assert.Equal(await StartedAsync(kira, card.QrCode, RequestId), copy);
    }

    [Fact]
    public async Task EmptyRequestIdIsRefused()
    {
        var kira = await IdentifierAsync();

        using var response = await IdentifyAsync(kira, (await CardAsync()).QrCode, Guid.Empty);

        Assert.Equal(new ErrorSnapshot(HttpStatusCode.BadRequest, "errors.validation"), await ErrorAsync(response));
    }

    [Fact]
    public async Task IdentificationOffersOnlyIdentifyingACard()
    {
        var kira = await IdentifierAsync();

        var identification = await ReadAsync(await Characters.SendAsync(kira, HttpMethod.Get, IdentificationPath));

        Assert.Equal([$"identify-{kind}"], identification.ActionNames());
    }

    [Fact]
    public async Task QrCodeSentByAScannerInCapitalsAndWithSpacesIsIdentified()
    {
        var kira = await IdentifierAsync();
        var card = await CardAsync();

        using var response = await IdentifyAsync(kira, $" {card.QrCode.ToUpperInvariant()} ");

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
    }

    [Trait("Category", "Typst")]
    [Fact]
    public async Task PrintedCodeIdentifiesTheSameCardAsTheQrCode()
    {
        var kira = await IdentifierAsync();
        var card = await CardAsync();
        var scanned = await IdentifiedAsync(kira, card.QrCode);

        var typed = await IdentifiedAsync(kira, await PrintedCodeAsync(card.QrCode));

        Assert.Equal(scanned.Root.GetRawText(), typed.Root.GetRawText());
    }

    [Trait("Category", "Typst")]
    [Fact]
    public async Task PrintedCodeOfADeactivatedCardIsIdentifiedAsUsedUp()
    {
        var kira = await IdentifierAsync();
        var card = await CardAsync();
        await DeactivateAsync(card);

        var identified = await IdentifiedAsync(kira, await PrintedCodeAsync(card.QrCode));

        Assert.True(identified.Property("isUsedUp").GetBoolean());
    }

    [Fact]
    public async Task DeactivatedCardIsIdentifiedAsUsedUp()
    {
        var kira = await IdentifierAsync();
        var card = await CardAsync();
        await DeactivateAsync(card);

        var identified = await IdentifiedAsync(kira, card.QrCode);

        Assert.True(identified.Property("isUsedUp").GetBoolean());
    }

    [Theory]
    [InlineData("11112222333344445555666677778888")]
    [InlineData("1111222233334444555566667777888Z")]
    [InlineData("7KQM-3XFA-V9TR")]
    [InlineData("ZZZZ-ZZZZ-ZZZZ")]
    [InlineData("https://example.com/menu")]
    [InlineData("")]
    [InlineData(null)]
    public async Task UnknownCodeIsNotRecognized(string? code)
    {
        var kira = await IdentifierAsync();

        using var response = await IdentifyAsync(kira, code);

        Assert.Equal(NotRecognized, await ErrorAsync(response));
    }

    [Fact]
    public async Task NetworkAccessCodeIsAnsweredLikeAnUnknownCode()
    {
        var kira = await IdentifierAsync();

        using var response = await IdentifyAsync(kira, kira.CardCode);

        Assert.Equal(NotRecognized, await ErrorAsync(response));
    }

    [Fact]
    public async Task DatapadCardIsOfAnotherKind()
    {
        var kira = await IdentifierAsync();
        var datapads = new DatapadReaderTestData(factory);
        var card = await datapads.CardAsync(await datapads.DatapadAsync());

        using var response = await IdentifyAsync(kira, card.QrCode);

        Assert.Equal(WrongKind, await ErrorAsync(response));
    }

    [Fact]
    public async Task CharacterCardIsOfAnotherKind()
    {
        var kira = await IdentifierAsync();

        using var response = await IdentifyAsync(kira, kira.Summary.QrIdentifier);

        Assert.Equal(WrongKind, await ErrorAsync(response));
    }

    [Fact]
    public async Task IdentifyingNeedsACharacterSession()
    {
        var kira = await IdentifierAsync();
        var card = await CardAsync();

        using var response = await IdentifyAsync(WithoutSession(kira), card.QrCode);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task CardWithoutAPictureHasNoPictureLink()
    {
        var kira = await IdentifierAsync();
        var card = await CardAsync();

        using var response = await ResultAsync(kira, card.QrCode);

        Assert.DoesNotContain(ImageRelation, await response.Content.ReadAsStringAsync(ItemTestData.Token),
            StringComparison.Ordinal);
    }

    [Fact]
    public async Task PictureOfAnIdentifiedCardIsServedToTheCharacter()
    {
        var kira = await IdentifierAsync();
        var picture = ItemTestImages.Png();
        var (card, _) = await CardWithPictureAsync(picture);
        var identified = await IdentifiedAsync(kira, card.QrCode);

        using var response = await Characters.SendAsync(kira, HttpMethod.Get, identified.LinkHref(ImageRelation)!);

        Assert.Equal(picture, await response.Content.ReadAsByteArrayAsync(ItemTestData.Token));
    }

    [Fact]
    public async Task PictureIsServedWithItsStoredTypeOnly()
    {
        var kira = await Characters.SignedInAsync();
        var (_, imageId) = await CardWithPictureAsync(ItemTestImages.Png());

        using var response = await PictureAsync(kira, imageId);

        Assert.Equal(("image/png", "nosniff"),
            (response.Content.Headers.ContentType?.MediaType, response.Headers.GetValues("X-Content-Type-Options").Single()));
    }

    [Fact]
    public async Task PictureNeedsACharacterSession()
    {
        var kira = await Characters.SignedInAsync();
        var (_, imageId) = await CardWithPictureAsync(ItemTestImages.Png());

        using var response = await PictureAsync(WithoutSession(kira), imageId);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task UnknownPictureIsNotFound()
    {
        var kira = await Characters.SignedInAsync();

        using var response = await PictureAsync(kira, Guid.NewGuid());

        Assert.Equal(new ErrorSnapshot(HttpStatusCode.NotFound, "errors.notFound"), await ErrorAsync(response));
    }

    [Fact]
    public async Task PlayersGetNoPictureList()
    {
        var kira = await Characters.SignedInAsync();

        using var response = await Characters.SendAsync(kira, HttpMethod.Get, PlayerImagesPath);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    private protected Task<string> PrintedCodeAsync(string qrCode) => PrintedCodes.OfAsync(factory, qrCode);

    private protected Task<HttpResponseMessage> IdentifyAsync(SignedInCharacter character, string? code,
        Guid? requestId = null) =>
        Characters.SendAsync(character, HttpMethod.Post, $"{IdentificationPath}/identifications",
            new { requestId = requestId ?? Guid.NewGuid(), code });

    private protected async Task<Guid> StartedAsync(SignedInCharacter character, string code, Guid? requestId = null)
    {
        using var response = await IdentifyAsync(character, code, requestId);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return (await ReadAsync(response)).Property("identificationId").GetGuid();
    }

    private async Task StartManyAsync(SignedInCharacter character, IdentifiableCard card, int count)
    {
        for (var start = 0; start < count; start++)
        {
            await StartedAsync(character, card.QrCode);
        }
    }

    private protected void PassTheWait() => factory.Clock.Advance(DefaultWait);

    private protected Task<HttpResponseMessage> AskAsync(SignedInCharacter character, Guid identificationId) =>
        Characters.SendAsync(character, HttpMethod.Get, IdentificationHref(identificationId));

    /// <summary>Identifies the card and returns the answer after the wait.</summary>
    private protected async Task<HttpResponseMessage> ResultAsync(SignedInCharacter character, string code)
    {
        var identificationId = await StartedAsync(character, code);
        PassTheWait();
        return await AskAsync(character, identificationId);
    }

    /// <summary>What the character learns of the card after the wait.</summary>
    private protected async Task<SirenDocument> IdentifiedAsync(SignedInCharacter character, string code)
    {
        using var response = await ResultAsync(character, code);
        return await CardOfAsync(response);
    }

    private protected async Task<SirenDocument> AskedCardAsync(SignedInCharacter character, Guid identificationId)
    {
        using var response = await AskAsync(character, identificationId);
        return await CardOfAsync(response);
    }

    private protected async Task SaveWaitAsync(int seconds) =>
        Assert.Equal(GameSettingsOutcome.Succeeded,
            (await factory.Services.GetRequiredService<IGameSettingsService<WaitTimes>>()
                .SaveAsync(0, WithWait(seconds), ItemTestData.Token)).Outcome);

    private static async Task<SirenDocument> CardOfAsync(HttpResponseMessage response)
    {
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return new SirenDocument(Assert.Single((await ReadAsync(response)).Entities()));
    }

    private Task<HttpResponseMessage> StopAsync(SignedInCharacter character, Guid identificationId) =>
        Characters.SendAsync(character, HttpMethod.Delete, IdentificationHref(identificationId));

    private string IdentificationHref(Guid identificationId) =>
        $"{IdentificationPath}/identifications/{identificationId:D}";

    private string OtherKindHref(Guid identificationId) =>
        $"/local/api/v1/device/{(kind == "item" ? "substance" : "item")}-identification/identifications/{identificationId:D}";

    /// <summary>A signed-in character who may open the identification screens of both kinds.</summary>
    private async Task<SignedInCharacter> IdentifierOfBothKindsAsync()
    {
        await new GameFlagTestData(factory).SaveOpenToEveryoneAsync(0,
            OpenToEveryone.Default with { SubstanceIdentification = true });
        return await IdentifierAsync();
    }

    private static async Task<(Guid IdentificationId, DateTimeOffset StartedAtUtc)> IdentityAsync(HttpResponseMessage response)
    {
        var body = await ReadAsync(response);
        return (body.Property("identificationId").GetGuid(), body.Property("startedAtUtc").GetDateTimeOffset());
    }

    private Task<HttpResponseMessage> PictureAsync(SignedInCharacter character, Guid imageId) =>
        Characters.SendAsync(character, HttpMethod.Get, $"{PlayerImagesPath}/{imageId:D}");

    private static SignedInCharacter WithoutSession(SignedInCharacter character) =>
        character with { Cookies = character.Cookies.Split(';')[0] };
}
