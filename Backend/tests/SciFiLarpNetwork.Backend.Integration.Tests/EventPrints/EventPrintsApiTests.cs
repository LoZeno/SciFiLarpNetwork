using System.Net;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using SciFiLarpNetwork.Backend.Domain.Copies;
using SciFiLarpNetwork.Backend.Domain.EventPrints;
using SciFiLarpNetwork.Backend.Tests.Integration.Api;
using SciFiLarpNetwork.Common.Siren;

namespace SciFiLarpNetwork.Backend.Tests.Integration.EventPrints;

[Collection("Backend database integration")]
public sealed class EventPrintsApiTests(AdministratorAuthenticationFactory factory) : IAsyncLifetime
{
    private const string EventsPath = "/local/api/v1/events";

    private readonly EventPrintTestData data = new(factory);

    private static CancellationToken Token => EventPrintTestData.Token;

    public async ValueTask InitializeAsync() => await factory.ResetAsync();

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;

    [Fact]
    public async Task DiscoveryLinksToEventPrintingThroughTheEventList()
    {
        using var client = factory.CreateClient();
        var token = await AdministratorTokenAsync(client);

        using var response = await GetAsync(client, token, "/local/api/v1");

        Assert.Equal(EventsPath, (await ReadAsync(response)).LinkHref(SirenRelations.EventPrints));
    }

    [Fact]
    public async Task EventLinksToItsPrintList()
    {
        using var client = factory.CreateClient();
        var token = await AdministratorTokenAsync(client);
        var larpEvent = await data.EventAsync();

        using var response = await GetAsync(client, token, $"{EventsPath}/{larpEvent.EventId:D}");

        Assert.Equal(PrintListPath(larpEvent.EventId), (await ReadAsync(response)).LinkHref(SirenRelations.EventPrintList));
    }

    [Fact]
    public async Task EveryEventOfTheListLinksToItsPrintList()
    {
        using var client = factory.CreateClient();
        var token = await AdministratorTokenAsync(client);
        var larpEvent = await data.EventAsync();

        using var response = await GetAsync(client, token, EventsPath);

        var item = (await ReadAsync(response)).Root.GetProperty("entities").EnumerateArray().Single();
        Assert.Equal(PrintListPath(larpEvent.EventId), new SirenDocument(item).LinkHref(SirenRelations.EventPrintList));
    }

    [Fact]
    public async Task AdministratorGetsEveryActionOnAnOpenEvent()
    {
        using var client = factory.CreateClient();
        var token = await AdministratorTokenAsync(client);
        var larpEvent = await data.EventAsync();

        using var response = await GetAsync(client, token, PrintListPath(larpEvent.EventId));

        Assert.Equal("preview-event-print,print-event-print,set-print-entry,remove-print-entry",
            string.Join(",", (await ReadAsync(response)).ActionNames()));
    }

    [Fact]
    public async Task AdministratorCanOnlyPreviewAndPrintOnAClosedEvent()
    {
        using var client = factory.CreateClient();
        var token = await AdministratorTokenAsync(client);
        var larpEvent = await data.Events.CloseAsync(await data.EventAsync());

        using var response = await GetAsync(client, token, PrintListPath(larpEvent.EventId));

        Assert.Equal("preview-event-print,print-event-print", string.Join(",", (await ReadAsync(response)).ActionNames()));
    }

    [Fact]
    public async Task ReaderCanOnlyPreview()
    {
        using var client = factory.CreateClient();
        var larpEvent = await data.EventAsync();
        var token = await ReaderTokenAsync(client);

        using var response = await GetAsync(client, token, PrintListPath(larpEvent.EventId));

        Assert.Equal("preview-event-print", string.Join(",", (await ReadAsync(response)).ActionNames()));
    }

