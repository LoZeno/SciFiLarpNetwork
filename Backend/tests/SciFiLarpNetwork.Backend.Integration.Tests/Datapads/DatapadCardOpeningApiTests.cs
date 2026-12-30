using System.Net;
using Marten;
using Microsoft.Extensions.DependencyInjection;
using SciFiLarpNetwork.Backend.Domain.Copies;
using SciFiLarpNetwork.Backend.Domain.Events.DatapadEvents;
using SciFiLarpNetwork.Backend.Tests.Integration.Api;
using SciFiLarpNetwork.Backend.Tests.Integration.Contacts;
using SciFiLarpNetwork.Backend.Tests.Integration.Devices;
using SciFiLarpNetwork.Backend.Tests.Integration.Items;
using SciFiLarpNetwork.Backend.Tests.Integration.Substances;
using static SciFiLarpNetwork.Backend.Tests.Integration.Datapads.DatapadReaderTestData;
using static SciFiLarpNetwork.Backend.Tests.Integration.Devices.DeviceApi;

namespace SciFiLarpNetwork.Backend.Tests.Integration.Datapads;

/// <summary>Opening datapads with the QR code of a card over HTTP, and when such an opening stops working (WEBFORM-18).</summary>
[Collection("Datapads database")]
public sealed class DatapadCardOpeningApiTests(AdministratorAuthenticationFactory factory) : IAsyncLifetime
{
    private static readonly ErrorSnapshot NoLongerWorks = new(HttpStatusCode.Gone, "errors.datapadNoLongerWorks");

    private static readonly ErrorSnapshot NotADatapad = new(HttpStatusCode.Conflict, "errors.notADatapad");

    private static readonly ErrorSnapshot NotRecognized = new(HttpStatusCode.NotFound, "errors.codeNotRecognized");

    private readonly DatapadReaderTestData data = new(factory);

    /// <summary>Every request that names an opening: its method, and its address after the opening's.</summary>
    public static TheoryData<string, string> OpeningRequests => OpenedDatapadApiTests.OpeningRequests;

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    public async ValueTask InitializeAsync() => await factory.ResetAsync();

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;

    [Fact]
    public async Task ReaderAcceptsCodesAsLongAsAQrCode()
    {
        var kira = await data.Characters.SignedInAsync();

        var reader = await ReadAsync(await data.Characters.SendAsync(kira, HttpMethod.Get, ReaderPath));

        Assert.Equal(CopyQrCodes.Length, reader.Property("maximumCodeLength").GetInt32());
    }

    [Fact]
    public async Task QrCodeOpensOnlyItsOwnDatapad()
    {
        var kira = await data.Characters.SignedInAsync();
        var (datapad, _) = await data.DatapadWithFileAsync();
        var other = await data.Datapads.DatapadAsync("Cargo list", "CARGO1");
        await data.CardAsync(other);

        var opened = await data.OpenedAsync(kira, (await data.CardAsync(datapad)).QrCode);

        Assert.Equal([("Memo", false)], ItemsOf(opened));
    }

    [Fact]
    public async Task QrCodeTypedByAScannerInCapitalsAndWithSpacesOpensTheDatapad()
    {
        var kira = await data.Characters.SignedInAsync();
        var card = await data.CardAsync(await data.DatapadAsync());

        using var response = await data.OpenAsync(kira, $" {card.QrCode.ToUpperInvariant()} ");

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
    }

    [Fact]
    public async Task ArchivedDatapadOpensByQrCode()
    {
        var kira = await data.Characters.SignedInAsync();
        var datapad = await data.DatapadAsync();
        var card = await data.CardAsync(datapad);
        await data.Datapads.ArchivedAsync(datapad);

        using var response = await data.OpenAsync(kira, card.QrCode);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
    }

    [Fact]
    public async Task OpeningIsRecordedWithTheCharacterTheDatapadAndTheCard()
    {
        var kira = await data.Characters.SignedInAsync();
        var datapad = await data.DatapadAsync();
        var card = await data.CardAsync(datapad);

        var openingId = await data.OpeningIdAsync(kira, card.QrCode);

        await using var session = factory.Services.GetRequiredService<IDocumentStore>().QuerySession();
        var opened = Assert.IsType<DatapadOpened>(
            Assert.Single(await session.Events.FetchStreamAsync(openingId, token: Token)).Data);
        Assert.Equal((kira.Summary.CharacterId, datapad.DatapadId, card.CopyId, null),
            (opened.CharacterId, opened.DatapadId, opened.CopyId, opened.AccessCode));
    }

    [Fact]
    public async Task DeactivatedCardNoLongerWorks()
    {
        var kira = await data.Characters.SignedInAsync();
        var card = await data.CardAsync(await data.DatapadAsync());
        await data.DeactivateAsync(card);

        using var response = await data.OpenAsync(kira, card.QrCode);

        Assert.Equal(NoLongerWorks, await ErrorAsync(response));
    }

    [Theory]
    [InlineData("11112222333344445555666677778888")]
    [InlineData("00000000000000000000000000000000")]
    [InlineData("1111222233334444555566667777888Z")]
    public async Task UnknownQrCodeIsNotRecognized(string code)
    {
        var kira = await data.Characters.SignedInAsync();

        using var response = await data.OpenAsync(kira, code);

        Assert.Equal(NotRecognized, await ErrorAsync(response));
    }

