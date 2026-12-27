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
    public async Task CreationAnswersWithTheCodeOnce()
    {
        var token = await AdministratorTokenAsync(factory, _client);
        var plugId = Guid.NewGuid();

        using var first = await CreateAsync(token, plugId);
        using var repeated = await CreateAsync(token, plugId);

        Assert.Equal(
            (HttpStatusCode.Created, JsonValueKind.String, HttpStatusCode.OK, JsonValueKind.Null),
            (first.StatusCode, await CodeKindAsync(first), repeated.StatusCode, await CodeKindAsync(repeated)));
    }

    [Fact]
    public async Task AnswerWithACodeIsNotStored()
    {
        var token = await AdministratorTokenAsync(factory, _client);

        using var response = await CreateAsync(token, Guid.NewGuid());

        Assert.True(response.Headers.CacheControl?.NoStore);
    }

    [Fact]
    public async Task RegeneratingAnswersWithANewCode()
    {
        var token = await AdministratorTokenAsync(factory, _client);
        var created = await _data.CreateAsync();

        using var response = await SendAsync(_client, HttpMethod.Post, $"{PathOf(created.Plug.PlugId)}/code", token,
            payload: new { version = 1 });

        var code = (await ReadAsync(response)).Property("code").GetString();
        Assert.Equal((true, true, true), (response.Headers.CacheControl?.NoStore, code is not null, code != created.Code));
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
        var plugId = Guid.NewGuid();
        using var response = await CreateAsync(token, plugId);
        var code = (await ReadAsync(response)).Property("code").GetString()!;
        await _data.UseAsync(code);

        var written = (await factory.LoadStreamEventsAsync(plugId))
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
            version = 1,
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
            "create-hacking-plug,update-hacking-plug,regenerate-hacking-plug-code,archive-hacking-plug",
            string.Join(',', plugs.ActionNames().Concat(plugs.Entities()[0].GetProperty("actions").EnumerateArray()
                .Select(action => action.GetProperty("name").GetString()))));
    }

    [Fact]
    public async Task ReadersAreOfferedNoAction()
    {
        var token = await ReaderTokenAsync(factory, _client);
        await _data.CreateAsync();

        using var response = await SendAsync(_client, HttpMethod.Get, PlugsPath, token);

        var plugs = await ReadAsync(response);
        Assert.Equal((0, null), (plugs.ActionNames().Length, plugs.EntityActionHref(0, "update-hacking-plug")));
    }

    [Theory]
    [InlineData("POST", "")]
    [InlineData("PUT", "/{0}")]
    [InlineData("POST", "/{0}/code")]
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

    private static async Task<JsonValueKind> CodeKindAsync(HttpResponseMessage response) =>
        (await ReadAsync(response)).Root.GetProperty("properties").TryGetProperty("code", out var code)
            ? code.ValueKind
            : JsonValueKind.Null;
}
