using System.Net;
using System.Text.Json;
using SciFiLarpNetwork.Backend.Application.Administration;
using SciFiLarpNetwork.Common.Siren;
using static SciFiLarpNetwork.Backend.Tests.Integration.Api.AdministratorAuthenticationFactory;

namespace SciFiLarpNetwork.Backend.Tests.Integration.Api;

/// <summary>The SPEC-28 account directory contract: the listing, the stable error codes, and lost races.</summary>
[Collection("Backend database integration")]
public sealed class AdministratorAccountApiTests(AdministratorAuthenticationFactory factory) : IAsyncLifetime
{
    private const string AccountsPath = "/local/api/v1/admin/accounts";
    private const string FirstPassword = "local-admin-password-1";
    private const string SecondPassword = "second-admin-password-1";

    public async ValueTask InitializeAsync() => await factory.ResetAsync();

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;

    [Fact]
    public async Task AccountsNavigationLinkCarriesTheAccountsRelation()
    {
        using var client = factory.CreateClient();
        var token = await BootstrapAndSignInAsync(client);

        using var response = await SendAuthorizedAsync(client, HttpMethod.Get, "/local/api/v1", token);

        using var body = await ReadBodyAsync(response);
        Assert.Contains(SirenRelations.AdministratorAccounts, body.RootElement.GetProperty("links").EnumerateArray()
            .Where(link => link.GetProperty("href").GetString() == AccountsPath)
            .SelectMany(link => link.GetProperty("rel").EnumerateArray().Select(rel => rel.GetString())));
    }

    [Fact]
    public async Task DirectoryListsEachAccountWithItsOwnLink()
    {
        using var client = factory.CreateClient();
        var (token, readerId) = await factory.PrepareReaderWithTokenAsync(client);
        var adminId = (await factory.LoadAccountDocumentsAsync()).Single(account => account.Id != readerId).Id;

        using var response = await SendAuthorizedAsync(client, HttpMethod.Get, AccountsPath, token);

        using var body = await ReadBodyAsync(response);
        Assert.Equal(
            [
                ("auditor", AdministratorRoles.Reader, $"{AccountsPath}/{readerId:D}"),
                ("local-admin", AdministratorRoles.Administrator, $"{AccountsPath}/{adminId:D}")
            ],
            body.RootElement.GetProperty("entities").EnumerateArray().Select(entity => (
                entity.GetProperty("properties").GetProperty("userName").GetString(),
                entity.GetProperty("properties").GetProperty("role").GetString(),
                entity.GetProperty("href").GetString())));
    }

    [Fact]
    public async Task DirectoryGivesReadersNoActions()
    {
        using var client = factory.CreateClient();
        await factory.CreateReaderAccountAsync(client);
        var readerToken = await SignInReaderAsync(client);

        using var response = await SendAuthorizedAsync(client, HttpMethod.Get, AccountsPath, readerToken);

        using var body = await ReadBodyAsync(response);
        Assert.False(body.RootElement.TryGetProperty("actions", out _));
    }

    [Fact]
    public async Task AccountGivesReadersNoActions()
    {
        using var client = factory.CreateClient();
        var readerId = await factory.CreateReaderAccountAsync(client);
        var readerToken = await SignInReaderAsync(client);

        using var response = await SendAuthorizedAsync(client, HttpMethod.Get, $"{AccountsPath}/{readerId:D}", readerToken);

        using var body = await ReadBodyAsync(response);
        Assert.False(body.RootElement.TryGetProperty("actions", out _));
    }

    [Theory]
    [InlineData("-invalid", FirstPassword, AdministratorRoles.Reader, "errors.invalidUserName")]
    [InlineData("", FirstPassword, AdministratorRoles.Reader, "errors.invalidUserName")]
    [InlineData("valid-name", "too-short", AdministratorRoles.Reader, "errors.invalidPassword")]
    [InlineData("valid-name", "            ", AdministratorRoles.Reader, "errors.invalidPassword")]
    [InlineData("valid-name", FirstPassword, "superuser", "errors.invalidRole")]
    public async Task InvalidAccountInputReturnsItsCode(string userName, string password, string role, string code)
    {
        using var client = factory.CreateClient();
        var token = await BootstrapAndSignInAsync(client);

        using var response = await SendAuthorizedJsonAsync(client, HttpMethod.Post, AccountsPath, token,
            new { userName, password, role });

        Assert.Equal((HttpStatusCode.BadRequest, code), await ReadErrorAsync(response));
    }

