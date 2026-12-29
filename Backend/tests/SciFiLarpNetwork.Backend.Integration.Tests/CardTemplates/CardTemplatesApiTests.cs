using System.Net;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Hosting;
using SciFiLarpNetwork.Backend.Application.CardTemplates;
using SciFiLarpNetwork.Backend.Tests.Integration.Api;
using UglyToad.PdfPig;

namespace SciFiLarpNetwork.Backend.Tests.Integration.CardTemplates;

[Collection("CardTemplatesApi database")]
public sealed class CardTemplatesApiTests(AdministratorAuthenticationFactory factory) : IAsyncLifetime
{
    private const string TemplatesPath = "/local/api/v1/card-templates";
    private const string PlayersPath = "/local/api/v1/players";
    private const string ItemsPath = "/local/api/v1/items";
    private const string ItemCardsPath = "/local/api/v1/item-cards";
    private const string SubstancesPath = "/local/api/v1/substances";
    private const string SubstanceCardsPath = "/local/api/v1/substance-cards";
    private const string DatapadsPath = "/local/api/v1/datapads";
    private const string DatapadCardsPath = "/local/api/v1/datapad-cards";

    /// <summary>
    /// Passes the upload check, which prints only the sample cards, and stops Typst on any other card, as a template
    /// that breaks on real data would.
    /// </summary>
    private static readonly byte[] SampleOnlyTemplate = Encoding.UTF8.GetBytes(
        $$"""
        #let data = json("cards.json")
        #let samples = ({{string.Join(", ", SampleQrCodes.Select(code => $"\"{code}\""))}})
        #for card in data.cards { if card.qrCode not in samples { panic("not a sample card") } }
        Sample cards only
        """);

    public static TheoryData<string> Kinds => ["character", "item", "ingredient", "substance", "datapad", "access", "plug"];

    public static TheoryData<string, string> SubstanceKinds => new() { { "ingredient", "ingredient" }, { "substance", "toxin" } };

    private static IEnumerable<string> SampleQrCodes =>
        SampleItemCards.Cards.Select(card => card.QrCode)
            .Concat(SampleIngredientCards.Cards.Select(card => card.QrCode))
            .Concat(SampleSubstanceCards.Cards.Select(card => card.QrCode))
            .Concat(SampleDatapadCards.Cards.Select(card => card.QrCode));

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
    public async Task CollectionListsEveryCardKindsTemplate()
    {
        using var client = factory.CreateClient();
        var token = await ReaderTokenAsync(client);

        using var response = await AdministratorAuthenticationFactory.SendAuthorizedAsync(client, HttpMethod.Get, TemplatesPath, token);

        Assert.Equal(
            [
                TemplatePath("character"), TemplatePath("item"), TemplatePath("ingredient"), TemplatePath("substance"),
                TemplatePath("datapad"), TemplatePath("access"), TemplatePath("plug")
            ],
            (await JsonAsync(response)).GetProperty("entities").EnumerateArray().Select(entity => entity.GetProperty("href").GetString()));
    }

    [Theory]
    [InlineData("en", new[] { "Character cards", "Item cards", "Ingredient cards", "Substance cards", "Datapad cards", "Access cards",
        "Hacking plug cards" })]
    [InlineData("it", new[] { "Cartellini dei personaggi", "Cartellini degli oggetti", "Cartellini degli ingredienti",
        "Cartellini delle sostanze", "Cartellini dei datapad", "Tessere di accesso", "Cartellini delle spine di hacking" })]
    public async Task CollectionNamesEachKindInTheRequestLanguage(string language, string[] titles)
    {
        using var client = factory.CreateClient();
        var token = await ReaderTokenAsync(client);
        client.DefaultRequestHeaders.AcceptLanguage.ParseAdd(language);

        using var response = await AdministratorAuthenticationFactory.SendAuthorizedAsync(client, HttpMethod.Get, TemplatesPath, token);

        Assert.Equal(titles,
            (await JsonAsync(response)).GetProperty("entities").EnumerateArray()
            .Select(entity => entity.GetProperty("properties").GetProperty("title").GetString()));
    }