    [Fact]
    public async Task ReaderCannotChangeTheListOrPrint()
    {
        using var client = factory.CreateClient();
        var larpEvent = await data.EventAsync();
        var itemId = await data.ItemAsync();
        await data.SetAsync(larpEvent, CopySubjectKind.Item, itemId, 1);
        var token = await ReaderTokenAsync(client);

        using var set = await PostAsync(client, token, PrintListPath(larpEvent.EventId), new { kind = "item", subjectId = itemId, copies = 2 });
        using var remove = await PostAsync(client, token, $"{PrintListPath(larpEvent.EventId)}/remove", new { kind = "item", subjectId = itemId });
        using var print = await PdfAsync(client, token, larpEvent.EventId, "print", new { group = "items", part = 1, fingerprint = await data.FingerprintAsync(larpEvent, EventPrintGroup.Items), runId = Guid.NewGuid() });

        Assert.Equal((HttpStatusCode.Forbidden, HttpStatusCode.Forbidden, HttpStatusCode.Forbidden),
            (set.StatusCode, remove.StatusCode, print.StatusCode));
    }

    [Trait("Category", "Typst")]
    [Fact]
    public async Task ReaderCanPreviewAsPdf()
    {
        using var client = factory.CreateClient();
        var larpEvent = await data.EventAsync();
        await data.SetAsync(larpEvent, CopySubjectKind.Item, await data.ItemAsync(), 2);
        var token = await ReaderTokenAsync(client);

        using var response = await PdfAsync(client, token, larpEvent.EventId, "preview", new { group = "items", part = 1, fingerprint = await data.FingerprintAsync(larpEvent, EventPrintGroup.Items) });

        Assert.Equal((HttpStatusCode.OK, "application/pdf"), (response.StatusCode, response.Content.Headers.ContentType?.MediaType));
    }

    [Fact]
    public async Task AdministratorSetsAnEntry()
    {
        using var client = factory.CreateClient();
        var token = await AdministratorTokenAsync(client);
        var larpEvent = await data.EventAsync();
        var itemId = await data.ItemAsync("Medkit");

        using var response = await PostAsync(client, token, PrintListPath(larpEvent.EventId), new { kind = "item", subjectId = itemId, copies = 3 });

        var entry = (await ReadAsync(response)).Property("groups")[0].GetProperty("entries")[0];
        Assert.Equal(("item", "Medkit", 3),
            (entry.GetProperty("kind").GetString(), entry.GetProperty("name").GetString(), entry.GetProperty("copies").GetInt32()));
    }

    [Fact]
    public async Task AdministratorRemovesAnEntry()
    {
        using var client = factory.CreateClient();
        var token = await AdministratorTokenAsync(client);
        var larpEvent = await data.EventAsync();
        var itemId = await data.ItemAsync();
        await data.SetAsync(larpEvent, CopySubjectKind.Item, itemId, 1);

        using var response = await PostAsync(client, token, $"{PrintListPath(larpEvent.EventId)}/remove", new { kind = "item", subjectId = itemId });

        Assert.Equal(0, (await ReadAsync(response)).Property("groups")[0].GetProperty("entries").GetArrayLength());
    }

    [Fact]
    public async Task InvalidCopyCountReturnsItsStableCode()
    {
        using var client = factory.CreateClient();
        var token = await AdministratorTokenAsync(client);
        var larpEvent = await data.EventAsync();

        using var response = await PostAsync(client, token, PrintListPath(larpEvent.EventId),
            new { kind = "item", subjectId = await data.ItemAsync(), copies = 0 });

        Assert.Equal(new ErrorSnapshot(HttpStatusCode.BadRequest, "errors.invalidPrintListCopyCount"), await ErrorAsync(response));
    }

    [Fact]
    public async Task ChangeOnAClosedEventIsAConflict()
    {
        using var client = factory.CreateClient();
        var token = await AdministratorTokenAsync(client);
        var larpEvent = await data.Events.CloseAsync(await data.EventAsync());

        using var response = await PostAsync(client, token, PrintListPath(larpEvent.EventId),
            new { kind = "item", subjectId = await data.ItemAsync(), copies = 1 });

        Assert.Equal(new ErrorSnapshot(HttpStatusCode.Conflict, "errors.printListEventClosed"), await ErrorAsync(response));
    }

