using System.Net;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using Marten;
using Microsoft.Extensions.DependencyInjection;
using SciFiLarpNetwork.Backend.Application.AccessCards;
using SciFiLarpNetwork.Backend.Application.LarpEvents;
using SciFiLarpNetwork.Backend.Application.Players;
using SciFiLarpNetwork.Backend.Domain.Events.AccessCodeEvents;
using SciFiLarpNetwork.Backend.Tests.Integration.Api;
using SciFiLarpNetwork.Backend.Tests.Integration.Api.Fixtures;
using SciFiLarpNetwork.Backend.Tests.Integration.LarpEvents;

namespace SciFiLarpNetwork.Backend.Tests.Integration.AccessCards;

[Collection("AccessCards database")]
public sealed class AccessCardsApiTests(AdministratorAuthenticationFactory factory) : IAsyncLifetime
{
    private const string EventsPath = "/local/api/v1/events";

    private readonly AccessCardTestData data = new(factory);

    private static CancellationToken Token => AccessCardTestData.Token;

    public async ValueTask InitializeAsync() => await factory.ResetAsync();

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;

    [Fact]
    public async Task AdministratorIsOfferedPrintingAndPreview()
    {
        using var client = factory.CreateClient();
        var token = await AdministratorTokenAsync(client);
        var larpEvent = await data.EventAsync();

        var actions = await EventActionsAsync(client, token, larpEvent);

        Assert.Superset(new HashSet<string?> { "print-access-cards", "preview-access-cards" }, actions);
    }

    [Fact]
    public async Task ClosedEventStillOffersPrinting()
    {
        using var client = factory.CreateClient();
        var token = await AdministratorTokenAsync(client);
        var larpEvent = await data.EventAsync();
        await new LarpEventTestData(factory).CloseAsync(larpEvent);

        var actions = await EventActionsAsync(client, token, larpEvent);

        Assert.Contains("print-access-cards", actions);
    }

    [Fact]
    public async Task ReaderIsOfferedOnlyThePreview()
    {
        using var client = factory.CreateClient();
        var token = await ReaderTokenAsync(client);
        var larpEvent = await data.EventAsync();

        var actions = await EventActionsAsync(client, token, larpEvent);

        Assert.Equal(new { Preview = true, Print = false },
            new { Preview = actions.Contains("preview-access-cards"), Print = actions.Contains("print-access-cards") });
    }

    [Fact]
    public async Task ReaderCannotPrint()
    {
        using var client = factory.CreateClient();
        var token = await ReaderTokenAsync(client);
        var larpEvent = await data.EventAsync();
        var kira = await data.RegisteredAsync(larpEvent);

        using var response = await PrintAsync(client, token, larpEvent, string.Empty, kira.CharacterId);

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Trait("Category", "Typst")]
    [Fact]
    public async Task ReaderPreviewShowsTheSampleCode()
    {
        using var client = factory.CreateClient();
        var token = await ReaderTokenAsync(client);
        var larpEvent = await data.EventAsync();
        var kira = await data.RegisteredAsync(larpEvent);

        using var response = await PrintAsync(client, token, larpEvent, "/preview", kira.CharacterId);

        Assert.Equal([IAccessCardPrintService.SampleCode], AccessCardTestData.CodesIn(await PdfAsync(response)));
    }

    [Trait("Category", "Typst")]
    [Fact]
    public async Task AdministratorPrintGivesAPdfThatIsNeverCached()
    {
        using var client = factory.CreateClient();
        var token = await AdministratorTokenAsync(client);
        var larpEvent = await data.EventAsync();
        var kira = await data.RegisteredAsync(larpEvent);

        using var response = await PrintAsync(client, token, larpEvent, string.Empty, kira.CharacterId);

        Assert.Equal(
            new { Status = HttpStatusCode.OK, MediaType = (string?)"application/pdf", NoStore = true },
            new
            {
                Status = response.StatusCode,
                response.Content.Headers.ContentType?.MediaType,
                NoStore = response.Headers.CacheControl?.NoStore == true
            });
    }