    [Theory]
    [MemberData(nameof(Kinds))]
    public async Task UploadWhenTypstCannotRunReturnsItsStableCode(string kind)
    {
        factory.UseMissingTypst();
        using var client = factory.CreateClient();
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
        factory.UseMissingTypst();
        using var client = factory.CreateClient();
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
    [InlineData("ingredient", "ingredient-cards.typ")]
    [InlineData("substance", "substance-cards.typ")]
    [InlineData("datapad", "datapad-cards.typ")]
    [InlineData("access", "access-cards.typ")]
    [InlineData("plug", "plug-cards.typ")]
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
    [InlineData("ingredient", "// Default substance card template,")]
    [InlineData("substance", "// Default substance card template,")]
    [InlineData("datapad", "// Default datapad card template.")]
    [InlineData("access", "// Default network access card template.")]
    [InlineData("plug", "// Default hacking plug card template.")]
    public async Task DefaultDownloadIsTheKindsBundledTemplate(string kind, string start)
    {
        using var client = factory.CreateClient();
        var token = await ReaderTokenAsync(client);

        using var response = await DownloadAsync(client, token, kind);

        Assert.StartsWith(start, await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken), StringComparison.Ordinal);
    }

    [Trait("Category", "Typst")]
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
    [InlineData("ingredient", "PUT", "")]
    [InlineData("ingredient", "POST", "/preview")]
    [InlineData("ingredient", "POST", "/reset")]
    [InlineData("substance", "PUT", "")]
    [InlineData("substance", "POST", "/preview")]
    [InlineData("substance", "POST", "/reset")]
    [InlineData("datapad", "PUT", "")]
    [InlineData("datapad", "POST", "/preview")]
    [InlineData("datapad", "POST", "/reset")]
    [InlineData("access", "PUT", "")]
    [InlineData("access", "POST", "/preview")]
    [InlineData("access", "POST", "/reset")]
    [InlineData("plug", "PUT", "")]
    [InlineData("plug", "POST", "/preview")]
    [InlineData("plug", "POST", "/reset")]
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

    [Trait("Category", "Typst")]
    [Theory]
    [MemberData(nameof(Kinds))]
    public async Task AdministratorCanResetAnUploadedTemplate(string kind)
    {
        using var client = factory.CreateClient();
        var token = await AdministratorTokenAsync(client);

        using var response = await UploadAsync(client, token, kind, 0, MarkerTemplate(kind));

        Assert.Equal(["upload-card-template", "preview-card-template", "reset-card-template"], ActionNames(await JsonAsync(response)));
    }

    [Trait("Category", "Typst")]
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

    [Trait("Category", "Typst")]
    [Theory]
    [MemberData(nameof(Kinds))]
    public async Task UploadRecordsWhoUploaded(string kind)
    {
        using var client = factory.CreateClient();
        var token = await AdministratorTokenAsync(client);

        using var response = await UploadAsync(client, token, kind, 0, MarkerTemplate(kind));

        Assert.Equal("local-admin", (await JsonAsync(response)).GetProperty("properties").GetProperty("uploadedBy").GetString());
    }

    [Trait("Category", "Typst")]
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

    [Trait("Category", "Typst")]
    [Fact]
    public async Task UploadedTemplatePrintsCharacterCards()
    {
        using var client = factory.CreateClient();
        var token = await AdministratorTokenAsync(client);
        (await UploadAsync(client, token, "character", 0, MarkerTemplate("character"))).EnsureSuccessStatusCode().Dispose();

        using var response = await PrintCharacterAsync(client, token);

        Assert.Equal(["UploadedMarker", "Kira"], await PdfWordsAsync(response));
    }

    [Trait("Category", "Typst")]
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

    [Trait("Category", "Typst")]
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

    [Trait("Category", "Typst")]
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

    [Trait("Category", "Typst")]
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

    [Trait("Category", "Typst")]
    [Fact]
    public async Task ItemUploadLeavesCharacterCardsOnTheDefaultTemplate()
    {
        using var client = factory.CreateClient();
        var token = await AdministratorTokenAsync(client);
        (await UploadAsync(client, token, "item", 0, MarkerTemplate("item"))).EnsureSuccessStatusCode().Dispose();

        using var response = await PrintCharacterAsync(client, token);

        Assert.DoesNotContain("UploadedMarker", await PdfWordsAsync(response));
    }

    [Trait("Category", "Typst")]
    [Fact]
    public async Task CharacterUploadLeavesItemCardsOnTheDefaultTemplate()
    {
        using var client = factory.CreateClient();
        var token = await AdministratorTokenAsync(client);
        (await UploadAsync(client, token, "character", 0, MarkerTemplate("character"))).EnsureSuccessStatusCode().Dispose();

        using var response = await PrintItemAsync(client, token);

        Assert.DoesNotContain("UploadedMarker", await PdfWordsAsync(response));
    }