    [Fact]
    public async Task ItemCardIsNotADatapad()
    {
        var kira = await data.Characters.SignedInAsync();
        var items = new ItemTestData(factory);
        var medkit = await items.ItemAsync("Medkit");
        var card = (await items.Prints.PrintAsync(Guid.NewGuid(), [medkit.ItemId], 1, Token)).Value!.Cards.Single();

        using var response = await data.OpenAsync(kira, card.QrCode);

        Assert.Equal(NotADatapad, await ErrorAsync(response));
    }

    [Fact]
    public async Task SubstanceCardIsNotADatapad()
    {
        var kira = await data.Characters.SignedInAsync();
        var substances = new SubstanceTestData(factory);
        var antidote = await substances.SubstanceAsync("Antidote");
        var card = (await substances.Prints.PrintAsync(Guid.NewGuid(), [antidote.SubstanceId], 1, Token)).Value!.Cards.Single();

        using var response = await data.OpenAsync(kira, card.QrCode);

        Assert.Equal(NotADatapad, await ErrorAsync(response));
    }

    [Fact]
    public async Task CharacterCardIsNotADatapad()
    {
        var kira = await data.Characters.SignedInAsync();

        using var response = await data.OpenAsync(kira, kira.Summary.QrIdentifier);

        Assert.Equal(NotADatapad, await ErrorAsync(response));
    }

    [Fact]
    public async Task NetworkAccessCodeIsAnsweredLikeAnUnknownCode()
    {
        var kira = await data.Characters.SignedInAsync();

        using var response = await data.OpenAsync(kira, kira.CardCode);

        Assert.Equal(NotRecognized, await ErrorAsync(response));
    }

    [Fact]
    public async Task QrCodeOpensTheDatapadWhileAccessCodesAreRefused()
    {
        var kira = await data.Characters.SignedInAsync();
        var card = await data.CardAsync(await data.DatapadAsync());
        await data.TypeWrongCodesAsync(kira, 10);

        using var response = await data.OpenAsync(kira, card.QrCode);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
    }

    [Theory]
    [InlineData("11112222333344445555666677778888")]
    [InlineData("https://example.com/menu")]
    public async Task ScannedCodesThatAreNotAccessCodesDoNotCountAsWrongOnes(string scanned)
    {
        var kira = await data.Characters.SignedInAsync();
        await data.DatapadAsync();
        for (var index = 0; index < 10; index++)
        {
            using var wrong = await data.OpenAsync(kira, scanned);
        }

        using var response = await data.OpenAsync(kira);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
    }

    [Theory]
    [MemberData(nameof(OpeningRequests))]
    public async Task OpeningStopsWorkingWhenItsCardIsDeactivated(string method, string path)
    {
        var kira = await data.Characters.SignedInAsync();
        var (datapad, fileId) = await data.DatapadWithFileAsync();
        var card = await data.CardAsync(datapad);
        var openingId = await data.OpeningIdAsync(kira, card.QrCode);
        await data.DeactivateAsync(card);

        using var response = await RequestAsync(kira, method, path, openingId, fileId);

        Assert.Equal(NoLongerWorks, await ErrorAsync(response));
    }

    [Theory]
    [MemberData(nameof(OpeningRequests))]
    public async Task OpeningStillWorksWhenAnotherCardIsDeactivated(string method, string path)
    {
        var kira = await data.Characters.SignedInAsync();
        var (datapad, fileId) = await data.DatapadWithFileAsync();
        var openingId = await data.OpeningIdAsync(kira, (await data.CardAsync(datapad)).QrCode);
        await data.DeactivateAsync(await data.CardAsync(datapad));

        using var response = await RequestAsync(kira, method, path, openingId, fileId);

        Assert.True(response.IsSuccessStatusCode);
    }

    [Fact]
    public async Task OpeningByCardStillWorksWhenTheAccessCodeChanges()
    {
        var kira = await data.Characters.SignedInAsync();
        var datapad = await data.DatapadAsync();
        var openingId = await data.OpeningIdAsync(kira, (await data.CardAsync(datapad)).QrCode);
        await data.ChangeAsync(datapad, accessCode: "NEW456");

        using var response = await data.Characters.SendAsync(kira, HttpMethod.Get, OpeningPath(openingId));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task OpeningByAccessCodeStillWorksWhenACardIsDeactivated()
    {
        var kira = await data.Characters.SignedInAsync();
        var card = await data.CardAsync(await data.DatapadAsync());
        var openingId = await data.OpeningIdAsync(kira);
        await data.DeactivateAsync(card);

        using var response = await data.Characters.SendAsync(kira, HttpMethod.Get, OpeningPath(openingId));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    private Task<HttpResponseMessage> RequestAsync(SignedInCharacter character, string method, string path, Guid openingId,
        Guid fileId) =>
        data.Characters.SendAsync(character, HttpMethod.Parse(method),
            OpeningPath(openingId) + path.Replace("{0}", fileId.ToString("D"), StringComparison.Ordinal),
            method == "POST" ? new { requestId = Guid.NewGuid(), acceptsLessProtectedCopy = false } : null);
}