    [Trait("Category", "Typst")]
    [Fact]
    public async Task PrintedCodeSignsInAsTheCharacter()
    {
        using var client = factory.CreateClient();
        var token = await AdministratorTokenAsync(client);
        var larpEvent = await data.EventAsync();
        var kira = await data.RegisteredAsync(larpEvent);
        using var response = await PrintAsync(client, token, larpEvent, string.Empty, kira.CharacterId);
        var code = AccessCardTestData.CodesIn(await PdfAsync(response)).Single();

        var holder = await data.FindAsync(code, AccessCardTestData.Day(0));

        Assert.Equal(kira.CharacterId, holder?.CharacterId);
    }

    [Trait("Category", "Typst")]
    [Fact]
    public async Task PrintIsAttributedToTheAdministrator()
    {
        using var client = factory.CreateClient();
        var token = await AdministratorTokenAsync(client);
        var larpEvent = await data.EventAsync();
        var kira = await data.RegisteredAsync(larpEvent);
        (await PrintAsync(client, token, larpEvent, string.Empty, kira.CharacterId)).Dispose();

        await using var query = factory.Services.GetRequiredService<IDocumentStore>().QuerySession();
        var issued = (await query.Events.QueryAllRawEvents().ToListAsync(Token)).Single(e => e.Data is AccessCodeIssued);

        Assert.Equal((await factory.LoadAccountDocumentsAsync()).Single().Id.ToString("D"), issued.UserName);
    }

    [Trait("Category", "Typst")]
    [Fact]
    public async Task NoResponseAfterPrintingShowsTheCode()
    {
        using var client = factory.CreateClient();
        var token = await AdministratorTokenAsync(client);
        var larpEvent = await data.EventAsync();
        var kira = await data.RegisteredAsync(larpEvent);
        using var print = await PrintAsync(client, token, larpEvent, string.Empty, kira.CharacterId);
        var code = AccessCardTestData.CodesIn(await PdfAsync(print)).Single();

        string[] bodies =
        [
            await GetTextAsync(client, token, $"{EventsPath}/{larpEvent.EventId:D}"),
            await GetTextAsync(client, token, $"{EventsPath}/{larpEvent.EventId:D}/participants"),
            await GetTextAsync(client, token, $"/local/api/v1/characters/{kira.CharacterId:D}")
        ];

        Assert.DoesNotContain(bodies, body =>
            body.Contains(code, StringComparison.OrdinalIgnoreCase) ||
            body.Contains(code.Replace("-", string.Empty, StringComparison.Ordinal), StringComparison.OrdinalIgnoreCase));
    }

    [Trait("Category", "Typst")]
    [Fact]
    public async Task CardShowsTheCharacterTheEventAndTheValidity()
    {
        using var client = factory.CreateClient();
        var token = await AdministratorTokenAsync(client);
        var larpEvent = await data.EventAsync("Kepler", dayCount: 3);
        var kira = await TitledAsync(larpEvent, "Kira", "Captain", 1, 2);

        using var response = await PrintAsync(client, token, larpEvent, "/preview", kira.CharacterId);

        Assert.Superset(
            new HashSet<string> { "Kepler", $"#{kira.Number}", "Captain", "Kira", "Valid:", "2026-05-02", "2026-05-03" },
            new HashSet<string>(AccessCardTestData.Words(await PdfAsync(response))));
    }

    [Trait("Category", "Typst")]
    [Fact]
    public async Task AccessCodeIsPrintedOnlyOnTheBack()
    {
        using var client = factory.CreateClient();
        var token = await AdministratorTokenAsync(client);
        var larpEvent = await data.EventAsync();
        var kira = await data.RegisteredAsync(larpEvent);

        using var response = await PrintAsync(client, token, larpEvent, "/preview", kira.CharacterId);

        Assert.Equal((Front: 0, Back: 1), AccessCardTestData.CodesPerSide(await PdfAsync(response)));
    }

