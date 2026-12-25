using System.Net;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using SciFiLarpNetwork.Backend.Tests.Integration.Api;
using SciFiLarpNetwork.Backend.Tests.Integration.Copies;
using SciFiLarpNetwork.Backend.Tests.Integration.Items;
using SciFiLarpNetwork.Common.Siren;
using UglyToad.PdfPig;

namespace SciFiLarpNetwork.Backend.Tests.Integration.Substances;

[Collection("Substances database")]
public sealed class SubstancesApiTests(AdministratorAuthenticationFactory factory) : IAsyncLifetime
{
    private const string SubstancesPath = "/local/api/v1/substances";
    private const string TypesPath = "/local/api/v1/substance-types";
    private const string RaritiesPath = "/local/api/v1/rarities";
    private const string CardsPath = "/local/api/v1/substance-cards";

    private static CancellationToken Token => SubstanceTestData.Token;

    public async ValueTask InitializeAsync() => await factory.ResetAsync();

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;

    [Fact]
    public async Task VersionRootAdvertisesSubstancesToReaders()
    {
        using var client = factory.CreateClient();
        var token = await ReaderTokenAsync(client);

        using var response = await AdministratorAuthenticationFactory.SendAuthorizedAsync(client, HttpMethod.Get, "/local/api/v1", token);

        Assert.Contains(SubstancesPath, Hrefs(await JsonAsync(response), "links"));
    }

