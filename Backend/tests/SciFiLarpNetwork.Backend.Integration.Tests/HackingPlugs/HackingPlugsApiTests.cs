using System.Net;
using System.Text.Json;
using SciFiLarpNetwork.Backend.Tests.Integration.Api;
using SciFiLarpNetwork.Backend.Tests.Integration.Devices;
using SciFiLarpNetwork.Common.Siren;
using static SciFiLarpNetwork.Backend.Tests.Integration.Devices.DeviceApi;

namespace SciFiLarpNetwork.Backend.Tests.Integration.HackingPlugs;

[Collection("HackingPlugs database")]
public sealed class HackingPlugsApiTests(AdministratorAuthenticationFactory factory) : IAsyncLifetime
{
    private const string PlugsPath = "/local/api/v1/hacking-plugs";

    private readonly HackingPlugTestData _data = new(factory);
    private readonly HttpClient _client = factory.CreateClient();

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    public async ValueTask InitializeAsync() => await factory.ResetAsync();

    public ValueTask DisposeAsync()
    {
        _client.Dispose();
        return ValueTask.CompletedTask;
    }

    [Fact]
    public async Task ReadersFindThePlugsFromTheRoot()
    {
        var token = await ReaderTokenAsync(factory, _client);

        using var response = await SendAsync(_client, HttpMethod.Get, "/local/api/v1", token);

        Assert.Equal(PlugsPath, (await ReadAsync(response)).LinkHref(SirenRelations.HackingPlugs));
    }

    [Fact]
    public async Task RepeatedCreationAnswersTheSame()
    {
        var token = await AdministratorTokenAsync(factory, _client);
        var plugId = Guid.NewGuid();

        using var first = await CreateAsync(token, plugId);
        using var repeated = await CreateAsync(token, plugId);

        Assert.Equal(
            (HttpStatusCode.Created, HttpStatusCode.Created, await PropertiesAsync(first)),
            (first.StatusCode, repeated.StatusCode, await PropertiesAsync(repeated)));
    }

    [Fact]
    public async Task PlugIsReadWithoutItsCode()
    {
        var token = await AdministratorTokenAsync(factory, _client);
        var created = await _data.CreateAsync();

        using var response = await SendAsync(_client, HttpMethod.Get, PathOf(created.Plug.PlugId), token);

        Assert.False((await ReadAsync(response)).Root.GetProperty("properties").TryGetProperty("code", out _));
    }