    [Trait("Category", "Typst")]
    [Theory]
    [InlineData("en", new[] { "NETWORK", "ACCESS", "CARD", "Valid:" })]
    [InlineData("it", new[] { "TESSERA", "DI", "ACCESSO", "Valida:", "CODICE" })]
    public async Task CardLabelsAreInTheRequestLanguage(string language, string[] labels)
    {
        using var client = factory.CreateClient();
        var token = await AdministratorTokenAsync(client);
        client.DefaultRequestHeaders.AcceptLanguage.ParseAdd(language);
        var larpEvent = await data.EventAsync();
        var kira = await data.RegisteredAsync(larpEvent);

        using var response = await PrintAsync(client, token, larpEvent, "/preview", kira.CharacterId);

        Assert.Superset(new HashSet<string>(labels), new HashSet<string>(AccessCardTestData.Words(await PdfAsync(response))));
    }

    [Trait("Category", "Typst")]
    [Fact]
    public async Task FourCardsFitOnAPage()
    {
        using var client = factory.CreateClient();
        var token = await AdministratorTokenAsync(client);
        var larpEvent = await data.EventAsync();
        List<Guid> characterIds = [];
        for (var index = 0; index < 5; index++)
        {
            characterIds.Add((await data.RegisteredAsync(larpEvent, $"Pilot {index}")).CharacterId);
        }

        using var response = await PrintAsync(client, token, larpEvent, "/preview", [.. characterIds]);

        Assert.Equal(2, AccessCardTestData.PageCount(await PdfAsync(response)));
    }

    [Theory]
    [InlineData("", "en", "Select at least one character to print.")]
    [InlineData("/preview", "it", "Seleziona almeno un personaggio da stampare.")]
    public async Task EmptySelectionGivesALocalizedError(string suffix, string language, string message)
    {
        using var client = factory.CreateClient();
        var token = await AdministratorTokenAsync(client);
        client.DefaultRequestHeaders.AcceptLanguage.ParseAdd(language);
        var larpEvent = await data.EventAsync();

        using var response = await PrintAsync(client, token, larpEvent, suffix);

        Assert.Equal((HttpStatusCode.BadRequest, "errors.noCharactersSelected", message), await ErrorAsync(response));
    }

    [Fact]
    public async Task UnregisteredCharacterIsAConflict()
    {
        using var client = factory.CreateClient();
        var token = await AdministratorTokenAsync(client);
        var larpEvent = await data.EventAsync();
        var vos = await data.UnregisteredAsync();

        using var response = await PrintAsync(client, token, larpEvent, string.Empty, vos.CharacterId);

        Assert.Equal(HttpStatusCode.Conflict, (await ErrorAsync(response)).Status);
    }

    [Trait("Category", "Typst")]
    [Fact]
    public async Task DatabaseFailureIsAServiceUnavailableError()
    {
        using var client = factory.CreateClient();
        var token = await AdministratorTokenAsync(client);
        var larpEvent = await data.EventAsync();
        var kira = await data.RegisteredAsync(larpEvent);
        factory.NextCommit.FailNextSaveOf<AccessCodeIssued>(DatabaseFailures.Refusal());

        using var response = await PrintAsync(client, token, larpEvent, string.Empty, kira.CharacterId);

        var (status, code, _) = await ErrorAsync(response);

        Assert.Equal((HttpStatusCode.ServiceUnavailable, "errors.accessCardsNotSaved"), (status, code));
    }

