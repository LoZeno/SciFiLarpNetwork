using Marten;
using Microsoft.Extensions.DependencyInjection;
using SciFiLarpNetwork.Backend.Domain.Events.SubstanceCopyEvents;
using SciFiLarpNetwork.Backend.Domain.Events.SubstanceEvents;
using SciFiLarpNetwork.Backend.Domain.Events.SubstanceTypeEvents;
using SciFiLarpNetwork.Backend.Domain.Substances;
using SciFiLarpNetwork.Backend.Tests.Integration.Api;
using SciFiLarpNetwork.Backend.Tests.Integration.Items;

namespace SciFiLarpNetwork.Backend.Tests.Integration.Substances;

/// <summary>Which events each substance command records on its stream, and that refused commands record none.</summary>
[Collection("Backend database integration")]
public sealed class SubstanceEventTests(AdministratorAuthenticationFactory factory) : IAsyncLifetime
{
    private readonly SubstanceTestData data = new(factory);

    private static CancellationToken Token => SubstanceTestData.Token;

    public async ValueTask InitializeAsync() => await factory.ResetAsync();

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;

    [Fact]
    public async Task SubstanceChangesAreRecordedAsEvents()
    {
        var salt = await data.IngredientAsync("Salt");
        var substance = await data.SubstanceAsync("Antidote");
        substance = (await data.Substances.UpdateSubstanceAsync(substance.SubstanceId, substance.Version,
            SubstanceTestData.Definition("Serum", substance.SubstanceTypeId, substance.RarityId), Token)).Value!;
        substance = (await data.Substances.AddIngredientAsync(substance.SubstanceId, substance.Version, salt.SubstanceId, 1, Token)).Value!;
        substance = (await data.Images.SetImageAsync(substance.SubstanceId, substance.Version, ItemTestImages.Png(), Token)).Value!;
        substance = (await data.Images.RemoveImageAsync(substance.SubstanceId, substance.Version, Token)).Value!;
        await data.Substances.ArchiveSubstanceAsync(substance.SubstanceId, Token);
        await data.Substances.UnarchiveSubstanceAsync(substance.SubstanceId, Token);

        Assert.Equal(
            [
                typeof(SubstanceCreated), typeof(SubstanceDetailsChanged), typeof(SubstanceRecipeChanged), typeof(SubstanceImageSet),
                typeof(SubstanceImageRemoved), typeof(SubstanceArchived), typeof(SubstanceUnarchived)
            ],
            await EventTypesAsync(substance.SubstanceId));
    }

    [Fact]
    public async Task CreationRecordsTheRoleOfTheType()
    {
        var substance = await data.SubstanceAsync("Poison", SubstanceRole.Toxin);

        await using var query = factory.Services.GetRequiredService<IDocumentStore>().QuerySession();
        var created = (SubstanceCreated)(await query.Events.FetchStreamAsync(substance.SubstanceId, token: Token))[0].Data;

        Assert.Equal(SubstanceRole.Toxin, created.Role);
    }

    [Fact]
    public async Task StaleEditRecordsNoEvent()
    {
        var substance = await data.SubstanceAsync("Antidote");
        await data.Substances.UpdateSubstanceAsync(substance.SubstanceId, substance.Version + 1,
            SubstanceTestData.Definition("Serum", substance.SubstanceTypeId, substance.RarityId), Token);

        Assert.Equal([typeof(SubstanceCreated)], await EventTypesAsync(substance.SubstanceId));
    }

    [Fact]
    public async Task RefusedRoleChangeRecordsNoEvent()
    {
        var substance = await data.SubstanceAsync("Antidote");
        var toxin = await data.TypeAsync("Nerve agent", SubstanceRole.Toxin);
        await data.Substances.UpdateSubstanceAsync(substance.SubstanceId, substance.Version,
            SubstanceTestData.Definition("Antidote", toxin.SubstanceTypeId, substance.RarityId), Token);

        Assert.Equal([typeof(SubstanceCreated)], await EventTypesAsync(substance.SubstanceId));
    }

    [Fact]
    public async Task RefusedNonIngredientRecordsNoEvent()
    {
        var serum = await data.SubstanceAsync("Serum");
        var substance = await data.SubstanceAsync("Antidote");
        await data.Substances.AddIngredientAsync(substance.SubstanceId, substance.Version, serum.SubstanceId, 1, Token);

        Assert.Equal([typeof(SubstanceCreated)], await EventTypesAsync(substance.SubstanceId));
    }

    [Fact]
    public async Task UnchangedEditRecordsNoEvent()
    {
        var substance = await data.SubstanceAsync("Antidote");
        await data.Substances.UpdateSubstanceAsync(substance.SubstanceId, substance.Version,
            SubstanceTestData.Definition("Antidote", substance.SubstanceTypeId, substance.RarityId), Token);

        Assert.Equal([typeof(SubstanceCreated)], await EventTypesAsync(substance.SubstanceId));
    }

    [Fact]
    public async Task CopyChangesAreRecordedAsEvents()
    {
        var substance = await data.SubstanceAsync("Antidote");
        await data.Prints.PrintAsync(Guid.NewGuid(), [substance.SubstanceId], 1, Token);
        var copy = (await data.Copies.GetCopiesAsync(substance.SubstanceId, Token))!.Single();
        await data.Copies.DeactivateCopyAsync(copy.CopyId, Token);
        await data.Copies.ReactivateCopyAsync(copy.CopyId, Token);

        Assert.Equal([typeof(SubstanceCopyPrinted), typeof(SubstanceCopyDeactivated), typeof(SubstanceCopyReactivated)],
            await EventTypesAsync(copy.CopyId));
    }

    [Fact]
    public async Task RepeatedPrintRecordsOnlyTheFirstPrint()
    {
        var substance = await data.SubstanceAsync("Antidote");
        var printId = Guid.NewGuid();
        await data.Prints.PrintAsync(printId, [substance.SubstanceId], 2, Token);
        await data.Prints.PrintAsync(printId, [substance.SubstanceId], 2, Token);

        Assert.Equal([typeof(SubstancePrintCreated)], await EventTypesAsync(printId));
    }

    [Fact]
    public async Task SubstanceTypeChangesAreRecordedAsEvents()
    {
        var type = await data.TypeAsync("Stim", SubstanceRole.Drug);
        await data.Types.RenameSubstanceTypeAsync(type.SubstanceTypeId, type.Version, "Booster", Token);
        await data.Types.ArchiveSubstanceTypeAsync(type.SubstanceTypeId, Token);
        await data.Types.UnarchiveSubstanceTypeAsync(type.SubstanceTypeId, Token);

        Assert.Equal(
            [typeof(SubstanceTypeCreated), typeof(SubstanceTypeRenamed), typeof(SubstanceTypeArchived), typeof(SubstanceTypeUnarchived)],
            await EventTypesAsync(type.SubstanceTypeId));
    }

    private async Task<Type[]> EventTypesAsync(Guid streamId)
    {
        await using var query = factory.Services.GetRequiredService<IDocumentStore>().QuerySession();
        return [.. (await query.Events.FetchStreamAsync(streamId, token: Token)).Select(stored => stored.EventType)];
    }
}