    [Trait("Category", "Typst")]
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

    [Trait("Category", "Typst")]
    [Theory]
    [MemberData(nameof(SubstanceKinds))]
    public async Task UploadedTemplatePrintsTheKindsCards(string kind, string role)
    {
        using var client = factory.CreateClient();
        var token = await AdministratorTokenAsync(client);
        (await UploadAsync(client, token, kind, 0, MarkerTemplate(kind))).EnsureSuccessStatusCode().Dispose();

        using var response = await PrintSubstanceAsync(client, token, role);

        Assert.Equal(["UploadedMarker", "Sample"], await PdfWordsAsync(response));
    }

    [Trait("Category", "Typst")]
    [Theory]
    [MemberData(nameof(SubstanceKinds))]
    public async Task UploadedTemplatePreviewsTheKindsCards(string kind, string role)
    {
        using var client = factory.CreateClient();
        var token = await AdministratorTokenAsync(client);
        (await UploadAsync(client, token, kind, 0, MarkerTemplate(kind))).EnsureSuccessStatusCode().Dispose();
        var substanceId = await CreateSubstanceAsync(client, token, role);

        using var response = await SendPdfRequestAsync(client, token, SubstanceCardsPath + "/preview",
            new { substanceIds = new[] { substanceId }, copiesPerSubstance = 1 });

        Assert.Equal(["UploadedMarker", "Sample"], await PdfWordsAsync(response));
    }

    [Trait("Category", "Typst")]
    [Theory]
    [MemberData(nameof(SubstanceKinds))]
    public async Task ResetTemplatePrintsTheKindsCardsWithTheDefaultTemplateAgain(string kind, string role)
    {
        using var client = factory.CreateClient();
        var token = await AdministratorTokenAsync(client);
        (await UploadAsync(client, token, kind, 0, MarkerTemplate(kind))).EnsureSuccessStatusCode().Dispose();
        (await ResetAsync(client, token, kind, 1)).EnsureSuccessStatusCode().Dispose();

        using var response = await PrintSubstanceAsync(client, token, role);

        Assert.DoesNotContain("UploadedMarker", await PdfWordsAsync(response));
    }

    [Trait("Category", "Typst")]
    [Theory]
    [InlineData("ingredient", "toxin")]
    [InlineData("substance", "ingredient")]
    [InlineData("item", "toxin")]
    [InlineData("item", "ingredient")]
    public async Task UploadLeavesOtherKindsCardsOnTheDefaultTemplate(string kind, string role)
    {
        using var client = factory.CreateClient();
        var token = await AdministratorTokenAsync(client);
        (await UploadAsync(client, token, kind, 0, MarkerTemplate(kind))).EnsureSuccessStatusCode().Dispose();

        using var response = await PrintSubstanceAsync(client, token, role);

        Assert.DoesNotContain("UploadedMarker", await PdfWordsAsync(response));
    }

    [Trait("Category", "Typst")]
    [Theory]
    [InlineData("ingredient")]
    [InlineData("substance")]
    public async Task UploadLeavesItemCardsOnTheDefaultTemplate(string kind)
    {
        using var client = factory.CreateClient();
        var token = await AdministratorTokenAsync(client);
        (await UploadAsync(client, token, kind, 0, MarkerTemplate(kind))).EnsureSuccessStatusCode().Dispose();

        using var response = await PrintItemAsync(client, token);

        Assert.DoesNotContain("UploadedMarker", await PdfWordsAsync(response));
    }

    [Trait("Category", "Typst")]
    [Theory]
    [MemberData(nameof(SubstanceKinds))]
    public async Task TemplateThatFailsOnRealCardsOfTheKindGivesTheRenderingError(string kind, string role)
    {
        using var client = factory.CreateClient();
        var token = await AdministratorTokenAsync(client);
        (await UploadAsync(client, token, kind, 0, SampleOnlyTemplate)).EnsureSuccessStatusCode().Dispose();

        using var response = await PrintSubstanceAsync(client, token, role);

        Assert.Equal(new ErrorSnapshot(HttpStatusCode.InternalServerError, "errors.cardRenderingFailed", false),
            await ErrorAsync(response, _ => false));
    }