    [Theory]
    [InlineData(65, 12, "errors.invalidUserName")]
    [InlineData(3, 129, "errors.invalidPassword")]
    public async Task AccountInputPastTheLengthLimitsReturnsItsCode(int userNameLength, int passwordLength, string code)
    {
        using var client = factory.CreateClient();
        var token = await BootstrapAndSignInAsync(client);

        using var response = await SendAuthorizedJsonAsync(client, HttpMethod.Post, AccountsPath, token,
            new { userName = new string('a', userNameLength), password = new string('p', passwordLength), role = AdministratorRoles.Reader });

        Assert.Equal((HttpStatusCode.BadRequest, code), await ReadErrorAsync(response));
    }

    [Theory]
    [InlineData(64, 12)]
    [InlineData(3, 128)]
    public async Task AccountInputAtTheLengthLimitsIsAccepted(int userNameLength, int passwordLength)
    {
        using var client = factory.CreateClient();
        var token = await BootstrapAndSignInAsync(client);

        using var response = await SendAuthorizedJsonAsync(client, HttpMethod.Post, AccountsPath, token,
            new { userName = new string('a', userNameLength), password = new string('p', passwordLength), role = AdministratorRoles.Reader });

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
    }

    [Fact]
    public async Task InvalidAccountInputCreatesNoAccount()
    {
        using var client = factory.CreateClient();
        var token = await BootstrapAndSignInAsync(client);

        using var _ = await SendAuthorizedJsonAsync(client, HttpMethod.Post, AccountsPath, token,
            new { userName = "valid-name", password = "too-short", role = AdministratorRoles.Reader });

        Assert.Single(await factory.LoadAccountDocumentsAsync());
    }

    [Fact]
    public async Task UsedNameReturnsNameAlreadyUsed()
    {
        using var client = factory.CreateClient();
        var (token, _) = await factory.PrepareReaderWithTokenAsync(client);

        using var response = await SendAuthorizedJsonAsync(client, HttpMethod.Post, AccountsPath, token,
            new { userName = "Auditor", password = SecondPassword, role = AdministratorRoles.Reader });

        Assert.Equal((HttpStatusCode.Conflict, "errors.nameAlreadyUsed"), await ReadErrorAsync(response));
    }

    [Fact]
    public async Task UnknownRoleChangeReturnsInvalidRole()
    {
        using var client = factory.CreateClient();
        var (token, readerId) = await factory.PrepareReaderWithTokenAsync(client);

        using var response = await SendAuthorizedJsonAsync(client, HttpMethod.Put, $"{AccountsPath}/{readerId:D}/role", token,
            new { role = "superuser" });

        Assert.Equal((HttpStatusCode.BadRequest, "errors.invalidRole"), await ReadErrorAsync(response));
    }

    [Fact]
    public async Task DemotingTheLastAdministratorReturnsLastAdministrator()
    {
        using var client = factory.CreateClient();
        var token = await BootstrapAndSignInAsync(client);
        var adminId = (await factory.LoadAccountDocumentsAsync()).Single().Id;

        using var response = await SendAuthorizedJsonAsync(client, HttpMethod.Put, $"{AccountsPath}/{adminId:D}/role", token,
            new { role = AdministratorRoles.Reader });

        Assert.Equal((HttpStatusCode.Conflict, "errors.lastAdministrator"), await ReadErrorAsync(response));
    }

    [Fact]
    public async Task ASelfDemotionAnswerOffersNoRoleChange()
    {
        using var client = factory.CreateClient();
        var (firstToken, _, firstId, _) = await TwoSignedInAdministratorsAsync(client);

        using var response = await SendAuthorizedJsonAsync(client, HttpMethod.Put, $"{AccountsPath}/{firstId:D}/role", firstToken,
            new { role = AdministratorRoles.Reader });

        using var body = await ReadBodyAsync(response);
        Assert.Equal(
            (HttpStatusCode.OK, false),
            (response.StatusCode, body.RootElement.TryGetProperty("actions", out _)));
    }

    [Fact]
    public async Task ADemotedAdministratorIsForbiddenToCreateAccounts()
    {
        using var client = factory.CreateClient();
        var (firstToken, secondToken, firstId, _) = await TwoSignedInAdministratorsAsync(client);
        using var demotion = await SendAuthorizedJsonAsync(client, HttpMethod.Put, $"{AccountsPath}/{firstId:D}/role", secondToken,
            new { role = AdministratorRoles.Reader });
        demotion.EnsureSuccessStatusCode();

        using var response = await SendAuthorizedJsonAsync(client, HttpMethod.Post, AccountsPath, firstToken,
            new { userName = "new-reader", password = SecondPassword, role = AdministratorRoles.Reader });

        Assert.Equal((HttpStatusCode.Forbidden, "errors.forbidden"), await ReadErrorAsync(response));
    }