    [Fact]
    public async Task AnonymousRequestCannotListSubstances()
    {
        using var client = factory.CreateClient();

        using var response = await client.GetAsync(SubstancesPath, Token);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task ReaderSeesOnlyTheSearchAndPreviewActions()
    {
        using var client = factory.CreateClient();
        var token = await ReaderTokenAsync(client);

        using var response = await AdministratorAuthenticationFactory.SendAuthorizedAsync(client, HttpMethod.Get, SubstancesPath, token);

        Assert.Equal(["search-substances", "preview-substance-cards"], ActionNames(await JsonAsync(response)));
    }

    [Fact]
    public async Task AdministratorSeesTheWriteActions()
    {
        using var client = factory.CreateClient();
        var token = await AdministratorTokenAsync(client);

        using var response = await AdministratorAuthenticationFactory.SendAuthorizedAsync(client, HttpMethod.Get, SubstancesPath, token);

        Assert.Equal(
            [
                "search-substances", "preview-substance-cards", "create-substance", "print-substance-cards",
                "reprint-substance-cards", "reprint-substance-print"
            ],
            ActionNames(await JsonAsync(response)));
    }

    [Fact]
    public async Task TypeListOffersEveryRole()
    {
        using var client = factory.CreateClient();
        var token = await AdministratorTokenAsync(client);

        using var response = await AdministratorAuthenticationFactory.SendAuthorizedAsync(client, HttpMethod.Get, TypesPath, token);

        Assert.Equal(["ingredient", "medicine", "toxin", "drug"],
            Property(await JsonAsync(response), "roles").EnumerateArray().Select(role => role.GetString()));
    }

    [Fact]
    public async Task ReaderCannotCreateSubstanceTypes()
    {
        using var client = factory.CreateClient();
        var token = await ReaderTokenAsync(client);

        using var response = await AdministratorAuthenticationFactory.SendAuthorizedJsonAsync(client, HttpMethod.Post, TypesPath, token,
            new { name = "Stim", role = "drug" });

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task UnknownRoleIsABadRequest()
    {
        using var client = factory.CreateClient();
        var token = await AdministratorTokenAsync(client);

        using var response = await AdministratorAuthenticationFactory.SendAuthorizedJsonAsync(client, HttpMethod.Post, TypesPath, token,
            new { name = "Stim", role = "potion" });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task AdministratorCreatesASubstance()
    {
        using var client = factory.CreateClient();
        var token = await AdministratorTokenAsync(client);

        using var response = await CreateSubstanceAsync(client, token, "Antidote", "medicine");
        var substance = await JsonAsync(response);

        Assert.Equal((HttpStatusCode.Created, "Antidote", "medicine", "contact"),
            (response.StatusCode, Property(substance, "name").GetString(), Property(substance, "role").GetString(),
                Property(substance, "useMode").GetString()));
    }

    [Fact]
    public async Task MedicineOffersTheRecipeAction()
    {
        using var client = factory.CreateClient();
        var token = await AdministratorTokenAsync(client);

        using var response = await CreateSubstanceAsync(client, token, "Antidote", "medicine");

        Assert.Equal(["update-substance", "archive-substance", "set-substance-image", "add-substance-ingredient"],
            ActionNames(await JsonAsync(response)));
    }

    [Fact]
    public async Task IngredientOffersNoRecipeAction()
    {
        using var client = factory.CreateClient();
        var token = await AdministratorTokenAsync(client);

        using var response = await CreateSubstanceAsync(client, token, "Salt", "ingredient");

        Assert.Equal(["update-substance", "archive-substance", "set-substance-image"], ActionNames(await JsonAsync(response)));
    }

    [Fact]
    public async Task IngredientIsOfferedQuantityAndRemovalActions()
    {
        using var client = factory.CreateClient();
        var token = await AdministratorTokenAsync(client);
        var saltId = await SubstanceIdAsync(client, token, "Salt", "ingredient");

        using var response = await CreateSubstanceAsync(client, token, "Antidote", "medicine", [new { substanceId = saltId, quantity = 2 }]);

        Assert.Equal(["change-ingredient-quantity", "remove-substance-ingredient"],
            ActionNames((await JsonAsync(response)).GetProperty("entities")[0]));
    }

    [Fact]
    public async Task DuplicateRecipeReturnsAStableConflictCode()
    {
        using var client = factory.CreateClient();
        var token = await AdministratorTokenAsync(client);
        var saltId = await SubstanceIdAsync(client, token, "Salt", "ingredient");
        (await CreateSubstanceAsync(client, token, "Antidote", "medicine", [new { substanceId = saltId, quantity = 2 }])).Dispose();

        using var response = await CreateSubstanceAsync(client, token, "Poison", "toxin", [new { substanceId = saltId, quantity = 2 }]);

        Assert.Equal((HttpStatusCode.Conflict, "errors.duplicateSubstanceRecipe"), await ErrorAsync(response));
    }

    [Fact]
    public async Task NonIngredientInARecipeReturnsAStableCode()
    {
        using var client = factory.CreateClient();
        var token = await AdministratorTokenAsync(client);
        var serumId = await SubstanceIdAsync(client, token, "Serum", "medicine");

        using var response = await CreateSubstanceAsync(client, token, "Antidote", "medicine", [new { substanceId = serumId, quantity = 1 }]);

        Assert.Equal((HttpStatusCode.BadRequest, "errors.notAnIngredient"), await ErrorAsync(response));
    }

    [Fact]
    public async Task InvalidEfficacyReturnsItsCode()
    {
        using var client = factory.CreateClient();
        var token = await AdministratorTokenAsync(client);

        using var response = await CreateSubstanceAsync(client, token, "Antidote", "medicine", efficacy: 1000);

        Assert.Equal((HttpStatusCode.BadRequest, "errors.invalidEfficacy"), await ErrorAsync(response));
    }

    [Fact]
    public async Task InvalidRecipeLevelReturnsItsCode()
    {
        using var client = factory.CreateClient();
        var token = await AdministratorTokenAsync(client);

        using var response = await CreateSubstanceAsync(client, token, "Antidote", "medicine", recipeLevel: 100);

        Assert.Equal((HttpStatusCode.BadRequest, "errors.invalidRecipeLevel"), await ErrorAsync(response));
    }

    [Fact]
    public async Task SearchFiltersTheList()
    {
        using var client = factory.CreateClient();
        var token = await AdministratorTokenAsync(client);
        await SubstanceIdAsync(client, token, "Antidote", "medicine");
        await SubstanceIdAsync(client, token, "Poison", "toxin");

        using var response = await AdministratorAuthenticationFactory.SendAuthorizedAsync(client, HttpMethod.Get,
            $"{SubstancesPath}?search=pois", token);

        Assert.Equal(["Poison"], EntityNames(await JsonAsync(response)));
    }

    [Fact]
    public async Task RoleFilterIsKeptInThePageLinks()
    {
        using var client = factory.CreateClient();
        var token = await AdministratorTokenAsync(client);
        await SubstanceIdAsync(client, token, "Antidote", "medicine");
        await SubstanceIdAsync(client, token, "Salt", "ingredient");

        using var response = await AdministratorAuthenticationFactory.SendAuthorizedAsync(client, HttpMethod.Get,
            $"{SubstancesPath}?role=ingredient", token);
        var page = await JsonAsync(response);

        Assert.Equal(("Salt", $"{SubstancesPath}?role=ingredient"),
            (string.Join(',', EntityNames(page)), Hrefs(page, "links").First()));
    }

    [Fact]
    public async Task ReaderCannotPrint()
    {
        using var client = factory.CreateClient();
        var (token, substanceId) = await ReaderTokenAfterSubstanceAsync(client);

        using var response = await PdfRequestAsync(client, token, "print",
            new { printId = Guid.NewGuid(), substanceIds = new[] { substanceId }, copiesPerSubstance = 1 });

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Trait("Category", "Typst")]
    [Fact]
    public async Task ReaderCanPreviewCardsAsPdf()
    {
        using var client = factory.CreateClient();
        var (token, substanceId) = await ReaderTokenAfterSubstanceAsync(client);

        using var response = await PdfRequestAsync(client, token, "preview", new { substanceIds = new[] { substanceId }, copiesPerSubstance = 1 });

        Assert.Equal((HttpStatusCode.OK, "application/pdf"), (response.StatusCode, response.Content.Headers.ContentType?.MediaType));
    }

    [Trait("Category", "Typst")]
    [Theory]
    [InlineData("ingredient", "INGREDIENT")]
    [InlineData("medicine", "SUBSTANCE")]
    [InlineData("toxin", "SUBSTANCE")]
    [InlineData("drug", "SUBSTANCE")]
    public async Task CardHidesItsNameRoleTypeAndEffectOnTheOutside(string role, string cardKind)
    {
        using var client = factory.CreateClient();
        var token = await AdministratorTokenAsync(client);
        var substanceId = await SubstanceIdAsync(client, token, "Antidote", role);

        using var response = await PdfRequestAsync(client, token, "print",
            new { printId = Guid.NewGuid(), substanceIds = new[] { substanceId }, copiesPerSubstance = 1 });
        var card = await FoldedCard.ReadAsync(response);

        Assert.Equal(($"CODE {await PrintedCodeAsync(client, token, substanceId)} Description: A clear liquid.", $"{cardKind} Contact"),
            (card.Back, card.Front));
    }

    [Trait("Category", "Typst")]
    [Theory]
    [InlineData("ingredient", "Ingredient")]
    [InlineData("medicine", "Medicine")]
    [InlineData("toxin", "Toxin")]
    [InlineData("drug", "Drug")]
    public async Task CardHasTheNameWithTheRoleAndTheEffectOnTheTwoInsidePages(string role, string printedRole)
    {
        using var client = factory.CreateClient();
        var token = await AdministratorTokenAsync(client);
        var substanceId = await SubstanceIdAsync(client, token, "Antidote", role);

        using var response = await PdfRequestAsync(client, token, "print",
            new { printId = Guid.NewGuid(), substanceIds = new[] { substanceId }, copiesPerSubstance = 1 });
        var card = await FoldedCard.ReadAsync(response);

        Assert.Equal(
            ($"Antidote {printedRole}", "TYPE ANTIDOTE Effect: Heals two wounds. Efficacy: 7 Expires: 2027-05-01"),
            (card.NamePage, card.EffectPage));
    }

    [Trait("Category", "Typst")]
    [Fact]
    public async Task ReprintedCardHasTheSameCode()
    {
        using var client = factory.CreateClient();
        var token = await AdministratorTokenAsync(client);
        var substanceId = await SubstanceIdAsync(client, token, "Antidote", "medicine");
        var printId = Guid.NewGuid();
        using var first = await PdfRequestAsync(client, token, "print",
            new { printId, substanceIds = new[] { substanceId }, copiesPerSubstance = 1 });

        using var second = await PdfRequestAsync(client, token, "reprint-print", new { printId });

        Assert.Equal((await FoldedCard.ReadAsync(first)).Back, (await FoldedCard.ReadAsync(second)).Back);
    }

    [Trait("Category", "Typst")]
    [Theory]
    [InlineData("ingredient", "INGREDIENTE", "Ingrediente")]
    [InlineData("medicine", "SOSTANZA", "Medicinale")]
    public async Task ItalianCardsUseItalianLabelsRolesAndUseModes(string role, string cardKind, string printedRole)
    {
        using var client = factory.CreateClient();
        var token = await AdministratorTokenAsync(client);
        var antidoteId = await SubstanceIdAsync(client, token, "Antidote", role);

        using var response = await PdfRequestAsync(client, token, "preview",
            new { substanceIds = new[] { antidoteId }, copiesPerSubstance = 1 }, "it");
        var card = await FoldedCard.ReadAsync(response);

        Assert.Equal(
            ("CODICE 2222-2222-2222 Descrizione: A clear liquid.", $"{cardKind} Contatto", $"Antidote {printedRole}",
                "TYPE ANTIDOTE Effetto: Heals two wounds. Efficacia: 7 Scadenza: 2027-05-01"),
            (card.Back, card.Front, card.NamePage, card.EffectPage));
    }

    [Trait("Category", "Typst")]
    [Theory]
    [InlineData(4, 2)]
    [InlineData(5, 4)]
    public async Task PrintedPdfHasAnOutsideAndAnInsidePagePerFourCards(int copies, int pages)
    {
        using var client = factory.CreateClient();
        var token = await AdministratorTokenAsync(client);
        var antidoteId = await SubstanceIdAsync(client, token, "Antidote", "medicine");

        using var response = await PdfRequestAsync(client, token, "print",
            new { printId = Guid.NewGuid(), substanceIds = new[] { antidoteId }, copiesPerSubstance = copies });

        using var pdf = PdfDocument.Open(await response.Content.ReadAsByteArrayAsync(Token));
        Assert.Equal(pages, pdf.NumberOfPages);
    }

    [Trait("Category", "Typst")]
    [Theory]
    [InlineData("ingredient", "ingredient-cards.pdf")]
    [InlineData("toxin", "substance-cards.pdf")]
    public async Task PdfIsNamedAfterItsCard(string role, string fileName)
    {
        using var client = factory.CreateClient();
        var token = await AdministratorTokenAsync(client);
        var substanceId = await SubstanceIdAsync(client, token, "Sample", role);

        using var response = await PdfRequestAsync(client, token, "preview", new { substanceIds = new[] { substanceId }, copiesPerSubstance = 1 });

        Assert.Equal(fileName, response.Content.Headers.ContentDisposition?.FileName);
    }

    [Fact]
    public async Task MixedSelectionReturnsAStableCode()
    {
        using var client = factory.CreateClient();
        var token = await AdministratorTokenAsync(client);
        var saltId = await SubstanceIdAsync(client, token, "Salt", "ingredient");
        var antidoteId = await SubstanceIdAsync(client, token, "Antidote", "medicine");

        using var response = await PdfRequestAsync(client, token, "preview",
            new { substanceIds = new[] { saltId, antidoteId }, copiesPerSubstance = 1 });

        Assert.Equal((HttpStatusCode.BadRequest, "errors.mixedCardKinds"), await ErrorAsync(response));
    }

    [Fact]
    public async Task UnknownSubstancesAreListedInTheError()
    {
        using var client = factory.CreateClient();
        var token = await AdministratorTokenAsync(client);
        var unknown = Guid.NewGuid();

        using var response = await PdfRequestAsync(client, token, "preview", new { substanceIds = new[] { unknown }, copiesPerSubstance = 1 });

        Assert.Equal([unknown.ToString("D")], (await JsonAsync(response)).GetProperty("properties").GetProperty("errors")
            .GetProperty("substanceIds").EnumerateArray().Select(id => id.GetString()));
    }

    [Fact]
    public async Task CopiesCanBeDeactivatedThroughTheApi()
    {
        using var client = factory.CreateClient();
        var token = await AdministratorTokenAsync(client);
        var antidoteId = await SubstanceIdAsync(client, token, "Antidote", "medicine");
        (await PdfRequestAsync(client, token, "print",
            new { printId = Guid.NewGuid(), substanceIds = new[] { antidoteId }, copiesPerSubstance = 1 })).Dispose();
        using var copies = await AdministratorAuthenticationFactory.SendAuthorizedAsync(client, HttpMethod.Get,
            $"{SubstancesPath}/{antidoteId:D}/copies", token);
        var deactivate = (await JsonAsync(copies)).GetProperty("entities")[0].GetProperty("actions")[0].GetProperty("href").GetString()!;

        using var response = await AdministratorAuthenticationFactory.SendAuthorizedAsync(client, HttpMethod.Post, deactivate, token);

        Assert.False(Property(await JsonAsync(response), "isActive").GetBoolean());
    }

    [Trait("Category", "Typst")]
    [Fact]
    public async Task WholePrintIsReprintedAsPdf()
    {
        using var client = factory.CreateClient();
        var token = await AdministratorTokenAsync(client);
        var antidoteId = await SubstanceIdAsync(client, token, "Antidote", "medicine");
        var printId = Guid.NewGuid();
        (await PdfRequestAsync(client, token, "print", new { printId, substanceIds = new[] { antidoteId }, copiesPerSubstance = 1 })).Dispose();

        using var response = await PdfRequestAsync(client, token, "reprint-print", new { printId });

        Assert.Equal((HttpStatusCode.OK, "application/pdf"), (response.StatusCode, response.Content.Headers.ContentType?.MediaType));
    }

    [Fact]
    public async Task UnknownCopyIsNotFound()
    {
        using var client = factory.CreateClient();
        var token = await AdministratorTokenAsync(client);

        using var response = await AdministratorAuthenticationFactory.SendAuthorizedAsync(client, HttpMethod.Get,
            $"/local/api/v1/substance-copies/{Guid.NewGuid():D}", token);

        Assert.Equal((HttpStatusCode.NotFound, "errors.notFound"), await ErrorAsync(response));
    }

    [Theory]
    [InlineData("POST", "substance-cards/reprint")]
    [InlineData("POST", "substance-cards/reprint-print")]
    [InlineData("POST", "substance-copies/{copy}/deactivate")]
    [InlineData("POST", "substance-copies/{copy}/reactivate")]
    [InlineData("POST", "substances/{substance}/ingredients")]
    [InlineData("PUT", "substances/{substance}/ingredients/{copy}")]
    [InlineData("DELETE", "substances/{substance}/ingredients/{copy}")]
    [InlineData("PUT", "substances/{substance}/image")]
    [InlineData("DELETE", "substances/{substance}/image")]
    [InlineData("POST", "substances/{substance}/archive")]
    [InlineData("PUT", "substances/{substance}")]
    [InlineData("PUT", "substance-types/{copy}")]
    public async Task ReaderCannotChangeSubstancesOrCopies(string method, string path)
    {
        using var client = factory.CreateClient();
        var (token, substanceId) = await ReaderTokenAfterSubstanceAsync(client);
        var href = "/local/api/v1/" + path.Replace("{substance}", substanceId.ToString("D"), StringComparison.Ordinal)
            .Replace("{copy}", Guid.NewGuid().ToString("D"), StringComparison.Ordinal);

        using var response = await AdministratorAuthenticationFactory.SendAuthorizedJsonAsync(client, new HttpMethod(method), href, token,
            new { version = 1 });

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task SubstanceImageIsServedWithItsTypeAndNoSniffing()
    {
        using var client = factory.CreateClient();
        var token = await AdministratorTokenAsync(client);
        var antidoteId = await SubstanceIdAsync(client, token, "Antidote", "medicine");
        using var set = await AdministratorAuthenticationFactory.SendAuthorizedJsonAsync(client, HttpMethod.Put,
            $"{SubstancesPath}/{antidoteId:D}/image", token, new { version = 1, content = ItemTestImages.Png() });
        var imageHref = Hrefs(await JsonAsync(set), "links").Single(href => href!.Contains("substance-images", StringComparison.Ordinal))!;

        using var response = await AdministratorAuthenticationFactory.SendAuthorizedAsync(client, HttpMethod.Get, imageHref, token);

        Assert.Equal(("image/png", "nosniff"),
            (response.Content.Headers.ContentType?.MediaType, string.Join(',', response.Headers.GetValues("X-Content-Type-Options"))));
    }

    private async Task<string> AdministratorTokenAsync(HttpClient client)
    {
        await factory.BootstrapAdministratorAsync();
        return await AdministratorAuthenticationFactory.SignInAsync(client, "local-admin-password-1");
    }

    /// <summary>Creates the reader, then a substance as the administrator, and signs in as the reader.</summary>
    private async Task<(string Token, Guid SubstanceId)> ReaderTokenAfterSubstanceAsync(HttpClient client)
    {
        await factory.CreateReaderAccountAsync(client);
        var substanceId = await SubstanceIdAsync(client,
            await AdministratorAuthenticationFactory.SignInAsync(client, "local-admin-password-1"), "Antidote", "medicine");
        return (await AdministratorAuthenticationFactory.SignInReaderAsync(client), substanceId);
    }

    private async Task<string> ReaderTokenAsync(HttpClient client)
    {
        await factory.CreateReaderAccountAsync(client);
        return await AdministratorAuthenticationFactory.SignInReaderAsync(client);
    }

    private static async Task<Guid> CreateIdAsync(HttpClient client, string token, string path, object body, string idName)
    {
        using var response = await AdministratorAuthenticationFactory.SendAuthorizedJsonAsync(client, HttpMethod.Post, path, token, body);
        response.EnsureSuccessStatusCode();
        return Property(await JsonAsync(response), idName).GetGuid();
    }

    private static async Task<HttpResponseMessage> CreateSubstanceAsync(HttpClient client, string token, string name, string role,
        object[]? ingredients = null, int efficacy = 7, int recipeLevel = 0)
    {
        var typeId = await CreateIdAsync(client, token, TypesPath, new { name = $"Type {name}", role }, "substanceTypeId");
        var rarityId = await CreateIdAsync(client, token, RaritiesPath, new { name = $"Rarity {name}" }, "rarityId");
        return await AdministratorAuthenticationFactory.SendAuthorizedJsonAsync(client, HttpMethod.Post, SubstancesPath, token, new
        {
            name,
            substanceTypeId = typeId,
            rarityId,
            description = "A clear liquid.",
            effect = "Heals two wounds.",
            cost = 25,
            expiresOn = "2027-05-01",
            useMode = "contact",
            efficacy,
            recipeLevel,
            ingredients
        });
    }

    private static async Task<Guid> SubstanceIdAsync(HttpClient client, string token, string name, string role,
        object[]? ingredients = null)
    {
        using var response = await CreateSubstanceAsync(client, token, name, role, ingredients);
        response.EnsureSuccessStatusCode();
        return Property(await JsonAsync(response), "substanceId").GetGuid();
    }

    private static async Task<HttpResponseMessage> PdfRequestAsync(HttpClient client, string token, string action, object body,
        string language = "en")
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, $"{CardsPath}/{action}")
        {
            Content = new StringContent(JsonSerializer.Serialize(body), Encoding.UTF8, "application/json")
        };
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        request.Headers.Accept.ParseAdd("application/pdf");
        request.Headers.Accept.ParseAdd(SirenMediaTypes.Json);
        request.Headers.AcceptLanguage.ParseAdd(language);
        return await client.SendAsync(request, Token);
    }

    /// <summary>The code to type of the substance's only copy.</summary>
    private async Task<string> PrintedCodeAsync(HttpClient client, string token, Guid substanceId)
    {
        using var copies = await AdministratorAuthenticationFactory.SendAuthorizedAsync(client, HttpMethod.Get,
            $"{SubstancesPath}/{substanceId:D}/copies", token);
        var qrCode = Property((await JsonAsync(copies)).GetProperty("entities")[0], "qrCode").GetString()!;
        return await PrintedCodes.OfAsync(factory, qrCode);
    }

    private static async Task<JsonElement> JsonAsync(HttpResponseMessage response) =>
        JsonDocument.Parse(await response.Content.ReadAsStringAsync(Token)).RootElement.Clone();

    private static JsonElement Property(JsonElement entity, string name) => entity.GetProperty("properties").GetProperty(name);

    private static async Task<(HttpStatusCode, string?)> ErrorAsync(HttpResponseMessage response) =>
        (response.StatusCode, Property(await JsonAsync(response), "code").GetString());

    private static string?[] ActionNames(JsonElement entity) =>
        entity.TryGetProperty("actions", out var actions) ? [.. actions.EnumerateArray().Select(action => action.GetProperty("name").GetString())] : [];

    private static string?[] EntityNames(JsonElement entity) =>
        [.. entity.GetProperty("entities").EnumerateArray().Select(item => item.GetProperty("properties").GetProperty("name").GetString())];

    private static IEnumerable<string?> Hrefs(JsonElement entity, string member) =>
        entity.GetProperty(member).EnumerateArray().Select(link => link.GetProperty("href").GetString());
}
