using System.Net;
using System.Text.Json;
using Marten;
using Microsoft.Extensions.DependencyInjection;
using SciFiLarpNetwork.Backend.Application.Conditions;
using SciFiLarpNetwork.Backend.Domain.Events.ConditionEvents;
using SciFiLarpNetwork.Backend.Infrastructure.Conditions.ConditionDocuments;
using SciFiLarpNetwork.Backend.Tests.Integration.Api;
using SciFiLarpNetwork.Backend.Tests.Integration.Devices;
using static SciFiLarpNetwork.Backend.Tests.Integration.Devices.DeviceApi;

namespace SciFiLarpNetwork.Backend.Tests.Integration.Conditions;

/// <summary>The sample codes of conditions, edited over HTTP (WEBFORM-06).</summary>
[Collection("Conditions database")]
public sealed class ConditionSampleCodesApiTests(AdministratorAuthenticationFactory factory) : IAsyncLifetime
{
    private const string ConditionsPath = "/local/api/v1/conditions";

    private HttpClient client = null!;
    private string token = "";

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    private IConditionService Conditions => factory.Services.GetRequiredService<IConditionService>();

    public async ValueTask InitializeAsync()
    {
        await factory.ResetAsync();
        client = factory.CreateClient();
        await factory.BootstrapAdministratorAsync();
        token = await AdministratorAuthenticationFactory.SignInAsync(client, "local-admin-password-1");
    }

    public ValueTask DisposeAsync()
    {
        client.Dispose();
        return ValueTask.CompletedTask;
    }

    [Fact]
    public async Task SavedCodesAreInUpperCaseOnceEachAndInOrder()
    {
        using var response = await CreateAsync("Fever", " xk42 ", "AB1", "XK42");

        Assert.Equal(["AB1", "XK42"], await CodesAsync(response));
    }

    [Theory]
    [InlineData("XK")]
    [InlineData("XK-42")]
    [InlineData("0123456789ABCDEFG")]
    [InlineData(null)]
    public async Task MalformedCodeIsRefused(string? code)
    {
        using var response = await CreateAsync("Fever", "XK42", code);

        Assert.Equal(new ErrorSnapshot(HttpStatusCode.BadRequest, "errors.invalidSampleCode"), await ErrorAsync(response));
    }

    [Fact]
    public async Task MissingCodesAreAValidationErrorSoNoneIsRemovedByMistake()
    {
        var fever = await CreatedAsync("Fever", "XK42");

        using var response = await AdministratorAuthenticationFactory.SendAuthorizedJsonAsync(client, HttpMethod.Put,
            $"{ConditionsPath}/{fever.ConditionId:D}", token,
            new { version = fever.Version, name = "Fever", description = "Hot" });

        Assert.Equal(new ErrorSnapshot(HttpStatusCode.BadRequest, "errors.validation"), await ErrorAsync(response));
    }

    [Fact]
    public async Task CodeOfAnotherConditionIsRefusedIgnoringCase()
    {
        await CreatedAsync("Fever", "XK42");

        using var response = await CreateAsync("Rash", "xk42");

        Assert.Equal(new ErrorSnapshot(HttpStatusCode.Conflict, "errors.sampleCodeAlreadyUsed"), await ErrorAsync(response));
    }

    [Fact]
    public async Task RefusedCodeIsNamedWithTheConditionThatHasIt()
    {
        await CreatedAsync("Fever", "XK42");

        using var response = await CreateAsync("Rash", "AB1", "xk42");

        var error = await ReadAsync(response);
        var details = error.Property("errors");
        Assert.Equal(("XK42", "Fever", "The condition Fever already has the code XK42."),
            (details.GetProperty("sampleCode")[0].GetString(), details.GetProperty("sampleCodeHolder")[0].GetString(),
                error.Property("detail").GetString()));
    }