    [Fact]
    public async Task CodeIsInNoEventAndNoLog()
    {
        var token = await AdministratorTokenAsync(factory, _client);
        var plug = await _data.CreateWithoutCardAsync();
        HttpResponseMessage? response = null;
        var cards = await factory.PlugCardRenderer.CardsWithoutRenderingAsync(async () =>
            response = await PrintAsync(token, "/cards", plug.PlugId));
        response!.EnsureSuccessStatusCode().Dispose();
        var code = cards.Single().Code;
        await _data.UseAsync(code);

        var written = (await factory.LoadStreamEventsAsync(plug.PlugId))
            .Select(e => JsonSerializer.Serialize(e.Data, e.Data.GetType()))
            .Concat(factory.LogMessages.Messages);

        Assert.DoesNotContain(written, text =>
            text.Contains(code, StringComparison.OrdinalIgnoreCase) ||
            text.Contains(code.Replace("-", ""), StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public async Task UpdateReplacesTheValues()
    {
        var token = await AdministratorTokenAsync(factory, _client);
        var created = await _data.CreateAsync();

        using var response = await SendAsync(_client, HttpMethod.Put, PathOf(created.Plug.PlugId), token, payload: new
        {
            version = created.Plug.Version,
            name = "Booster",
            kind = "boost",
            boostLevels = 0.5,
            ceilingDifficulty = 4,
            usageMode = "permanent"
        });

        var plug = await ReadAsync(response);
        Assert.Equal(("boost", 0.5m, 4, "permanent"), (
            plug.Property("kind").GetString(),
            plug.Property("boostLevels").GetDecimal(),
            plug.Property("ceilingDifficulty").GetInt32(),
            plug.Property("usageMode").GetString()));
    }

    [Theory]
    [InlineData("archive", true)]
    [InlineData("unarchive", false)]
    public async Task PlugIsArchivedAndUnarchived(string action, bool isArchived)
    {
        var token = await AdministratorTokenAsync(factory, _client);
        var created = await _data.CreateAsync();

        using var response = await SendAsync(_client, HttpMethod.Post, $"{PathOf(created.Plug.PlugId)}/{action}", token);

        Assert.Equal(isArchived, (await ReadAsync(response)).Property("isArchived").GetBoolean());
    }

    [Fact]
    public async Task AdministratorsAreOfferedTheActionsOfAPlug()
    {
        var token = await AdministratorTokenAsync(factory, _client);
        await _data.CreateAsync();

        using var response = await SendAsync(_client, HttpMethod.Get, PlugsPath, token);

        var plugs = await ReadAsync(response);
        Assert.Equal(
            "create-hacking-plug,preview-hacking-plug-cards,print-hacking-plug-cards,update-hacking-plug,archive-hacking-plug",
            string.Join(',', plugs.ActionNames().Concat(plugs.Entities()[0].GetProperty("actions").EnumerateArray()
                .Select(action => action.GetProperty("name").GetString()))));
    }

    [Fact]
    public async Task ReadersAreOfferedOnlyThePreview()
    {
        var token = await ReaderTokenAsync(factory, _client);
        await _data.CreateAsync();

        using var response = await SendAsync(_client, HttpMethod.Get, PlugsPath, token);

        var plugs = await ReadAsync(response);
        Assert.Equal(("preview-hacking-plug-cards", null),
            (string.Join(',', plugs.ActionNames()), plugs.EntityActionHref(0, "update-hacking-plug")));
    }

    [Theory]
    [InlineData("POST", "")]
    [InlineData("PUT", "/{0}")]
    [InlineData("POST", "/cards")]
    [InlineData("POST", "/{0}/archive")]
    [InlineData("POST", "/{0}/unarchive")]
    public async Task ReadersChangeNothing(string method, string path)
    {
        var token = await ReaderTokenAsync(factory, _client);

        using var response = await SendAsync(_client, new HttpMethod(method), Path(path), token, payload: new { version = 1 });

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Theory]
    [InlineData("")]
    [InlineData("/{0}")]
    [InlineData("/{0}/uses")]
    public async Task PlugsNeedASignIn(string path)
    {
        using var response = await SendAsync(_client, HttpMethod.Get, Path(path), token: null);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Theory]
    [InlineData("/{0}")]
    [InlineData("/{0}/uses")]
    public async Task UnknownPlugIsNotFound(string path)
    {
        var token = await ReaderTokenAsync(factory, _client);

        using var response = await SendAsync(_client, HttpMethod.Get, Path(path), token);

        Assert.Equal(new ErrorSnapshot(HttpStatusCode.NotFound, "errors.notFound"), await ErrorAsync(response));
    }

    [Trait("Category", "Typst")]
    [Fact]
    public async Task PrintedCardsAreAPdfThatIsNeverStored()
    {
        var token = await AdministratorTokenAsync(factory, _client);
        var plug = await _data.CreateWithoutCardAsync();

        using var response = await PrintAsync(token, "/cards", plug.PlugId);

        Assert.Equal((HttpStatusCode.OK, "application/pdf", "plug-cards.pdf", true), (
            response.StatusCode,
            response.Content.Headers.ContentType?.MediaType,
            response.Content.Headers.ContentDisposition?.FileName,
            response.Headers.CacheControl?.NoStore));
    }

    [Trait("Category", "Typst")]
    [Fact]
    public async Task ReadersCanPreviewTheCards()
    {
        var token = await ReaderTokenAsync(factory, _client);
        var plug = await _data.CreateWithoutCardAsync();

        using var response = await PrintAsync(token, "/cards/preview", plug.PlugId);

        Assert.Equal((HttpStatusCode.OK, "plug-cards-preview.pdf"),
            (response.StatusCode, response.Content.Headers.ContentDisposition?.FileName));
    }

    [Theory]
    [InlineData("/cards")]
    [InlineData("/cards/preview")]
    public async Task EmptySelectionIsRefused(string path)
    {
        var token = await AdministratorTokenAsync(factory, _client);

        using var response = await PrintAsync(token, path);

        Assert.Equal(new ErrorSnapshot(HttpStatusCode.BadRequest, "errors.noPlugsSelected"), await ErrorAsync(response));
    }

    [Fact]
    public async Task ReadersSeeTheUses()
    {
        var token = await ReaderTokenAsync(factory, _client);
        var created = await _data.CreateAsync();
        var challenge = HackingPlugTestData.Challenge();
        await _data.UseAsync(created.Code, challenge);

        using var response = await SendAsync(_client, HttpMethod.Get, $"{PathOf(created.Plug.PlugId)}/uses", token);

        var use = (await ReadAsync(response)).Entities().Single().GetProperty("properties");
        Assert.Equal((challenge.ChallengeId, "datapad", "guarantee"), (
            use.GetProperty("challengeId").GetGuid(),
            use.GetProperty("target").GetString(),
            use.GetProperty("kind").GetString()));
    }

    [Fact]
    public async Task FirstPageOfUsesLinksToTheNextOne()
    {
        var token = await ReaderTokenAsync(factory, _client);
        var created = await _data.CreateAsync(HackingPlugTestData.Spike with { RemainingUses = 60 });
        for (var use = 0; use < 51; use++)
        {
            await _data.UseAsync(created.Code);
        }

        using var response = await SendAsync(_client, HttpMethod.Get, $"{PathOf(created.Plug.PlugId)}/uses", token);

        var page = await ReadAsync(response);
        Assert.Equal(($"{PathOf(created.Plug.PlugId)}/uses?page=2", null), (page.LinkHref("next"), page.LinkHref("prev")));
    }

    [Fact]
    public async Task PageZeroIsAValidationError()
    {
        var token = await ReaderTokenAsync(factory, _client);

        using var response = await SendAsync(_client, HttpMethod.Get, Path("/{0}/uses?page=0"), token);

        Assert.Equal(new ErrorSnapshot(HttpStatusCode.BadRequest, "errors.validation"), await ErrorAsync(response));
    }

    private static string PathOf(Guid plugId) => $"{PlugsPath}/{plugId:D}";

    private static string Path(string template) =>
        PlugsPath + template.Replace("{0}", Guid.NewGuid().ToString("D"), StringComparison.Ordinal);

    private Task<HttpResponseMessage> CreateAsync(string token, Guid plugId) =>
        SendAsync(_client, HttpMethod.Post, PlugsPath, token,
            payload: new { plugId, name = "Spike", kind = "guarantee", level = 3, usageMode = "limited", remainingUses = 2 });

    private Task<HttpResponseMessage> PrintAsync(string token, string path, params Guid[] plugIds) =>
        SendAsync(_client, HttpMethod.Post, PlugsPath + path, token, payload: new { plugIds });

    private static async Task<string> PropertiesAsync(HttpResponseMessage response) =>
        (await ReadAsync(response)).Root.GetProperty("properties").GetRawText();
}
