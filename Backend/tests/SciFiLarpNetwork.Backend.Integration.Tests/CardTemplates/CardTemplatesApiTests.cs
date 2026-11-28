using System.Net;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Hosting;
using SciFiLarpNetwork.Backend.Tests.Integration.Api;
using UglyToad.PdfPig;

namespace SciFiLarpNetwork.Backend.Tests.Integration.CardTemplates;

[Collection("Backend database integration")]
public sealed class CardTemplatesApiTests(AdministratorAuthenticationFactory factory) : IAsyncLifetime
{
    private const string TemplatesPath = "/local/api/v1/card-templates";
    private const string PlayersPath = "/local/api/v1/players";
    private const string ItemsPath = "/local/api/v1/items";
    private const string ItemCardsPath = "/local/api/v1/item-cards";

    /// <summary>
    /// Passes the upload check, which prints only the sample item cards, and stops Typst on any other card, as a
    /// template that breaks on real data would.
    /// </summary>
    private static readonly byte[] SampleOnlyTemplate = Encoding.UTF8.GetBytes(
        """
        #let data = json("cards.json")
        #let samples = ("3f2a9c4e7b1d4e8a9c6b2d5e8f1a3c7b", "8d4b2f6a1c3e4d7f9a0b5c8e2f6d1a4b",
          "c5e1a7d3b9f24c6e8a0d2b4f6e8c1a3d", "e7b3d9f1a5c24e6b8d0f2a4c6e8b1d3f")
        #for card in data.cards { if card.qrCode not in samples { panic("not a sample card") } }
        Sample cards only
        """);

    public static TheoryData<string> Kinds => ["character", "item"];

    public async ValueTask InitializeAsync() => await factory.ResetAsync();

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;

    [Theory]
    [MemberData(nameof(Kinds))]
    public async Task ReaderSeesThatTheDefaultTemplateIsUsed(string kind)
    {
        using var client = factory.CreateClient();
        var token = await ReaderTokenAsync(client);

        using var response = await AdministratorAuthenticationFactory.SendAuthorizedAsync(client, HttpMethod.Get, TemplatePath(kind), token);

        Assert.True((await JsonAsync(response)).GetProperty("properties").GetProperty("isDefault").GetBoolean());
    }

    [Fact]
    public async Task CollectionListsTheCharacterAndItemCardTemplates()
    {
        using var client = factory.CreateClient();
        var token = await ReaderTokenAsync(client);

        using var response = await AdministratorAuthenticationFactory.SendAuthorizedAsync(client, HttpMethod.Get, TemplatesPath, token);

        Assert.Equal([TemplatePath("character"), TemplatePath("item")],
            (await JsonAsync(response)).GetProperty("entities").EnumerateArray().Select(entity => entity.GetProperty("href").GetString()));
    }

    [Theory]
    [InlineData("en", "Character cards", "Item cards")]
    [InlineData("it", "Cartellini dei personaggi", "Cartellini degli oggetti")]
    public async Task CollectionNamesEachKindInTheRequestLanguage(string language, string character, string item)
    {
        using var client = factory.CreateClient();
        var token = await ReaderTokenAsync(client);
        client.DefaultRequestHeaders.AcceptLanguage.ParseAdd(language);

        using var response = await AdministratorAuthenticationFactory.SendAuthorizedAsync(client, HttpMethod.Get, TemplatesPath, token);

        Assert.Equal([character, item],
            (await JsonAsync(response)).GetProperty("entities").EnumerateArray()
            .Select(entity => entity.GetProperty("properties").GetProperty("title").GetString()));
    }

    [Theory]
    [MemberData(nameof(Kinds))]
    public async Task UploadWhenTypstCannotRunReturnsItsStableCode(string kind)
    {
        using var brokenFactory = factory.WithWebHostBuilder(builder =>
            builder.UseSetting("CardPrinting:TypstPath", Path.Combine(Path.GetTempPath(), $"missing-{Guid.NewGuid():N}", "typst")));
        using var client = brokenFactory.CreateClient();
        await factory.BootstrapAdministratorAsync();
        var token = await AdministratorAuthenticationFactory.SignInAsync(client, "local-admin-password-1");

        using var response = await UploadAsync(client, token, kind, 0, MarkerTemplate(kind));

        Assert.Equal(new ErrorSnapshot(HttpStatusCode.InternalServerError, "errors.cardRenderingFailed", false),
            await ErrorAsync(response, _ => false));
    }