    [Trait("Category", "Typst")]
    [Theory]
    [InlineData("character", new[] { "UploadedMarker", "Nova", "Ardent" })]
    [InlineData("item", new[] { "UploadedMarker", "Field", "medkit" })]
    [InlineData("ingredient", new[] { "UploadedMarker", "Glowmoss", "extract" })]
    [InlineData("substance", new[] { "UploadedMarker", "Stim-heal", "serum" })]
    [InlineData("datapad", new[] { "UploadedMarker", "Captain's", "log" })]
    [InlineData("access", new[] { "UploadedMarker", "Mira", "Okonkwo" })]
    [InlineData("plug", new[] { "UploadedMarker", "Skeleton", "key" })]
    public async Task PreviewPrintsTheSampleCardsWithTheFile(string kind, string[] firstWords)
    {
        using var client = factory.CreateClient();
        var token = await AdministratorTokenAsync(client);

        using var response = await SendPdfRequestAsync(client, token, TemplatePath(kind) + "/preview", new { content = MarkerTemplate(kind) });

        Assert.Equal(firstWords, (await PdfWordsAsync(response))[..3]);
    }

    [Trait("Category", "Typst")]
    [Fact]
    public async Task ItemPreviewPrintsEveryItemSampleCard()
    {
        using var client = factory.CreateClient();
        var token = await AdministratorTokenAsync(client);

        using var response = await SendPdfRequestAsync(client, token, TemplatePath("item") + "/preview", new { content = QrCodeTemplate });

        Assert.Equal(
            ["3f2a9c4e7b1d4e8a9c6b2d5e8f1a3c7b", "8d4b2f6a1c3e4d7f9a0b5c8e2f6d1a4b", "c5e1a7d3b9f24c6e8a0d2b4f6e8c1a3d",
                "e7b3d9f1a5c24e6b8d0f2a4c6e8b1d3f"],
            await PdfWordsAsync(response));
    }

    [Trait("Category", "Typst")]
    [Fact]
    public async Task IngredientPreviewPrintsEveryIngredientSampleCard()
    {
        using var client = factory.CreateClient();
        var token = await AdministratorTokenAsync(client);

        using var response = await SendPdfRequestAsync(client, token, TemplatePath("ingredient") + "/preview", new { content = QrCodeTemplate });

        Assert.Equal(
            ["4a7c1e9b3d5f4a2c8e6b0d9f1a3c5e7b", "9e3b7d1f5a2c4e6b8d0a2c4e6f8b1d3a", "b2d4f6a8c0e24b6d8f0a2c4e6b8d0f2a",
                "d6f8b0d2a4c64e8a0c2e4b6d8f0a2c4e"],
            await PdfWordsAsync(response));
    }

    [Trait("Category", "Typst")]
    [Fact]
    public async Task SubstancePreviewPrintsEverySubstanceSampleCard()
    {
        using var client = factory.CreateClient();
        var token = await AdministratorTokenAsync(client);

        using var response = await SendPdfRequestAsync(client, token, TemplatePath("substance") + "/preview", new { content = QrCodeTemplate });

        Assert.Equal(
            ["1c3e5a7b9d2f4c6e8a0b2d4f6a8c1e3b", "5f7a9c1e3b5d4f6a8c0e2b4d6f8a0c2e", "7b9d1f3a5c7e4b9d1f3a5c7e9b1d3f5a",
                "c0e2a4b6d8f04c2e4a6b8d0f2a4c6e8b"],
            await PdfWordsAsync(response));
    }

    [Trait("Category", "Typst")]
    [Fact]
    public async Task AccessPreviewPrintsEveryAccessSampleCard()
    {
        using var client = factory.CreateClient();
        var token = await AdministratorTokenAsync(client);

        using var response = await SendPdfRequestAsync(client, token, TemplatePath("access") + "/preview",
            new { content = Encoding.UTF8.GetBytes("#let data = json(\"cards.json\")\n#for card in data.cards [#card.accessCode #pagebreak(weak: true)]") });

        Assert.Equal(["K7QM-3XRP-W9TD", "ZZ9Y-8WXV-7UTS", "A2B3-C4D5-E6F7", "HJKM-NPQR-STUV"], await PdfWordsAsync(response));
    }