    [Trait("Category", "Typst")]
    [Fact]
    public async Task ConnectionLostDuringTheSaveIsAnUnexplainedServerError()
    {
        using var client = factory.CreateClient();
        var token = await AdministratorTokenAsync(client);
        var larpEvent = await data.EventAsync();
        var kira = await data.RegisteredAsync(larpEvent);
        factory.NextCommit.FailNextSaveOf<AccessCodeIssued>(DatabaseFailures.LostConnection());

        using var response = await PrintAsync(client, token, larpEvent, string.Empty, kira.CharacterId);

        var (status, code, _) = await ErrorAsync(response);

        Assert.Equal((HttpStatusCode.InternalServerError, "errors.internalServerError"), (status, code));
    }

    [Fact]
    public async Task UnknownEventIsNotFound()
    {
        using var client = factory.CreateClient();
        var token = await AdministratorTokenAsync(client);

        using var response = await PostAsync(client, token, $"{EventsPath}/{Guid.NewGuid():D}/access-cards", [Guid.NewGuid()]);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task MissingCharacterListIsAValidationError()
    {
        using var client = factory.CreateClient();
        var token = await AdministratorTokenAsync(client);
        var larpEvent = await data.EventAsync();

        using var response = await AdministratorAuthenticationFactory.SendAuthorizedJsonAsync(client, HttpMethod.Post,
            $"{EventsPath}/{larpEvent.EventId:D}/access-cards", token, new { });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    private async Task<CharacterSummary> TitledAsync(LarpEventSummary larpEvent, string name, string title, params int[] dayIndexes)
    {
        var character = await data.UnregisteredAsync(name);
        var characters = factory.Services.GetRequiredService<ICharacterService>();
        var current = (await characters.GetCharacterAsync(character.CharacterId, Token))!;
        var titled = (await characters.UpdateCharacterAsync(character.CharacterId, current.Version,
            Players.CharacterDefinitions.From(current) with { Title = title }, Token)).Value!;
        await data.RegisterAsync(larpEvent, titled, dayIndexes);
        return titled;
    }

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

    private static async Task<HashSet<string?>> EventActionsAsync(HttpClient client, string token, LarpEventSummary larpEvent)
    {
        using var response = await AdministratorAuthenticationFactory.SendAuthorizedAsync(client, HttpMethod.Get,
            $"{EventsPath}/{larpEvent.EventId:D}", token);
        var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync(Token)).RootElement;
        return [.. json.GetProperty("actions").EnumerateArray().Select(action => action.GetProperty("name").GetString())];
    }

    private static Task<HttpResponseMessage> PrintAsync(HttpClient client, string token, LarpEventSummary larpEvent, string suffix,
        params Guid[] characterIds) =>
        PostAsync(client, token, $"{EventsPath}/{larpEvent.EventId:D}/access-cards{suffix}", characterIds);

    private static async Task<HttpResponseMessage> PostAsync(HttpClient client, string token, string path, Guid[] characterIds)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, path)
        {
            Content = new StringContent(JsonSerializer.Serialize(new { characterIds }), Encoding.UTF8, "application/json")
        };
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        request.Headers.Accept.ParseAdd("application/pdf");
        request.Headers.Accept.ParseAdd("application/vnd.siren+json");
        return await client.SendAsync(request, Token);
    }

    private static async Task<string> GetTextAsync(HttpClient client, string token, string path)
    {
        using var response = await AdministratorAuthenticationFactory.SendAuthorizedAsync(client, HttpMethod.Get, path, token);
        return await response.Content.ReadAsStringAsync(Token);
    }

    private static async Task<byte[]> PdfAsync(HttpResponseMessage response) => await response.Content.ReadAsByteArrayAsync(Token);

    private static async Task<(HttpStatusCode Status, string? Code, string? Message)> ErrorAsync(HttpResponseMessage response)
    {
        var properties = JsonDocument.Parse(await response.Content.ReadAsStringAsync(Token)).RootElement.GetProperty("properties");
        return (response.StatusCode, properties.GetProperty("code").GetString(), properties.GetProperty("detail").GetString());
    }
}
