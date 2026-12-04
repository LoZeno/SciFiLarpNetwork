using JasperFx;
using Marten;
using Microsoft.Extensions.DependencyInjection;
using SciFiLarpNetwork.Backend.Application.Conditions;
using SciFiLarpNetwork.Backend.Domain.Events.ConditionEvents;
using SciFiLarpNetwork.Backend.Domain.Skills;
using SciFiLarpNetwork.Backend.Infrastructure.Conditions.ConditionDocuments;
using SciFiLarpNetwork.Backend.Tests.Integration.Api;

namespace SciFiLarpNetwork.Backend.Tests.Integration.Conditions;

[Collection("Backend database integration")]
public sealed class ConditionServiceTests(AdministratorAuthenticationFactory factory) : IAsyncLifetime
{
    private IConditionService Conditions => factory.Services.GetRequiredService<IConditionService>();

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    public async ValueTask InitializeAsync() => await factory.ResetAsync();

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;

    [Fact]
    public async Task CreatedConditionIsTrimmedAndStartsAtVersionOne()
    {
        var result = await Conditions.CreateConditionAsync(new ConditionDefinition("  Fever  ", "  Feels weak  "), Token);

        Assert.Equal(
            new { Outcome = ConditionOutcome.Succeeded, Name = "Fever", Description = "Feels weak", IsArchived = false, Version = 1L },
            new { result.Outcome, result.Value!.Name, result.Value.Description, result.Value.IsArchived, result.Value.Version });
    }

    [Fact]
    public async Task ConditionWithoutADescriptionIsRejected()
    {
        var result = await Conditions.CreateConditionAsync(new ConditionDefinition("Fever", " "), Token);

        Assert.Equal(ConditionOutcome.InvalidDescription, result.Outcome);
    }

    [Fact]
    public async Task DuplicateNameIsRejectedIgnoringCaseEvenWhenArchived()
    {
        var fever = await CreateAsync("Fever");
        await Conditions.ArchiveConditionAsync(fever.ConditionId, Token);

        var result = await Conditions.CreateConditionAsync(new ConditionDefinition("FEVER", "Again"), Token);

        Assert.Equal(ConditionOutcome.NameAlreadyUsed, result.Outcome);
    }

    [Fact]
    public async Task ADuplicateNormalizedNameIsRejectedByTheStore()
    {
        await CreateAsync("Fever");
        var conditionId = Guid.NewGuid();
        await using var session = factory.Services.GetRequiredService<IDocumentStore>().LightweightSession();
        session.Events.StartStream<ConditionDocument>(conditionId,
            new ConditionCreated(conditionId, "FEVER", CatalogNames.Normalize("FEVER"), "Again", DateTimeOffset.UtcNow));

        var exception = await Record.ExceptionAsync(() => session.SaveChangesAsync(Token));

        Assert.IsType<DocumentAlreadyExistsException>(exception);
    }

    [Fact]
    public async Task UpdatedConditionHasNewDetailsAndVersion()
    {
        var fever = await CreateAsync("Fever");

        var result = await Conditions.UpdateConditionAsync(fever.ConditionId, fever.Version,
            new ConditionDefinition("High fever", "Feels very weak"), Token);

        Assert.Equal(
            new { Name = "High fever", Description = "Feels very weak", Version = 2L },
            new { result.Value!.Name, result.Value.Description, result.Value.Version });
    }

    [Fact]
    public async Task UpdateFromAStaleVersionIsRejected()
    {
        var fever = await CreateAsync("Fever");
        await Conditions.UpdateConditionAsync(fever.ConditionId, fever.Version, new ConditionDefinition("Chill", "Cold"), Token);

        var result = await Conditions.UpdateConditionAsync(fever.ConditionId, fever.Version,
            new ConditionDefinition("Heat", "Hot"), Token);

        Assert.Equal(ConditionOutcome.StaleVersion, result.Outcome);
    }

    [Fact]
    public async Task RenamingToAnotherConditionsNameIsRejected()
    {
        await CreateAsync("Fever");
        var rash = await CreateAsync("Rash");

        var result = await Conditions.UpdateConditionAsync(rash.ConditionId, rash.Version,
            new ConditionDefinition("fever", "Itches"), Token);

        Assert.Equal(ConditionOutcome.NameAlreadyUsed, result.Outcome);
    }

    [Fact]
    public async Task UpdatingAnUnknownConditionReportsNotFound()
    {
        var result = await Conditions.UpdateConditionAsync(Guid.NewGuid(), 1, new ConditionDefinition("Fever", "Hot"), Token);

        Assert.Equal(ConditionOutcome.NotFound, result.Outcome);
    }

    [Fact]
    public async Task ArchivedConditionIsListedOnlyWhenRequested()
    {
        var fever = await CreateAsync("Fever");
        await CreateAsync("Rash");

        await Conditions.ArchiveConditionAsync(fever.ConditionId, Token);

        Assert.Equal(
            new { Active = "Rash", All = "Fever:True,Rash:False" },
            new
            {
                Active = string.Join(",", (await Conditions.GetConditionsAsync(false, Token)).Select(condition => condition.Name)),
                All = string.Join(",",
                    (await Conditions.GetConditionsAsync(true, Token)).Select(condition => $"{condition.Name}:{condition.IsArchived}"))
            });
    }

    [Fact]
    public async Task UnarchivedConditionIsActiveAgain()
    {
        var fever = await CreateAsync("Fever");
        await Conditions.ArchiveConditionAsync(fever.ConditionId, Token);

        var result = await Conditions.UnarchiveConditionAsync(fever.ConditionId, Token);

        Assert.False(result.Value!.IsArchived);
    }

    [Fact]
    public async Task ArchivingAnUnknownConditionReportsNotFound()
    {
        var result = await Conditions.ArchiveConditionAsync(Guid.NewGuid(), Token);

        Assert.Equal(ConditionOutcome.NotFound, result.Outcome);
    }

    [Fact]
    public async Task ConditionsAreListedByName()
    {
        await CreateAsync("Rash");
        await CreateAsync("blight");
        await CreateAsync("Fever");

        var names = (await Conditions.GetConditionsAsync(false, Token)).Select(condition => condition.Name);

        Assert.Equal(["blight", "Fever", "Rash"], names);
    }

    private async Task<ConditionSummary> CreateAsync(string name) =>
        (await Conditions.CreateConditionAsync(new ConditionDefinition(name, $"{name} description"), Token)).Value!;
}
