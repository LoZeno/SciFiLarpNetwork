using System.Net;
using System.Reflection;
using System.Text.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.DependencyInjection;
using SciFiLarpNetwork.Backend.Api.About;
using SciFiLarpNetwork.Backend.Tests.Integration.Api.Fixtures;
using SciFiLarpNetwork.Common.Siren;

namespace SciFiLarpNetwork.Backend.Tests.Integration.Api;

/// <summary>The product name, version, copyright and licence the About page shows (WEBFORM-37).</summary>
[Collection("Api database")]
public sealed class AboutApiTests(ApiApplicationFactory factory) : IClassFixture<ApiApplicationFactory>
{
    private const string AboutPath = "/local/api/v1/about";
    private const string RepositoryUrl = "https://github.com/LoZeno/SciFiLarpNetwork";

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Fact]
    public async Task VersionRootLinksAboutForAnonymousCallers()
    {
        using var client = factory.CreateClient();

        var version = await GetAsync(client, "/local/api/v1");

        Assert.Equal(AboutPath, LinkHref(version, SirenRelations.About));
    }

    [Fact]
    public async Task AboutIsOpenToAnonymousCallers()
    {
        using var client = factory.CreateClient();

        using var response = await client.GetAsync(AboutPath, Token);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task AboutShowsTheProductNameVersionCopyrightAndLicenceOfTheBuild()
    {
        using var client = factory.CreateClient();

        var about = await GetAsync(client, AboutPath);

        Assert.Equal(
            new
            {
                ProductName = "Sci-Fi LARP Network",
                Version = BuiltVersion(),
                Copyright = "© 2026 Luca \"Lo Zeno\" Zenari",
                License = "GPL-3.0-or-later"
            },
            new
            {
                ProductName = Property(about, "productName"),
                Version = Property(about, "version"),
                Copyright = Property(about, "copyright"),
                License = Property(about, "license")
            });
    }

    [Fact]
    public async Task AboutVersionNamesTheCommitWithItsShortIdentifier()
    {
        using var client = factory.CreateClient();

        var about = await GetAsync(client, AboutPath);

        Assert.Matches(@"^\d+\.\d+\.\d+(\+[0-9a-f]{7})?$", Property(about, "version"));
    }

    [Fact]
    public async Task AboutLinksTheSourceCodeUserGuideAndLicenceText()
    {
        using var client = factory.CreateClient();

        var about = await GetAsync(client, AboutPath);

        Assert.Equal(
            [
                $"help={RepositoryUrl}/wiki",
                $"license={RepositoryUrl}/blob/master/LICENSE",
                $"self={AboutPath}",
                "up=/local/api/v1",
                $"{SirenRelations.SourceCode}={RepositoryUrl}"
            ],
            LinkSnapshot(about));
    }

    [Fact]
    public async Task AboutLinkTitlesFollowTheRequestedLanguage()
    {
        using var client = factory.CreateClient();
        using var request = new HttpRequestMessage(HttpMethod.Get, AboutPath);
        request.Headers.AcceptLanguage.ParseAdd("it");

        using var response = await client.SendAsync(request, Token);
        var about = await ReadAsync(response);

        Assert.Equal(
            ["Codice sorgente", "Guida utente", "Testo della licenza"],
            about.GetProperty("links").EnumerateArray()
                .Where(link => link.TryGetProperty("title", out _))
                .Select(link => link.GetProperty("title").GetString())
                .Order(StringComparer.Ordinal));
    }

    [Fact]
    public async Task AboutRevealsNoMachineUserPathOrSettings()
    {
        var environment = factory.Services.GetRequiredService<IWebHostEnvironment>();
        using var client = factory.CreateClient();

        using var response = await client.GetAsync(AboutPath, Token);
        var body = await response.Content.ReadAsStringAsync(Token);

        Assert.Equal(
            new { MachineName = false, UserName = false, ContentRoot = false, Environment = false, ConnectionString = false },
            new
            {
                MachineName = body.Contains(Environment.MachineName, StringComparison.OrdinalIgnoreCase),
                UserName = body.Contains(Environment.UserName, StringComparison.OrdinalIgnoreCase),
                ContentRoot = body.Contains(JsonEncodedText.Encode(environment.ContentRootPath).Value, StringComparison.OrdinalIgnoreCase),
                Environment = body.Contains(environment.EnvironmentName, StringComparison.OrdinalIgnoreCase),
                ConnectionString = body.Contains("Host=", StringComparison.OrdinalIgnoreCase)
            });
    }

    /// <summary>The version the build stamped on the server, with its commit cut to the 7 characters Git shows.</summary>
    private static string BuiltVersion()
    {
        var informational = typeof(AboutController).Assembly
            .GetCustomAttribute<AssemblyInformationalVersionAttribute>()!.InformationalVersion;
        var parts = informational.Split('+', 2);
        return parts.Length == 1 ? parts[0] : $"{parts[0]}+{parts[1][..7]}";
    }

    private static async Task<JsonElement> GetAsync(HttpClient client, string path)
    {
        using var response = await client.GetAsync(path, Token);
        return await ReadAsync(response);
    }

    private static async Task<JsonElement> ReadAsync(HttpResponseMessage response)
    {
        using var document = await JsonDocument.ParseAsync(await response.Content.ReadAsStreamAsync(Token), cancellationToken: Token);
        return document.RootElement.Clone();
    }

    private static string Property(JsonElement entity, string name) =>
        entity.GetProperty("properties").GetProperty(name).GetString() ?? string.Empty;

    private static string? LinkHref(JsonElement entity, string relation) =>
        entity.GetProperty("links").EnumerateArray()
            .Where(link => link.GetProperty("rel").EnumerateArray().Any(rel => rel.GetString() == relation))
            .Select(link => link.GetProperty("href").GetString())
            .SingleOrDefault();

    private static string[] LinkSnapshot(JsonElement entity) =>
        [.. entity.GetProperty("links").EnumerateArray()
            .Select(link => $"{string.Join(',', link.GetProperty("rel").EnumerateArray().Select(rel => rel.GetString()))}={link.GetProperty("href").GetString()}")
            .Order(StringComparer.Ordinal)];
}