    [Theory]
    [MemberData(nameof(Kinds))]
    public async Task PreviewWhenTypstCannotRunReturnsItsStableCode(string kind)
    {
        using var brokenFactory = factory.WithWebHostBuilder(builder =>
            builder.UseSetting("CardPrinting:TypstPath", Path.Combine(Path.GetTempPath(), $"missing-{Guid.NewGuid():N}", "typst")));
        using var client = brokenFactory.CreateClient();
        await factory.BootstrapAdministratorAsync();
        var token = await AdministratorAuthenticationFactory.SignInAsync(client, "local-admin-password-1");

        using var response = await SendPdfRequestAsync(client, token, TemplatePath(kind) + "/preview", new { content = MarkerTemplate(kind) });

        Assert.Equal(new ErrorSnapshot(HttpStatusCode.InternalServerError, "errors.cardRenderingFailed", false),
            await ErrorAsync(response, _ => false));
    }

    [Theory]
    [MemberData(nameof(Kinds))]
    public async Task ReaderCanDownloadTheTemplate(string kind)
    {
        using var client = factory.CreateClient();
        var token = await ReaderTokenAsync(client);

        using var response = await DownloadAsync(client, token, kind);

        Assert.Equal(
            new { Status = HttpStatusCode.OK, MediaType = (string?)"text/plain" },
            new { Status = response.StatusCode, response.Content.Headers.ContentType?.MediaType });
    }

    [Theory]
    [InlineData("character", "character-cards.typ")]
    [InlineData("item", "item-cards.typ")]
    public async Task DownloadIsNamedAfterTheKind(string kind, string fileName)
    {
        using var client = factory.CreateClient();
        var token = await ReaderTokenAsync(client);

        using var response = await DownloadAsync(client, token, kind);

        Assert.Equal(fileName, response.Content.Headers.ContentDisposition?.FileName);
    }