    [Fact]
    public async Task MissingKindIsAValidationError()
    {
        using var client = factory.CreateClient();
        var token = await AdministratorTokenAsync(client);
        var larpEvent = await data.EventAsync();

        using var response = await PostAsync(client, token, PrintListPath(larpEvent.EventId), new { subjectId = Guid.NewGuid(), copies = 1 });

        Assert.Equal(new ErrorSnapshot(HttpStatusCode.BadRequest, "errors.validation"), await ErrorAsync(response));
    }

    [Fact]
    public async Task UnknownEventIsNotFound()
    {
        using var client = factory.CreateClient();
        var token = await AdministratorTokenAsync(client);

        using var response = await GetAsync(client, token, PrintListPath(Guid.NewGuid()));

        Assert.Equal(new ErrorSnapshot(HttpStatusCode.NotFound, "errors.notFound"), await ErrorAsync(response));
    }

    [Trait("Category", "Typst")]
    [Fact]
    public async Task PrintReturnsAPdfAndMakesTheCopies()
    {
        using var client = factory.CreateClient();
        var token = await AdministratorTokenAsync(client);
        var larpEvent = await data.EventAsync();
        var itemId = await data.ItemAsync();
        await data.SetAsync(larpEvent, CopySubjectKind.Item, itemId, 3);

        using var response = await PdfAsync(client, token, larpEvent.EventId, "print", new { group = "items", part = 1, fingerprint = await data.FingerprintAsync(larpEvent, EventPrintGroup.Items), runId = Guid.NewGuid() });

        Assert.Equal(("application/pdf", 3),
            (response.Content.Headers.ContentType?.MediaType, (await data.Items.Copies.GetCopiesAsync(itemId, Token))!.Count));
    }

    [Trait("Category", "Typst")]
    [Fact]
    public async Task PrintingThePartOfARunAgainMakesNoMoreCopies()
    {
        using var client = factory.CreateClient();
        var token = await AdministratorTokenAsync(client);
        var larpEvent = await data.EventAsync();
        var itemId = await data.ItemAsync();
        await data.SetAsync(larpEvent, CopySubjectKind.Item, itemId, 3);
        var runId = Guid.NewGuid();
        using var first = await PdfAsync(client, token, larpEvent.EventId, "print", new { group = "items", part = 1, fingerprint = await data.FingerprintAsync(larpEvent, EventPrintGroup.Items), runId });

        using var again = await PdfAsync(client, token, larpEvent.EventId, "print", new { group = "items", part = 1, fingerprint = await data.FingerprintAsync(larpEvent, EventPrintGroup.Items), runId });

        Assert.Equal((HttpStatusCode.OK, 3), (again.StatusCode, (await data.Items.Copies.GetCopiesAsync(itemId, Token))!.Count));
    }

    [Trait("Category", "Typst")]
    [Fact]
    public async Task PrintPrintsTheGroupOnItsOwnCatalog()
    {
        using var client = factory.CreateClient();
        var token = await AdministratorTokenAsync(client);
        var larpEvent = await data.EventAsync();
        var datapad = await data.Datapads.DatapadAsync();
        await data.SetAsync(larpEvent, CopySubjectKind.Datapad, datapad.DatapadId, 2);

        using var response = await PdfAsync(client, token, larpEvent.EventId, "print", new { group = "datapads", part = 1, fingerprint = await data.FingerprintAsync(larpEvent, EventPrintGroup.Datapads), runId = Guid.NewGuid() });

        Assert.Equal((HttpStatusCode.OK, 2),
            (response.StatusCode, (await data.Datapads.Copies.GetCopiesAsync(datapad.DatapadId, Token))!.Count));
    }

    [Fact]
    public async Task PrintWithoutARunIsRefused()
    {
        using var client = factory.CreateClient();
        var token = await AdministratorTokenAsync(client);
        var larpEvent = await data.EventAsync();
        await data.SetAsync(larpEvent, CopySubjectKind.Item, await data.ItemAsync(), 1);

        using var response = await PdfAsync(client, token, larpEvent.EventId, "print", new { group = "items", part = 1, fingerprint = await data.FingerprintAsync(larpEvent, EventPrintGroup.Items) });

        Assert.Equal(new ErrorSnapshot(HttpStatusCode.BadRequest, "errors.invalidPrintId"), await ErrorAsync(response));
    }