    [Trait("Category", "Typst")]
    [Fact]
    public async Task PlugPreviewPrintsEveryPlugSampleCard()
    {
        using var client = factory.CreateClient();
        var token = await AdministratorTokenAsync(client);

        using var response = await SendPdfRequestAsync(client, token, TemplatePath("plug") + "/preview",
            new { content = Encoding.UTF8.GetBytes("#let data = json(\"cards.json\")\n#for card in data.cards [#card.code #pagebreak(weak: true)]") });

        Assert.Equal(["K7QM-3XRP-W9TD-H4VN", "ZZ9Y-8WXV-7UTS-6RQP", "A2B3-C4D5-E6F7-G8H9", "HJKM-NPQR-STUV-WXYZ"],
            await PdfWordsAsync(response));
    }

    [Trait("Category", "Typst")]
    [Fact]
    public async Task DatapadPreviewPrintsEveryDatapadSampleCard()
    {
        using var client = factory.CreateClient();
        var token = await AdministratorTokenAsync(client);

        using var response = await SendPdfRequestAsync(client, token, TemplatePath("datapad") + "/preview", new { content = QrCodeTemplate });

        Assert.Equal(
            ["2b4d6f8a0c1e4a3b5d7f9b1c3e5a7d9f", "6e8a0c2b4d1f4e3a5c7b9d1f3a5c7e9b", "a1c3e5b7d9f04b2d4f6a8c0e2b4d6f8a",
                "f0b2d4a6c8e14f3b5d7a9c1e3f5b7d9c"],
            await PdfWordsAsync(response));
    }

    [Trait("Category", "Typst")]
    [Fact]
    public async Task UploadedTemplatePrintsDatapadCards()
    {
        using var client = factory.CreateClient();
        var token = await AdministratorTokenAsync(client);
        (await UploadAsync(client, token, "datapad", 0, MarkerTemplate("datapad"))).EnsureSuccessStatusCode().Dispose();

        using var response = await PrintDatapadAsync(client, token);

        Assert.Equal(["UploadedMarker", "Logbook"], await PdfWordsAsync(response));
    }

    [Trait("Category", "Typst")]
    [Fact]
    public async Task UploadedTemplatePreviewsDatapadCards()
    {
        using var client = factory.CreateClient();
        var token = await AdministratorTokenAsync(client);
        (await UploadAsync(client, token, "datapad", 0, MarkerTemplate("datapad"))).EnsureSuccessStatusCode().Dispose();
        var datapadId = await CreateDatapadAsync(client, token);

        using var response = await SendPdfRequestAsync(client, token, DatapadCardsPath + "/preview",
            new { datapadIds = new[] { datapadId }, copiesPerDatapad = 1 });

        Assert.Equal(["UploadedMarker", "Logbook"], await PdfWordsAsync(response));
    }

    [Trait("Category", "Typst")]
    [Fact]
    public async Task ResetDatapadTemplatePrintsWithTheDefaultTemplateAgain()
    {
        using var client = factory.CreateClient();
        var token = await AdministratorTokenAsync(client);
        (await UploadAsync(client, token, "datapad", 0, MarkerTemplate("datapad"))).EnsureSuccessStatusCode().Dispose();
        (await ResetAsync(client, token, "datapad", 1)).EnsureSuccessStatusCode().Dispose();

        using var response = await PrintDatapadAsync(client, token);

        Assert.DoesNotContain("UploadedMarker", await PdfWordsAsync(response));
    }

    [Trait("Category", "Typst")]
    [Fact]
    public async Task DatapadTemplateThatFailsOnRealCardsGivesTheRenderingError()
    {
        using var client = factory.CreateClient();
        var token = await AdministratorTokenAsync(client);
        (await UploadAsync(client, token, "datapad", 0, SampleOnlyTemplate)).EnsureSuccessStatusCode().Dispose();

        using var response = await PrintDatapadAsync(client, token);

        Assert.Equal(new ErrorSnapshot(HttpStatusCode.InternalServerError, "errors.cardRenderingFailed", false),
            await ErrorAsync(response, _ => false));
    }

    [Trait("Category", "Typst")]
    [Theory]
    [InlineData("character")]
    [InlineData("item")]
    [InlineData("ingredient")]
    [InlineData("substance")]
    public async Task UploadLeavesDatapadCardsOnTheDefaultTemplate(string kind)
    {
        using var client = factory.CreateClient();
        var token = await AdministratorTokenAsync(client);
        (await UploadAsync(client, token, kind, 0, MarkerTemplate(kind))).EnsureSuccessStatusCode().Dispose();

        using var response = await PrintDatapadAsync(client, token);

        Assert.DoesNotContain("UploadedMarker", await PdfWordsAsync(response));
    }