    [Theory]
    [InlineData("character", "// Default character card template.")]
    [InlineData("item", "// Default item card template.")]
    public async Task DefaultDownloadIsTheKindsBundledTemplate(string kind, string start)
    {
        using var client = factory.CreateClient();
        var token = await ReaderTokenAsync(client);

        using var response = await DownloadAsync(client, token, kind);

        Assert.StartsWith(start, await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken), StringComparison.Ordinal);
    }

    [Theory]
    [MemberData(nameof(Kinds))]
    public async Task DefaultTemplatePassesTheUploadCheck(string kind)
    {
        using var client = factory.CreateClient();
        var token = await AdministratorTokenAsync(client);
        using var download = await DownloadAsync(client, token, kind);
        var source = await download.Content.ReadAsByteArrayAsync(TestContext.Current.CancellationToken);

        using var response = await UploadAsync(client, token, kind, 0, source);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Theory]
    [MemberData(nameof(Kinds))]
    public async Task ReaderGetsNoChangeActions(string kind)
    {
        using var client = factory.CreateClient();
        var token = await ReaderTokenAsync(client);

        using var response = await AdministratorAuthenticationFactory.SendAuthorizedAsync(client, HttpMethod.Get, TemplatePath(kind), token);

        Assert.False((await JsonAsync(response)).TryGetProperty("actions", out _));
    }

    [Fact]
    public async Task ReaderSeesTheCardTemplatesScreen()
    {
        using var client = factory.CreateClient();
        var token = await ReaderTokenAsync(client);

        using var response = await AdministratorAuthenticationFactory.SendAuthorizedAsync(client, HttpMethod.Get, "/local/api/v1", token);

        Assert.Contains(TemplatesPath, LinkHrefs(await JsonAsync(response)));
    }

    [Theory]
    [InlineData("character", "PUT", "")]
    [InlineData("character", "POST", "/preview")]
    [InlineData("character", "POST", "/reset")]
    [InlineData("item", "PUT", "")]
    [InlineData("item", "POST", "/preview")]
    [InlineData("item", "POST", "/reset")]
    public async Task ReaderCannotChangeOrPreviewTheTemplate(string kind, string method, string suffix)
    {
        using var client = factory.CreateClient();
        var token = await ReaderTokenAsync(client);

        using var response = await AdministratorAuthenticationFactory.SendAuthorizedJsonAsync(client, new HttpMethod(method),
            TemplatePath(kind) + suffix, token, new { version = 0, content = MarkerTemplate(kind) });

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Theory]
    [MemberData(nameof(Kinds))]
    public async Task AnonymousRequestIsUnauthorized(string kind)
    {
        using var client = factory.CreateClient();

        using var response = await client.GetAsync(TemplatePath(kind), TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Theory]
    [MemberData(nameof(Kinds))]
    public async Task AdministratorCanUploadAndPreviewTheDefaultTemplate(string kind)
    {
        using var client = factory.CreateClient();
        var token = await AdministratorTokenAsync(client);

        using var response = await AdministratorAuthenticationFactory.SendAuthorizedAsync(client, HttpMethod.Get, TemplatePath(kind), token);

        Assert.Equal(["upload-card-template", "preview-card-template"], ActionNames(await JsonAsync(response)));
    }

    [Theory]
    [MemberData(nameof(Kinds))]
    public async Task AdministratorCanResetAnUploadedTemplate(string kind)
    {
        using var client = factory.CreateClient();
        var token = await AdministratorTokenAsync(client);

        using var response = await UploadAsync(client, token, kind, 0, MarkerTemplate(kind));

        Assert.Equal(["upload-card-template", "preview-card-template", "reset-card-template"], ActionNames(await JsonAsync(response)));
    }

    [Theory]
    [MemberData(nameof(Kinds))]
    public async Task ActionsTargetTheKindsOwnTemplate(string kind)
    {
        using var client = factory.CreateClient();
        var token = await AdministratorTokenAsync(client);

        using var response = await UploadAsync(client, token, kind, 0, MarkerTemplate(kind));

        Assert.Equal([TemplatePath(kind), TemplatePath(kind) + "/preview", TemplatePath(kind) + "/reset"],
            (await JsonAsync(response)).GetProperty("actions").EnumerateArray().Select(action => action.GetProperty("href").GetString()));
    }

    [Theory]
    [MemberData(nameof(Kinds))]
    public async Task UploadRecordsWhoUploaded(string kind)
    {
        using var client = factory.CreateClient();
        var token = await AdministratorTokenAsync(client);

        using var response = await UploadAsync(client, token, kind, 0, MarkerTemplate(kind));

        Assert.Equal("local-admin", (await JsonAsync(response)).GetProperty("properties").GetProperty("uploadedBy").GetString());
    }

    [Theory]
    [MemberData(nameof(Kinds))]
    public async Task UploadedTemplateIsDownloaded(string kind)
    {
        using var client = factory.CreateClient();
        var token = await AdministratorTokenAsync(client);
        (await UploadAsync(client, token, kind, 0, MarkerTemplate(kind))).EnsureSuccessStatusCode().Dispose();

        using var response = await DownloadAsync(client, token, kind);

        Assert.Equal(MarkerTemplate(kind), await response.Content.ReadAsByteArrayAsync(TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task UploadedTemplatePrintsCharacterCards()
    {
        using var client = factory.CreateClient();
        var token = await AdministratorTokenAsync(client);
        (await UploadAsync(client, token, "character", 0, MarkerTemplate("character"))).EnsureSuccessStatusCode().Dispose();

        using var response = await PrintCharacterAsync(client, token);

        Assert.Equal(["UploadedMarker", "Kira"], await PdfWordsAsync(response));
    }

    [Fact]
    public async Task ResetTemplatePrintsWithTheDefaultTemplateAgain()
    {
        using var client = factory.CreateClient();
        var token = await AdministratorTokenAsync(client);
        (await UploadAsync(client, token, "character", 0, MarkerTemplate("character"))).EnsureSuccessStatusCode().Dispose();
        (await ResetAsync(client, token, "character", 1)).EnsureSuccessStatusCode().Dispose();

        using var response = await PrintCharacterAsync(client, token);

        Assert.DoesNotContain("UploadedMarker", await PdfWordsAsync(response));
    }

    [Fact]
    public async Task UploadedTemplatePrintsItemCards()
    {
        using var client = factory.CreateClient();
        var token = await AdministratorTokenAsync(client);
        (await UploadAsync(client, token, "item", 0, MarkerTemplate("item"))).EnsureSuccessStatusCode().Dispose();
        var itemId = await CreateItemAsync(client, token);

        using var response = await SendPdfRequestAsync(client, token, ItemCardsPath + "/print",
            new { printId = Guid.NewGuid(), itemIds = new[] { itemId }, copiesPerItem = 1 });

        Assert.Equal(["UploadedMarker", "Medkit"], await PdfWordsAsync(response));
    }

    [Fact]
    public async Task UploadedTemplatePreviewsItemCards()
    {
        using var client = factory.CreateClient();
        var token = await AdministratorTokenAsync(client);
        (await UploadAsync(client, token, "item", 0, MarkerTemplate("item"))).EnsureSuccessStatusCode().Dispose();
        var itemId = await CreateItemAsync(client, token);

        using var response = await SendPdfRequestAsync(client, token, ItemCardsPath + "/preview",
            new { itemIds = new[] { itemId }, copiesPerItem = 1 });

        Assert.Equal(["UploadedMarker", "Medkit"], await PdfWordsAsync(response));
    }

    [Fact]
    public async Task ResetItemTemplatePrintsWithTheDefaultTemplateAgain()
    {
        using var client = factory.CreateClient();
        var token = await AdministratorTokenAsync(client);
        (await UploadAsync(client, token, "item", 0, MarkerTemplate("item"))).EnsureSuccessStatusCode().Dispose();
        (await ResetAsync(client, token, "item", 1)).EnsureSuccessStatusCode().Dispose();

        using var response = await PrintItemAsync(client, token);

        Assert.DoesNotContain("UploadedMarker", await PdfWordsAsync(response));
    }

    [Fact]
    public async Task ItemUploadLeavesCharacterCardsOnTheDefaultTemplate()
    {
        using var client = factory.CreateClient();
        var token = await AdministratorTokenAsync(client);
        (await UploadAsync(client, token, "item", 0, MarkerTemplate("item"))).EnsureSuccessStatusCode().Dispose();

        using var response = await PrintCharacterAsync(client, token);

        Assert.DoesNotContain("UploadedMarker", await PdfWordsAsync(response));
    }

    [Fact]
    public async Task CharacterUploadLeavesItemCardsOnTheDefaultTemplate()
    {
        using var client = factory.CreateClient();
        var token = await AdministratorTokenAsync(client);
        (await UploadAsync(client, token, "character", 0, MarkerTemplate("character"))).EnsureSuccessStatusCode().Dispose();

        using var response = await PrintItemAsync(client, token);

        Assert.DoesNotContain("UploadedMarker", await PdfWordsAsync(response));
    }

    [Fact]
    public async Task ItemTemplateThatFailsOnRealCardsGivesTheRenderingError()
    {
        using var client = factory.CreateClient();
        var token = await AdministratorTokenAsync(client);
        (await UploadAsync(client, token, "item", 0, SampleOnlyTemplate)).EnsureSuccessStatusCode().Dispose();

        using var response = await PrintItemAsync(client, token);

        Assert.Equal(new ErrorSnapshot(HttpStatusCode.InternalServerError, "errors.cardRenderingFailed", false),
            await ErrorAsync(response, _ => false));
    }

    [Theory]
    [InlineData("character", new[] { "UploadedMarker", "Nova", "Ardent" })]
    [InlineData("item", new[] { "UploadedMarker", "Field", "medkit" })]
    public async Task PreviewPrintsTheSampleCardsWithTheFile(string kind, string[] firstWords)
    {
        using var client = factory.CreateClient();
        var token = await AdministratorTokenAsync(client);

        using var response = await SendPdfRequestAsync(client, token, TemplatePath(kind) + "/preview", new { content = MarkerTemplate(kind) });

        Assert.Equal(firstWords, (await PdfWordsAsync(response))[..3]);
    }

    [Fact]
    public async Task ItemPreviewPrintsEveryItemSampleCard()
    {
        using var client = factory.CreateClient();
        var token = await AdministratorTokenAsync(client);
        var template = Encoding.UTF8.GetBytes(
            "#let data = json(\"cards.json\")\n#for card in data.cards [#card.qrCode #pagebreak(weak: true)]");

        using var response = await SendPdfRequestAsync(client, token, TemplatePath("item") + "/preview", new { content = template });

        Assert.Equal(
            ["3f2a9c4e7b1d4e8a9c6b2d5e8f1a3c7b", "8d4b2f6a1c3e4d7f9a0b5c8e2f6d1a4b", "c5e1a7d3b9f24c6e8a0d2b4f6e8c1a3d",
                "e7b3d9f1a5c24e6b8d0f2a4c6e8b1d3f"],
            await PdfWordsAsync(response));
    }

    [Theory]
    [MemberData(nameof(Kinds))]
    public async Task PreviewSavesNothing(string kind)
    {
        using var client = factory.CreateClient();
        var token = await AdministratorTokenAsync(client);
        (await SendPdfRequestAsync(client, token, TemplatePath(kind) + "/preview", new { content = MarkerTemplate(kind) })).Dispose();

        using var response = await AdministratorAuthenticationFactory.SendAuthorizedAsync(client, HttpMethod.Get, TemplatePath(kind), token);

        Assert.True((await JsonAsync(response)).GetProperty("properties").GetProperty("isDefault").GetBoolean());
    }

    [Theory]
    [MemberData(nameof(Kinds))]
    public async Task UploadWithAPackageImportIsRejectedWithTheTypstError(string kind)
    {
        using var client = factory.CreateClient();
        var token = await AdministratorTokenAsync(client);

        using var response = await UploadAsync(client, token, kind, 0, Encoding.UTF8.GetBytes("#import \"@preview/cetz:0.3.0\": *"));

        Assert.Equal(
            new ErrorSnapshot(HttpStatusCode.BadRequest, "errors.invalidCardTemplate", true),
            await ErrorAsync(response, detail => detail.Contains("@preview/cetz:0.3.0", StringComparison.Ordinal)));
    }

    [Theory]
    [MemberData(nameof(Kinds))]
    public async Task PreviewThatReadsAnotherFileIsRejectedWithTheTypstError(string kind)
    {
        using var client = factory.CreateClient();
        var token = await AdministratorTokenAsync(client);

        using var response = await SendPdfRequestAsync(client, token, TemplatePath(kind) + "/preview",
            new { content = Encoding.UTF8.GetBytes("#read(\"../cards.pdf\")") });

        Assert.Equal(
            new ErrorSnapshot(HttpStatusCode.BadRequest, "errors.invalidCardTemplate", true),
            await ErrorAsync(response, detail => detail.Contains("escape the project root", StringComparison.Ordinal)));
    }

    [Theory]
    [InlineData("character", "en", "The file is empty.")]
    [InlineData("character", "it", "Il file è vuoto.")]
    [InlineData("item", "en", "The file is empty.")]
    [InlineData("item", "it", "Il file è vuoto.")]
    public async Task UploadOfAnEmptyFileIsRejected(string kind, string language, string message)
    {
        using var client = factory.CreateClient();
        var token = await AdministratorTokenAsync(client);
        client.DefaultRequestHeaders.AcceptLanguage.ParseAdd(language);

        using var response = await UploadAsync(client, token, kind, 0, []);

        Assert.Equal(new ErrorSnapshot(HttpStatusCode.BadRequest, "errors.invalidCardTemplate", true),
            await ErrorAsync(response, detail => detail == message));
    }

    [Theory]
    [MemberData(nameof(Kinds))]
    public async Task PreviewOfAnEmptyFileIsRejected(string kind)
    {
        using var client = factory.CreateClient();
        var token = await AdministratorTokenAsync(client);

        using var response = await SendPdfRequestAsync(client, token, TemplatePath(kind) + "/preview", new { content = Array.Empty<byte>() });

        Assert.Equal(new ErrorSnapshot(HttpStatusCode.BadRequest, "errors.invalidCardTemplate", true),
            await ErrorAsync(response, detail => detail == "The file is empty."));
    }

    [Theory]
    [MemberData(nameof(Kinds))]
    public async Task UploadOverTheSizeLimitIsRejected(string kind)
    {
        using var client = factory.CreateClient();
        var token = await AdministratorTokenAsync(client);

        using var response = await UploadAsync(client, token, kind, 0, new byte[(256 * 1024) + 1]);

        Assert.Equal(new ErrorSnapshot(HttpStatusCode.BadRequest, "errors.cardTemplateTooLarge", false), await ErrorAsync(response, _ => false));
    }

    [Theory]
    [MemberData(nameof(Kinds))]
    public async Task ResetOnAStaleVersionIsAConflict(string kind)
    {
        using var client = factory.CreateClient();
        var token = await AdministratorTokenAsync(client);
        (await UploadAsync(client, token, kind, 0, MarkerTemplate(kind))).EnsureSuccessStatusCode().Dispose();

        using var response = await ResetAsync(client, token, kind, 0);

        Assert.Equal(new ErrorSnapshot(HttpStatusCode.Conflict, "errors.staleVersion", false), await ErrorAsync(response, _ => false));
    }

    [Theory]
    [MemberData(nameof(Kinds))]
    public async Task UploadWithoutContentIsAValidationError(string kind)
    {
        using var client = factory.CreateClient();
        var token = await AdministratorTokenAsync(client);

        using var response = await AdministratorAuthenticationFactory.SendAuthorizedJsonAsync(client, HttpMethod.Put, TemplatePath(kind),
            token, new { version = 0 });

        Assert.Equal(new ErrorSnapshot(HttpStatusCode.BadRequest, "errors.validation", false), await ErrorAsync(response, _ => false));
    }

    private static string TemplatePath(string kind) => $"{TemplatesPath}/{kind}";

    /// <summary>A template that prints a marker and each card's name, so a test can tell which template printed.</summary>
    private static byte[] MarkerTemplate(string kind) => Encoding.UTF8.GetBytes(
        $"#let data = json(\"cards.json\")\n#for card in data.cards [UploadedMarker #card.{(kind == "item" ? "name" : "characterName")} #pagebreak(weak: true)]");

    private async Task<string> AdministratorTokenAsync(HttpClient client)
    {
        await factory.BootstrapAdministratorAsync();
        return await AdministratorAuthenticationFactory.SignInAsync(client, "local-admin-password-1");
    }

    private async Task<string> ReaderTokenAsync(HttpClient client)
    {
        await factory.CreateReaderAccountAsync(client);
        return await AdministratorAuthenticationFactory.SignInReaderAsync(client);
    }

    private static Task<HttpResponseMessage> UploadAsync(HttpClient client, string token, string kind, long version, byte[] content) =>
        AdministratorAuthenticationFactory.SendAuthorizedJsonAsync(client, HttpMethod.Put, TemplatePath(kind), token, new { version, content });

    private static Task<HttpResponseMessage> ResetAsync(HttpClient client, string token, string kind, long version) =>
        AdministratorAuthenticationFactory.SendAuthorizedJsonAsync(client, HttpMethod.Post, TemplatePath(kind) + "/reset", token,
            new { version });

    private static async Task<HttpResponseMessage> DownloadAsync(HttpClient client, string token, string kind)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, TemplatePath(kind) + "/source");
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        request.Headers.Accept.ParseAdd("text/plain");
        return await client.SendAsync(request, TestContext.Current.CancellationToken);
    }

    private static async Task<HttpResponseMessage> SendPdfRequestAsync(HttpClient client, string token, string path, object body)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, path)
        {
            Content = new StringContent(JsonSerializer.Serialize(body), Encoding.UTF8, "application/json")
        };
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        request.Headers.Accept.ParseAdd("application/pdf");
        request.Headers.Accept.ParseAdd("application/vnd.siren+json");
        return await client.SendAsync(request, TestContext.Current.CancellationToken);
    }

    private static async Task<HttpResponseMessage> PrintCharacterAsync(HttpClient client, string token) =>
        await SendPdfRequestAsync(client, token, "/local/api/v1/character-cards",
            new { characterIds = new[] { await CreateCharacterAsync(client, token) } });

    private static async Task<HttpResponseMessage> PrintItemAsync(HttpClient client, string token) =>
        await SendPdfRequestAsync(client, token, ItemCardsPath + "/print",
            new { printId = Guid.NewGuid(), itemIds = new[] { await CreateItemAsync(client, token) }, copiesPerItem = 1 });

    private static async Task<Guid> CreateCharacterAsync(HttpClient client, string token)
    {
        using var player = await AdministratorAuthenticationFactory.SendAuthorizedJsonAsync(client, HttpMethod.Post, PlayersPath, token,
            new { displayName = "Ann", type = "player" });
        var playerId = (await JsonAsync(player)).GetProperty("properties").GetProperty("playerId").GetGuid();
        using var character = await AdministratorAuthenticationFactory.SendAuthorizedJsonAsync(client, HttpMethod.Post,
            $"{PlayersPath}/{playerId:D}/characters", token, new { name = "Kira", experiencePoints = 0 });
        return (await JsonAsync(character)).GetProperty("properties").GetProperty("characterId").GetGuid();
    }

    private static async Task<Guid> CreateItemAsync(HttpClient client, string token)
    {
        var typeId = await CreateCatalogEntryAsync(client, token, "/local/api/v1/item-types", "itemTypeId");
        var rarityId = await CreateCatalogEntryAsync(client, token, "/local/api/v1/rarities", "rarityId");
        using var item = await AdministratorAuthenticationFactory.SendAuthorizedJsonAsync(client, HttpMethod.Post, ItemsPath, token,
            new { name = "Medkit", itemTypeId = typeId, rarityId, cost = 25 });
        return (await JsonAsync(item)).GetProperty("properties").GetProperty("itemId").GetGuid();
    }

    private static async Task<Guid> CreateCatalogEntryAsync(HttpClient client, string token, string path, string idName)
    {
        using var response = await AdministratorAuthenticationFactory.SendAuthorizedJsonAsync(client, HttpMethod.Post, path, token,
            new { name = "Medical" });
        return (await JsonAsync(response)).GetProperty("properties").GetProperty(idName).GetGuid();
    }

    private static async Task<string[]> PdfWordsAsync(HttpResponseMessage response)
    {
        using var pdf = PdfDocument.Open(await response.Content.ReadAsByteArrayAsync(TestContext.Current.CancellationToken));
        return pdf.GetPages().SelectMany(page => page.GetWords()).Select(word => word.Text).ToArray();
    }

    private static async Task<JsonElement> JsonAsync(HttpResponseMessage response) =>
        JsonDocument.Parse(await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken)).RootElement.Clone();

    private static string?[] ActionNames(JsonElement entity) =>
        entity.GetProperty("actions").EnumerateArray().Select(action => action.GetProperty("name").GetString()).ToArray();

    private static string?[] LinkHrefs(JsonElement entity) =>
        entity.GetProperty("links").EnumerateArray().Select(link => link.GetProperty("href").GetString()).ToArray();

    /// <param name="detailMatches">Whether Typst's error, in the <c>template</c> detail, says what is expected.</param>
    private static async Task<ErrorSnapshot> ErrorAsync(HttpResponseMessage response, Func<string, bool> detailMatches)
    {
        var properties = (await JsonAsync(response)).GetProperty("properties");
        var detail = properties.TryGetProperty("errors", out var errors) && errors.TryGetProperty("template", out var template)
            ? template[0].GetString() ?? string.Empty
            : null;
        return new ErrorSnapshot(response.StatusCode, properties.GetProperty("code").GetString(), detail is not null && detailMatches(detail));
    }

    private sealed record ErrorSnapshot(HttpStatusCode Status, string? Code, bool TemplateErrorMatches);
}
