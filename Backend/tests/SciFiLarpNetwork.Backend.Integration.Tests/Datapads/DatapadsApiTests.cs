using System.Net;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using SciFiLarpNetwork.Backend.Tests.Integration.Api;
using SciFiLarpNetwork.Common.Siren;
using UglyToad.PdfPig;

namespace SciFiLarpNetwork.Backend.Tests.Integration.Datapads;

[Collection("Datapads database")]
public sealed class DatapadsApiTests(AdministratorAuthenticationFactory factory) : IAsyncLifetime
{
    private const string DatapadsPath = "/local/api/v1/datapads";
    private const string CardsPath = "/local/api/v1/datapad-cards";

    private static readonly string[] ItalianCardWords = ["Codice", "accesso:", "Descrizione:"];

    private static CancellationToken Token => DatapadTestData.Token;

    public async ValueTask InitializeAsync() => await factory.ResetAsync();

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;

    [Fact]
    public async Task VersionRootAdvertisesDatapadsToReaders()
    {
        using var client = factory.CreateClient();
        var token = await ReaderTokenAsync(client);

        using var response = await AdministratorAuthenticationFactory.SendAuthorizedAsync(client, HttpMethod.Get, "/local/api/v1", token);

        Assert.Contains(DatapadsPath, Hrefs(await JsonAsync(response), "links"));
    }