    [Fact]
    public async Task CodeOfAnArchivedConditionIsRefusedOnAnEdit()
    {
        var fever = await CreatedAsync("Fever", "XK42");
        await Conditions.ArchiveConditionAsync(fever.ConditionId, Token);
        var rash = await CreatedAsync("Rash");

        using var response = await UpdateAsync(rash, "XK42");

        Assert.Equal(new ErrorSnapshot(HttpStatusCode.Conflict, "errors.sampleCodeAlreadyUsed"), await ErrorAsync(response));
    }

    [Fact]
    public async Task EditReplacesTheCodes()
    {
        var fever = await CreatedAsync("Fever", "XK42", "AB1");

        using var response = await UpdateAsync(fever, "XK42", "ZZ9");

        Assert.Equal(["XK42", "ZZ9"], await CodesAsync(response));
    }

    [Fact]
    public async Task EditThatChangesNothingRecordsNothing()
    {
        var fever = await CreatedAsync("Fever", "XK42");

        using var response = await UpdateAsync(fever, "xk42");

        Assert.Equal(fever.Version, (await ReadAsync(response)).Property("version").GetInt64());
    }

    [Fact]
    public async Task RemovedCodeCanBeGivenToAnotherCondition()
    {
        var fever = await CreatedAsync("Fever", "XK42");
        using var removed = await UpdateAsync(fever);

        using var response = await CreateAsync("Rash", "XK42");

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
    }

    [Fact]
    public async Task OfTwoConditionsSavedAtTheSameMomentWithOneCodeOnlyOneSucceeds()
    {
        var fever = await CreatedAsync("Fever");
        var rash = await CreatedAsync("Rash");
        HttpStatusCode? meanwhile = null;
        factory.NextCommit.ArmBeforeSaveOf<ConditionSampleCodeAdded>(async () =>
        {
            using var other = await UpdateAsync(rash, "XK42");
            meanwhile = other.StatusCode;
        });

        using var response = await UpdateAsync(fever, "XK42");

        Assert.Equal((HttpStatusCode.OK, new ErrorSnapshot(HttpStatusCode.Conflict, "errors.sampleCodeAlreadyUsed")),
            (meanwhile, await ErrorAsync(response)));
    }

    [Fact]
    public async Task ConditionStoredBeforeSampleCodesExistedHasNone()
    {
        var fever = await CreatedAsync("Fever");
        var store = factory.Services.GetRequiredService<IDocumentStore>();
        await using (var session = store.LightweightSession())
        {
            var table = store.Options.FindOrResolveDocumentType(typeof(ConditionDocument)).TableName.QualifiedName;
            session.QueueSqlCommand($"update {table} set data = data - 'SampleCodes'");
            await session.SaveChangesAsync(Token);
        }

        Assert.Empty((await Conditions.GetConditionAsync(fever.ConditionId, Token))!.SampleCodes);
    }

    private Task<HttpResponseMessage> CreateAsync(string name, params string?[] sampleCodes) =>
        AdministratorAuthenticationFactory.SendAuthorizedJsonAsync(client, HttpMethod.Post, ConditionsPath, token,
            new { name, description = $"{name} description", sampleCodes });

    private Task<HttpResponseMessage> UpdateAsync(ConditionSummary condition, params string[] sampleCodes) =>
        AdministratorAuthenticationFactory.SendAuthorizedJsonAsync(client, HttpMethod.Put,
            $"{ConditionsPath}/{condition.ConditionId:D}", token,
            new { version = condition.Version, name = condition.Name, description = condition.Description, sampleCodes });

    private async Task<ConditionSummary> CreatedAsync(string name, params string[] sampleCodes) =>
        (await Conditions.CreateConditionAsync(
            new ConditionDefinition(name, $"{name} description") { SampleCodes = sampleCodes }, Token)).Value!;

    private static async Task<string?[]> CodesAsync(HttpResponseMessage response) =>
        [.. (await ReadAsync(response)).Property("sampleCodes").EnumerateArray().Select(code => code.GetString())];
}