    [Fact]
    public async Task ALostAccountCreationRaceReturnsConcurrentChange()
    {
        using var client = factory.CreateClient();
        var (firstToken, _, _, _) = await TwoSignedInAdministratorsAsync(client);

        var errors = await OverlapAsync(
            () => SendAuthorizedJsonAsync(client, HttpMethod.Post, AccountsPath, firstToken,
                new { userName = "reader-one", password = SecondPassword, role = AdministratorRoles.Reader }),
            () => SendAuthorizedJsonAsync(client, HttpMethod.Post, AccountsPath, firstToken,
                new { userName = "reader-two", password = SecondPassword, role = AdministratorRoles.Reader }));

        Assert.Equal([(HttpStatusCode.Created, null), (HttpStatusCode.Conflict, "errors.concurrentChange")], errors);
    }

    [Fact]
    public async Task ALostRoleChangeRaceReturnsConcurrentChange()
    {
        using var client = factory.CreateClient();
        var (firstToken, secondToken, _, _) = await TwoSignedInAdministratorsAsync(client);
        var readerOne = await CreateReaderAsync(client, firstToken, "reader-one");
        var readerTwo = await CreateReaderAsync(client, firstToken, "reader-two");

        var errors = await OverlapAsync(
            () => SendAuthorizedJsonAsync(client, HttpMethod.Put, $"{AccountsPath}/{readerOne:D}/role", firstToken,
                new { role = AdministratorRoles.Administrator }),
            () => SendAuthorizedJsonAsync(client, HttpMethod.Put, $"{AccountsPath}/{readerTwo:D}/role", secondToken,
                new { role = AdministratorRoles.Administrator }));

        Assert.Equal([(HttpStatusCode.OK, null), (HttpStatusCode.Conflict, "errors.concurrentChange")], errors);
    }

    /// <summary>
    /// Runs two requests whose every clock read waits for the other's, so both load before either saves, and returns
    /// each outcome in status-code order.
    /// </summary>
    private async Task<IReadOnlyList<(HttpStatusCode Status, string? Code)>> OverlapAsync(
        Func<Task<HttpResponseMessage>> first,
        Func<Task<HttpResponseMessage>> second)
    {
        using var overlap = new Barrier(2);
        factory.Clock.ReadBarrier = overlap;
        HttpResponseMessage[] responses;
        try
        {
            responses = await Task.WhenAll(Task.Run(first), Task.Run(second));
        }
        finally
        {
            factory.Clock.ReadBarrier = null;
        }

        var outcomes = new List<(HttpStatusCode, string?)>();
        foreach (var response in responses)
        {
            using (response)
            {
                outcomes.Add(response.IsSuccessStatusCode
                    ? (response.StatusCode, null)
                    : await ReadErrorAsync(response));
            }
        }

        return [.. outcomes.OrderBy(outcome => outcome.Item1)];
    }

    private async Task<string> BootstrapAndSignInAsync(HttpClient client)
    {
        await factory.BootstrapAdministratorAsync();
        return await SignInAsync(client, FirstPassword);
    }

    private async Task<(string FirstToken, string SecondToken, Guid FirstId, Guid SecondId)> TwoSignedInAdministratorsAsync(
        HttpClient client)
    {
        var firstToken = await BootstrapAndSignInAsync(client);
        var firstId = (await factory.LoadAccountDocumentsAsync()).Single().Id;
        using var created = await SendAuthorizedJsonAsync(client, HttpMethod.Post, AccountsPath, firstToken,
            new { userName = "second-admin", password = SecondPassword, role = AdministratorRoles.Administrator });
        created.EnsureSuccessStatusCode();
        using var body = await ReadBodyAsync(created);
        var secondId = body.RootElement.GetProperty("properties").GetProperty("accountId").GetGuid();
        return (firstToken, await SignInAsync(client, "second-admin", SecondPassword), firstId, secondId);
    }

    private static async Task<Guid> CreateReaderAsync(HttpClient client, string token, string userName)
    {
        using var response = await SendAuthorizedJsonAsync(client, HttpMethod.Post, AccountsPath, token,
            new { userName, password = SecondPassword, role = AdministratorRoles.Reader });
        response.EnsureSuccessStatusCode();
        using var body = await ReadBodyAsync(response);
        return body.RootElement.GetProperty("properties").GetProperty("accountId").GetGuid();
    }

    private static async Task<(HttpStatusCode Status, string? Code)> ReadErrorAsync(HttpResponseMessage response)
    {
        using var body = await ReadBodyAsync(response);
        return (response.StatusCode, body.RootElement.GetProperty("properties").GetProperty("code").GetString());
    }

    private static async Task<JsonDocument> ReadBodyAsync(HttpResponseMessage response) =>
        JsonDocument.Parse(await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
}