    [Trait("Category", "Typst")]
    [Fact]
    public async Task DatapadUploadLeavesItemCardsOnTheDefaultTemplate()
    {
        using var client = factory.CreateClient();
        var token = await AdministratorTokenAsync(client);
        (await UploadAsync(client, token, "datapad", 0, MarkerTemplate("datapad"))).EnsureSuccessStatusCode().Dispose();

        using var response = await PrintItemAsync(client, token);

        Assert.DoesNotContain("UploadedMarker", await PdfWordsAsync(response));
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

    [Trait("Category", "Typst")]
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

    [Trait("Category", "Typst")]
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
    [InlineData("ingredient", "en", "The file is empty.")]
    [InlineData("ingredient", "it", "Il file è vuoto.")]
    [InlineData("substance", "en", "The file is empty.")]
    [InlineData("substance", "it", "Il file è vuoto.")]
    [InlineData("datapad", "en", "The file is empty.")]
    [InlineData("datapad", "it", "Il file è vuoto.")]
    [InlineData("access", "en", "The file is empty.")]
    [InlineData("access", "it", "Il file è vuoto.")]
    [InlineData("plug", "en", "The file is empty.")]
    [InlineData("plug", "it", "Il file è vuoto.")]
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

    [Trait("Category", "Typst")]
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

    /// <summary>Prints each card's QR code on its own page.</summary>
    private static byte[] QrCodeTemplate => Encoding.UTF8.GetBytes(
        "#let data = json(\"cards.json\")\n#for card in data.cards [#card.qrCode #pagebreak(weak: true)]");

    private static string TemplatePath(string kind) => $"{TemplatesPath}/{kind}";

    /// <summary>A template that prints a marker and each card's name, so a test can tell which template printed.</summary>
    private static byte[] MarkerTemplate(string kind) => Encoding.UTF8.GetBytes(
        $"#let data = json(\"cards.json\")\n#for card in data.cards [UploadedMarker #card.{(kind is "character" or "access" ? "characterName" : "name")} #pagebreak(weak: true)]");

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

    private static async Task<HttpResponseMessage> PrintSubstanceAsync(HttpClient client, string token, string role) =>
        await SendPdfRequestAsync(client, token, SubstanceCardsPath + "/print",
            new { printId = Guid.NewGuid(), substanceIds = new[] { await CreateSubstanceAsync(client, token, role) }, copiesPerSubstance = 1 });

    private static async Task<HttpResponseMessage> PrintDatapadAsync(HttpClient client, string token) =>
        await SendPdfRequestAsync(client, token, DatapadCardsPath + "/print",
            new { printId = Guid.NewGuid(), datapadIds = new[] { await CreateDatapadAsync(client, token) }, copiesPerDatapad = 1 });

    private static async Task<Guid> CreateDatapadAsync(HttpClient client, string token)
    {
        using var datapad = await AdministratorAuthenticationFactory.SendAuthorizedJsonAsync(client, HttpMethod.Post, DatapadsPath, token,
            new { datapadId = Guid.NewGuid(), name = "Logbook", accessCode = "ABC123", hackingDifficulty = 2 });
        return (await JsonAsync(datapad)).GetProperty("properties").GetProperty("datapadId").GetGuid();
    }

    private static async Task<Guid> CreateSubstanceAsync(HttpClient client, string token, string role)
    {
        using var type = await AdministratorAuthenticationFactory.SendAuthorizedJsonAsync(client, HttpMethod.Post,
            "/local/api/v1/substance-types", token, new { name = "Compound", role });
        var typeId = (await JsonAsync(type)).GetProperty("properties").GetProperty("substanceTypeId").GetGuid();
        var rarityId = await CreateCatalogEntryAsync(client, token, "/local/api/v1/rarities", "rarityId");
        using var substance = await AdministratorAuthenticationFactory.SendAuthorizedJsonAsync(client, HttpMethod.Post, SubstancesPath, token,
            new { name = "Sample", substanceTypeId = typeId, rarityId, cost = 5, useMode = "contact", efficacy = 3, recipeLevel = 0 });
        return (await JsonAsync(substance)).GetProperty("properties").GetProperty("substanceId").GetGuid();
    }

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
            new { name = "Medkit", itemTypeId = typeId, rarityId, cost = 25, recipeLevel = 0, makesEmptyDatapad = false });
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