    [Fact]
    public async Task AnonymousRequestCannotListDatapads()
    {
        using var client = factory.CreateClient();

        using var response = await client.GetAsync(DatapadsPath, Token);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task ReaderSeesOnlyTheSearchAndPreviewActions()
    {
        using var client = factory.CreateClient();
        var token = await ReaderTokenAsync(client);

        using var response = await AdministratorAuthenticationFactory.SendAuthorizedAsync(client, HttpMethod.Get, DatapadsPath, token);

        Assert.Equal(["search-datapads", "preview-datapad-cards"], ActionNames(await JsonAsync(response)));
    }

    [Fact]
    public async Task AdministratorSeesTheWriteActions()
    {
        using var client = factory.CreateClient();
        var token = await AdministratorTokenAsync(client);

        using var response = await AdministratorAuthenticationFactory.SendAuthorizedAsync(client, HttpMethod.Get, DatapadsPath, token);

        Assert.Equal(
            [
                "search-datapads", "preview-datapad-cards", "create-datapad", "print-datapad-cards", "reprint-datapad-cards",
                "reprint-datapad-print"
            ],
            ActionNames(await JsonAsync(response)));
    }

    [Fact]
    public async Task AdministratorCreatesADatapad()
    {
        using var client = factory.CreateClient();
        var token = await AdministratorTokenAsync(client);

        using var response = await CreateDatapadAsync(client, token, Guid.NewGuid(), "Captain's log", "abc123");
        var datapad = await JsonAsync(response);

        Assert.Equal((HttpStatusCode.Created, "Captain's log", "ABC123"),
            (response.StatusCode, Property(datapad, "name").GetString(), Property(datapad, "accessCode").GetString()));
    }

    [Fact]
    public async Task DatapadOffersItsActions()
    {
        using var client = factory.CreateClient();
        var token = await AdministratorTokenAsync(client);

        using var response = await CreateDatapadAsync(client, token, Guid.NewGuid(), "Captain's log", "ABC123");

        Assert.Equal(["update-datapad", "archive-datapad", "add-datapad-folder", "add-datapad-file"],
            ActionNames(await JsonAsync(response)));
    }

    [Fact]
    public async Task TreeListsFoldersWithActionsAndFilesAsLinks()
    {
        using var client = factory.CreateClient();
        var token = await AdministratorTokenAsync(client);
        var datapadId = await DatapadIdAsync(client, token);
        var folderId = Guid.NewGuid();
        (await SendAsync(client, token, HttpMethod.Post, $"{DatapadsPath}/{datapadId:D}/folders",
            new { folderId, name = "Reports", encryptionLevel = 3 })).Dispose();

        using var response = await SendAsync(client, token, HttpMethod.Post, $"{DatapadsPath}/{datapadId:D}/files",
            new { fileId = Guid.NewGuid(), parentFolderId = folderId, title = "Memo", body = "Run.", encryptionLevel = 0 });

        var entities = (await JsonAsync(response)).GetProperty("entities").EnumerateArray()
            .Select(entity => (entity.GetProperty("class")[0].GetString(), ActionNames(entity).Length, entity.TryGetProperty("href", out _)));
        Assert.Equal([("datapad-folder", 2, false), ("datapad-file", 0, true)], entities);
    }

    [Fact]
    public async Task TreeLeavesOutFileBodies()
    {
        using var client = factory.CreateClient();
        var token = await AdministratorTokenAsync(client);
        var datapadId = await DatapadIdAsync(client, token);

        using var response = await SendAsync(client, token, HttpMethod.Post, $"{DatapadsPath}/{datapadId:D}/files",
            new { fileId = Guid.NewGuid(), title = "Memo", body = "Secret words.", encryptionLevel = 0 });

        Assert.DoesNotContain("Secret words.", await response.Content.ReadAsStringAsync(Token), StringComparison.Ordinal);
    }

    [Fact]
    public async Task FileResourceHasTheBodyAndTheEditActions()
    {
        using var client = factory.CreateClient();
        var token = await AdministratorTokenAsync(client);
        var datapadId = await DatapadIdAsync(client, token);
        var fileId = Guid.NewGuid();
        (await SendAsync(client, token, HttpMethod.Post, $"{DatapadsPath}/{datapadId:D}/files",
            new { fileId, title = "Memo", body = "Secret words.", encryptionLevel = 0 })).Dispose();

        using var response = await AdministratorAuthenticationFactory.SendAuthorizedAsync(client, HttpMethod.Get,
            $"{DatapadsPath}/{datapadId:D}/files/{fileId:D}", token);
        var file = await JsonAsync(response);

        Assert.Equal(("Secret words.", "edit-datapad-file,remove-datapad-file"),
            (Property(file, "body").GetString(), string.Join(',', ActionNames(file))));
    }

    [Fact]
    public async Task DatapadDetailsAreEditedThroughTheApi()
    {
        using var client = factory.CreateClient();
        var token = await AdministratorTokenAsync(client);
        var datapadId = await DatapadIdAsync(client, token);

        using var response = await SendAsync(client, token, HttpMethod.Put, $"{DatapadsPath}/{datapadId:D}",
            new { version = 1, name = "Engineer's log", accessCode = "XYZ789", hackingDifficulty = 4, isReadWrite = true });

        Assert.Equal((HttpStatusCode.OK, "Engineer's log"), (response.StatusCode, Property(await JsonAsync(response), "name").GetString()));
    }

    [Fact]
    public async Task FileIsEditedThenRemovedThroughTheApi()
    {
        using var client = factory.CreateClient();
        var token = await AdministratorTokenAsync(client);
        var datapadId = await DatapadIdAsync(client, token);
        var fileId = Guid.NewGuid();
        var filePath = $"{DatapadsPath}/{datapadId:D}/files/{fileId:D}";
        (await SendAsync(client, token, HttpMethod.Post, $"{DatapadsPath}/{datapadId:D}/files",
            new { fileId, title = "Memo", body = "Run.", encryptionLevel = 0 })).Dispose();
        (await SendAsync(client, token, HttpMethod.Put, filePath,
            new { version = 2, title = "Memo", body = "Walk.", encryptionLevel = 1 })).EnsureSuccessStatusCode().Dispose();

        using var response = await SendAsync(client, token, HttpMethod.Delete, filePath, new { version = 3 });

        Assert.Equal((HttpStatusCode.OK, 0), (response.StatusCode, (await JsonAsync(response)).TryGetProperty("entities", out var entities)
            ? entities.GetArrayLength()
            : 0));
    }

    [Fact]
    public async Task StaleFolderEditReturnsTheConcurrentChangeCode()
    {
        using var client = factory.CreateClient();
        var token = await AdministratorTokenAsync(client);
        var datapadId = await DatapadIdAsync(client, token);
        var folderId = Guid.NewGuid();
        (await SendAsync(client, token, HttpMethod.Post, $"{DatapadsPath}/{datapadId:D}/folders",
            new { folderId, name = "Reports", encryptionLevel = 0 })).Dispose();

        using var response = await SendAsync(client, token, HttpMethod.Put, $"{DatapadsPath}/{datapadId:D}/folders/{folderId:D}",
            new { version = 99, name = "Logs", encryptionLevel = 0 });

        Assert.Equal((HttpStatusCode.Conflict, "errors.concurrentChange"), await ErrorAsync(response));
    }

    [Fact]
    public async Task RemovingAFolderWithContentReturnsAStableCode()
    {
        using var client = factory.CreateClient();
        var token = await AdministratorTokenAsync(client);
        var datapadId = await DatapadIdAsync(client, token);
        var folderId = Guid.NewGuid();
        (await SendAsync(client, token, HttpMethod.Post, $"{DatapadsPath}/{datapadId:D}/folders",
            new { folderId, name = "Reports", encryptionLevel = 0 })).Dispose();
        (await SendAsync(client, token, HttpMethod.Post, $"{DatapadsPath}/{datapadId:D}/files",
            new { fileId = Guid.NewGuid(), parentFolderId = folderId, title = "Memo", body = "Run.", encryptionLevel = 0 })).Dispose();

        using var response = await SendAsync(client, token, HttpMethod.Delete, $"{DatapadsPath}/{datapadId:D}/folders/{folderId:D}",
            new { version = 2 });

        Assert.Equal((HttpStatusCode.Conflict, "errors.datapadFolderNotEmpty"), await ErrorAsync(response));
    }

    [Fact]
    public async Task InvalidAccessCodeReturnsAStableCode()
    {
        using var client = factory.CreateClient();
        var token = await AdministratorTokenAsync(client);

        using var response = await CreateDatapadAsync(client, token, Guid.NewGuid(), "Captain's log", "AB-1");

        Assert.Equal((HttpStatusCode.BadRequest, "errors.invalidDatapadAccessCode"), await ErrorAsync(response));
    }

    [Fact]
    public async Task UnknownDatapadIsNotFound()
    {
        using var client = factory.CreateClient();
        var token = await AdministratorTokenAsync(client);

        using var response = await AdministratorAuthenticationFactory.SendAuthorizedAsync(client, HttpMethod.Get,
            $"{DatapadsPath}/{Guid.NewGuid():D}", token);

        Assert.Equal((HttpStatusCode.NotFound, "errors.notFound"), await ErrorAsync(response));
    }

    [Trait("Category", "Typst")]
    [Fact]
    public async Task ReaderCanPreviewCardsAsPdf()
    {
        using var client = factory.CreateClient();
        var (token, datapadId) = await ReaderTokenAfterDatapadAsync(client);

        using var response = await PdfRequestAsync(client, token, "preview", new { datapadIds = new[] { datapadId }, copiesPerDatapad = 1 });

        Assert.Equal((HttpStatusCode.OK, "application/pdf", "datapad-cards.pdf"),
            (response.StatusCode, response.Content.Headers.ContentType?.MediaType, response.Content.Headers.ContentDisposition?.FileName));
    }

    [Trait("Category", "Typst")]
    [Fact]
    public async Task CardShowsTheNameAndAccessCodeOnTheFrontAndTheDescriptionOnTheBack()
    {
        using var client = factory.CreateClient();
        var token = await AdministratorTokenAsync(client);
        var datapadId = await DatapadIdAsync(client, token, "Captain", "ABC123");

        using var response = await PdfRequestAsync(client, token, "print",
            new { printId = Guid.NewGuid(), datapadIds = new[] { datapadId }, copiesPerDatapad = 1 });

        Assert.Equal(("DATAPAD Captain Access code: ABC123", "Description: battered"),
            await FrontAndBackAsync(response, ["DATAPAD", "Captain", "Access", "code:", "ABC123"], ["Description:", "battered"]));
    }

    [Trait("Category", "Typst")]
    [Fact]
    public async Task ItalianCardsUseItalianLabels()
    {
        using var client = factory.CreateClient();
        var token = await AdministratorTokenAsync(client);
        var datapadId = await DatapadIdAsync(client, token);

        using var response = await PdfRequestAsync(client, token, "preview", new { datapadIds = new[] { datapadId }, copiesPerDatapad = 1 }, "it");

        Assert.Empty(ItalianCardWords.Except(await PdfWordsAsync(response)));
    }

    [Fact]
    public async Task ArchivedDatapadPrintReturnsAStableCode()
    {
        using var client = factory.CreateClient();
        var token = await AdministratorTokenAsync(client);
        var datapadId = await DatapadIdAsync(client, token);
        (await AdministratorAuthenticationFactory.SendAuthorizedAsync(client, HttpMethod.Post,
            $"{DatapadsPath}/{datapadId:D}/archive", token)).Dispose();

        using var response = await PdfRequestAsync(client, token, "print",
            new { printId = Guid.NewGuid(), datapadIds = new[] { datapadId }, copiesPerDatapad = 1 });

        Assert.Equal((HttpStatusCode.BadRequest, "errors.datapadArchived"), await ErrorAsync(response));
    }

    [Fact]
    public async Task UnknownDatapadsAreListedInTheError()
    {
        using var client = factory.CreateClient();
        var token = await AdministratorTokenAsync(client);
        var unknown = Guid.NewGuid();

        using var response = await PdfRequestAsync(client, token, "preview", new { datapadIds = new[] { unknown }, copiesPerDatapad = 1 });

        Assert.Equal([unknown.ToString("D")], (await JsonAsync(response)).GetProperty("properties").GetProperty("errors")
            .GetProperty("datapadIds").EnumerateArray().Select(id => id.GetString()));
    }

    [Fact]
    public async Task CopiesCanBeDeactivatedThroughTheApi()
    {
        using var client = factory.CreateClient();
        var token = await AdministratorTokenAsync(client);
        var datapadId = await DatapadIdAsync(client, token);
        (await PdfRequestAsync(client, token, "print",
            new { printId = Guid.NewGuid(), datapadIds = new[] { datapadId }, copiesPerDatapad = 1 })).Dispose();
        using var copies = await AdministratorAuthenticationFactory.SendAuthorizedAsync(client, HttpMethod.Get,
            $"{DatapadsPath}/{datapadId:D}/copies", token);
        var deactivate = (await JsonAsync(copies)).GetProperty("entities")[0].GetProperty("actions")[0].GetProperty("href").GetString()!;

        using var response = await AdministratorAuthenticationFactory.SendAuthorizedAsync(client, HttpMethod.Post, deactivate, token);

        Assert.False(Property(await JsonAsync(response), "isActive").GetBoolean());
    }

    [Fact]
    public async Task NewDatapadIsReadOnly()
    {
        using var client = factory.CreateClient();
        var token = await AdministratorTokenAsync(client);

        using var response = await CreateDatapadAsync(client, token, Guid.NewGuid(), "Captain's log", "ABC123");

        Assert.False(Property(await JsonAsync(response), "isReadWrite").GetBoolean());
    }

    [Fact]
    public async Task DeletedFileTellsWhoRemovedItAndOffersToRestoreIt()
    {
        using var client = factory.CreateClient();
        var token = await AdministratorTokenAsync(client);
        var datapadId = await DatapadWithADeletedFileAsync(client, token);

        var file = await DeletedItemAsync(client, token, datapadId);

        Assert.Equal(("Memo", "local-admin", "restore-datapad-item"), (Property(file, "name").GetString(),
            Property(file, "deletedByAdministrator").GetString(), Assert.Single(ActionNames(file))));
    }

    [Fact]
    public async Task ReaderSeesDeletedItemsButCannotRestoreThem()
    {
        using var client = factory.CreateClient();
        await factory.CreateReaderAccountAsync(client);
        var datapadId = await DatapadWithADeletedFileAsync(client,
            await AdministratorAuthenticationFactory.SignInAsync(client, "local-admin-password-1"));

        var file = await DeletedItemAsync(client, await AdministratorAuthenticationFactory.SignInReaderAsync(client), datapadId);

        Assert.Equal(("Memo", 0), (Property(file, "name").GetString(), ActionNames(file).Length));
    }

    [Fact]
    public async Task DeletedFileIsRestoredThroughTheApi()
    {
        using var client = factory.CreateClient();
        var token = await AdministratorTokenAsync(client);
        var datapadId = await DatapadWithADeletedFileAsync(client, token);
        var restore = (await DeletedItemAsync(client, token, datapadId)).GetProperty("actions")[0].GetProperty("href").GetString()!;

        using var response = await SendAsync(client, token, HttpMethod.Post, restore, new { version = 3 });

        Assert.Equal("Memo", Property((await JsonAsync(response)).GetProperty("entities")[0], "title").GetString());
    }

    [Fact]
    public async Task DeletedItemsOfAnUnknownDatapadAreNotFound()
    {
        using var client = factory.CreateClient();
        var token = await AdministratorTokenAsync(client);

        using var response = await AdministratorAuthenticationFactory.SendAuthorizedAsync(client, HttpMethod.Get,
            $"{DatapadsPath}/{Guid.NewGuid():D}/deleted-items", token);

        Assert.Equal((HttpStatusCode.NotFound, "errors.notFound"), await ErrorAsync(response));
    }

    [Theory]
    [InlineData("POST", "datapads")]
    [InlineData("PUT", "datapads/{datapad}")]
    [InlineData("POST", "datapads/{datapad}/archive")]
    [InlineData("POST", "datapads/{datapad}/folders")]
    [InlineData("PUT", "datapads/{datapad}/folders/{other}")]
    [InlineData("DELETE", "datapads/{datapad}/folders/{other}")]
    [InlineData("POST", "datapads/{datapad}/deleted-items/{other}/restore")]
    [InlineData("POST", "datapads/{datapad}/files")]
    [InlineData("PUT", "datapads/{datapad}/files/{other}")]
    [InlineData("DELETE", "datapads/{datapad}/files/{other}")]
    [InlineData("POST", "datapad-cards/print")]
    [InlineData("POST", "datapad-cards/reprint")]
    [InlineData("POST", "datapad-cards/reprint-print")]
    [InlineData("POST", "datapad-copies/{other}/deactivate")]
    public async Task ReaderCannotChangeDatapadsOrCopies(string method, string path)
    {
        using var client = factory.CreateClient();
        var (token, datapadId) = await ReaderTokenAfterDatapadAsync(client);
        var href = "/local/api/v1/" + path.Replace("{datapad}", datapadId.ToString("D"), StringComparison.Ordinal)
            .Replace("{other}", Guid.NewGuid().ToString("D"), StringComparison.Ordinal);

        using var response = await SendAsync(client, token, new HttpMethod(method), href, new { version = 1 });

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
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

    /// <summary>Creates the reader, then a datapad as the administrator, and signs in as the reader.</summary>
    private async Task<(string Token, Guid DatapadId)> ReaderTokenAfterDatapadAsync(HttpClient client)
    {
        await factory.CreateReaderAccountAsync(client);
        var datapadId = await DatapadIdAsync(client, await AdministratorAuthenticationFactory.SignInAsync(client, "local-admin-password-1"));
        return (await AdministratorAuthenticationFactory.SignInReaderAsync(client), datapadId);
    }

    private static Task<HttpResponseMessage> SendAsync(HttpClient client, string token, HttpMethod method, string path, object body) =>
        AdministratorAuthenticationFactory.SendAuthorizedJsonAsync(client, method, path, token, body);

    private static Task<HttpResponseMessage> CreateDatapadAsync(HttpClient client, string token, Guid datapadId, string name,
        string? accessCode) =>
        SendAsync(client, token, HttpMethod.Post, DatapadsPath,
            new { datapadId, name, description = "A battered datapad.", accessCode, hackingDifficulty = 2 });

    private static async Task<Guid> DatapadIdAsync(HttpClient client, string token, string name = "Captain's log",
        string accessCode = "ABC123")
    {
        using var response = await CreateDatapadAsync(client, token, Guid.NewGuid(), name, accessCode);
        response.EnsureSuccessStatusCode();
        return Property(await JsonAsync(response), "datapadId").GetGuid();
    }

    private static async Task<Guid> DatapadWithADeletedFileAsync(HttpClient client, string token)
    {
        var datapadId = await DatapadIdAsync(client, token);
        var fileId = Guid.NewGuid();
        (await SendAsync(client, token, HttpMethod.Post, $"{DatapadsPath}/{datapadId:D}/files",
            new { fileId, title = "Memo", body = "Run.", encryptionLevel = 0 })).Dispose();
        (await SendAsync(client, token, HttpMethod.Delete, $"{DatapadsPath}/{datapadId:D}/files/{fileId:D}", new { version = 2 })).Dispose();
        return datapadId;
    }

    private static async Task<JsonElement> DeletedItemAsync(HttpClient client, string token, Guid datapadId)
    {
        using var response = await AdministratorAuthenticationFactory.SendAuthorizedAsync(client, HttpMethod.Get,
            $"{DatapadsPath}/{datapadId:D}/deleted-items", token);
        return (await JsonAsync(response)).GetProperty("entities")[0];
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

    private static async Task<string[]> PdfWordsAsync(HttpResponseMessage response)
    {
        using var pdf = PdfDocument.Open(await response.Content.ReadAsByteArrayAsync(Token));
        return [.. pdf.GetPages().SelectMany(page => page.GetWords()).Select(word => word.Text)];
    }

    /// <summary>
    /// Which of <paramref name="frontWords"/> are on the card's front (left half) and which of <paramref name="backWords"/>
    /// are on its back (right half), each joined by spaces.
    /// </summary>
    private static async Task<(string Front, string Back)> FrontAndBackAsync(HttpResponseMessage response, string[] frontWords,
        string[] backWords)
    {
        using var pdf = PdfDocument.Open(await response.Content.ReadAsByteArrayAsync(Token));
        var page = pdf.GetPage(1);
        var words = page.GetWords().ToArray();
        var middle = page.Width / 2;
        var front = words.Where(word => word.BoundingBox.Left < middle).Select(word => word.Text).ToHashSet();
        var back = words.Where(word => word.BoundingBox.Left >= middle).Select(word => word.Text).ToHashSet();
        return (string.Join(' ', frontWords.Where(front.Contains)), string.Join(' ', backWords.Where(back.Contains)));
    }

    private static async Task<JsonElement> JsonAsync(HttpResponseMessage response) =>
        JsonDocument.Parse(await response.Content.ReadAsStringAsync(Token)).RootElement.Clone();

    private static JsonElement Property(JsonElement entity, string name) => entity.GetProperty("properties").GetProperty(name);

    private static async Task<(HttpStatusCode, string?)> ErrorAsync(HttpResponseMessage response) =>
        (response.StatusCode, Property(await JsonAsync(response), "code").GetString());

    private static string?[] ActionNames(JsonElement entity) =>
        entity.TryGetProperty("actions", out var actions) ? [.. actions.EnumerateArray().Select(action => action.GetProperty("name").GetString())] : [];

    private static IEnumerable<string?> Hrefs(JsonElement entity, string member) =>
        entity.GetProperty(member).EnumerateArray().Select(link => link.GetProperty("href").GetString());
}