    [Fact]
    public async Task PrintOfAListChangedSinceItWasReadIsRefused()
    {
        using var client = factory.CreateClient();
        var token = await AdministratorTokenAsync(client);
        var larpEvent = await data.EventAsync();
        await data.SetAsync(larpEvent, CopySubjectKind.Item, await data.ItemAsync("Medkit"), 1);
        var fingerprint = await data.FingerprintAsync(larpEvent, EventPrintGroup.Items);
        await data.SetAsync(larpEvent, CopySubjectKind.Item, await data.ItemAsync("Scanner"), 1);

        using var response = await PdfAsync(client, token, larpEvent.EventId, "print",
            new { group = "items", part = 1, fingerprint, runId = Guid.NewGuid() });

        Assert.Equal(new ErrorSnapshot(HttpStatusCode.BadRequest, "errors.unknownPrintPart"), await ErrorAsync(response));
    }

    [Fact]
    public async Task EmptyGroupHasNothingToPrint()
    {
        using var client = factory.CreateClient();
        var token = await AdministratorTokenAsync(client);
        var larpEvent = await data.EventAsync();

        using var response = await PdfAsync(client, token, larpEvent.EventId, "preview", new { group = "substances", part = 1, fingerprint = await data.FingerprintAsync(larpEvent, EventPrintGroup.Substances) });

        Assert.Equal(new ErrorSnapshot(HttpStatusCode.BadRequest, "errors.nothingToPrint"), await ErrorAsync(response));
    }

    private static string PrintListPath(Guid eventId) => $"{EventsPath}/{eventId:D}/print-list";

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

    private static Task<HttpResponseMessage> GetAsync(HttpClient client, string token, string path) =>
        AdministratorAuthenticationFactory.SendAuthorizedAsync(client, HttpMethod.Get, path, token);

    private static Task<HttpResponseMessage> PostAsync(HttpClient client, string token, string path, object body) =>
        AdministratorAuthenticationFactory.SendAuthorizedJsonAsync(client, HttpMethod.Post, path, token, body);

    private static async Task<HttpResponseMessage> PdfAsync(HttpClient client, string token, Guid eventId, string action, object body)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, $"{PrintListPath(eventId)}/{action}")
        {
            Content = new StringContent(JsonSerializer.Serialize(body), Encoding.UTF8, "application/json")
        };
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        request.Headers.Accept.ParseAdd("application/pdf");
        request.Headers.Accept.ParseAdd(SirenMediaTypes.Json);
        return await client.SendAsync(request, Token);
    }

    private static async Task<SirenDocument> ReadAsync(HttpResponseMessage response) =>
        new(JsonDocument.Parse(await response.Content.ReadAsStringAsync(Token)).RootElement.Clone());

    private static async Task<ErrorSnapshot> ErrorAsync(HttpResponseMessage response) =>
        new(response.StatusCode, (await ReadAsync(response)).Property("code").GetString());

    private sealed record ErrorSnapshot(HttpStatusCode Status, string? Code);

    private sealed record SirenDocument(JsonElement Root)
    {
        public JsonElement Property(string name) => Root.GetProperty("properties").GetProperty(name);

        public string LinkHref(string rel) =>
            Root.GetProperty("links").EnumerateArray()
                .Where(link => link.GetProperty("rel").EnumerateArray().Any(value => value.GetString() == rel))
                .Select(link => link.GetProperty("href").GetString())
                .FirstOrDefault() ?? throw new InvalidOperationException($"No {rel} link.");

        public string?[] ActionNames() =>
            Root.TryGetProperty("actions", out var actions)
                ? actions.EnumerateArray().Select(action => action.GetProperty("name").GetString()).ToArray()
                : [];
    }
}
