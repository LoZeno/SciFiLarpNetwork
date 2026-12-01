using SciFiLarpNetwork.Backend.Application.Substances;
using SciFiLarpNetwork.Backend.Domain.Substances;
using SciFiLarpNetwork.Backend.Tests.Integration.Api;
using SciFiLarpNetwork.Backend.Tests.Integration.Items;

namespace SciFiLarpNetwork.Backend.Tests.Integration.Substances;

[Collection("Backend database integration")]
public sealed class SubstanceTypeServiceTests(AdministratorAuthenticationFactory factory) : IAsyncLifetime
{
    private readonly SubstanceTestData data = new(factory);

    private static CancellationToken Token => SubstanceTestData.Token;

    private ISubstanceTypeService Types => data.Types;

    public async ValueTask InitializeAsync() => await factory.ResetAsync();

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;

    [Fact]
    public async Task CreatedTypeHasItsNameAndRole()
    {
        var result = await Types.CreateSubstanceTypeAsync("  Nerve agent  ", SubstanceRole.Toxin, Token);

        Assert.Equal(new SubstanceTypeSummary(result.Value!.SubstanceTypeId, "Nerve agent", SubstanceRole.Toxin, false, 1), result.Value);
    }

    [Fact]
    public async Task UnknownRoleIsRejected()
    {
        var result = await Types.CreateSubstanceTypeAsync("Nerve agent", (SubstanceRole)99, Token);

        Assert.Equal(SubstanceOutcome.InvalidRole, result.Outcome);
    }

    [Fact]
    public async Task BlankNameIsRejected()
    {
        var result = await Types.CreateSubstanceTypeAsync("   ", SubstanceRole.Toxin, Token);

        Assert.Equal(SubstanceOutcome.InvalidName, result.Outcome);
    }

    [Fact]
    public async Task DuplicateNameIsRejectedWhateverTheRole()
    {
        await data.TypeAsync("Stim", SubstanceRole.Drug);

        var result = await Types.CreateSubstanceTypeAsync("STIM", SubstanceRole.Medicine, Token);

        Assert.Equal(SubstanceOutcome.NameAlreadyUsed, result.Outcome);
    }

    [Fact]
    public async Task SubstanceTypeMayShareAnItemTypesName()
    {
        await new ItemTestData(factory).TypeAsync("Tool");

        var result = await Types.CreateSubstanceTypeAsync("Tool", SubstanceRole.Ingredient, Token);

        Assert.Equal(SubstanceOutcome.Succeeded, result.Outcome);
    }

    [Fact]
    public async Task RenameKeepsTheRole()
    {
        var type = await data.TypeAsync("Stim", SubstanceRole.Drug);

        var result = await Types.RenameSubstanceTypeAsync(type.SubstanceTypeId, type.Version, "Booster", Token);

        Assert.Equal(("Booster", SubstanceRole.Drug, 2L), (result.Value!.Name, result.Value.Role, result.Value.Version));
    }

    [Fact]
    public async Task StaleRenameIsRejected()
    {
        var type = await data.TypeAsync("Stim", SubstanceRole.Drug);
        await Types.RenameSubstanceTypeAsync(type.SubstanceTypeId, type.Version, "Booster", Token);

        var result = await Types.RenameSubstanceTypeAsync(type.SubstanceTypeId, type.Version, "Rush", Token);

        Assert.Equal(SubstanceOutcome.StaleVersion, result.Outcome);
    }

    [Fact]
    public async Task RenameToAnotherTypesNameIsRejected()
    {
        await data.TypeAsync("Stim", SubstanceRole.Drug);
        var type = await data.TypeAsync("Booster", SubstanceRole.Drug);

        var result = await Types.RenameSubstanceTypeAsync(type.SubstanceTypeId, type.Version, "stim", Token);

        Assert.Equal(SubstanceOutcome.NameAlreadyUsed, result.Outcome);
    }

    [Fact]
    public async Task ArchivedTypesAreHiddenByDefaultAndListedOnRequest()
    {
        await data.TypeAsync("Stim", SubstanceRole.Drug);
        var archived = await data.TypeAsync("Antidote", SubstanceRole.Medicine);
        await Types.ArchiveSubstanceTypeAsync(archived.SubstanceTypeId, Token);

        var shown = await Types.GetSubstanceTypesAsync(includeArchived: false, Token);
        var all = await Types.GetSubstanceTypesAsync(includeArchived: true, Token);

        Assert.Equal(("Stim", "Antidote,Stim"),
            (string.Join(',', shown.Select(type => type.Name)), string.Join(',', all.Select(type => type.Name))));
    }

    [Fact]
    public async Task UnarchivedTypeIsActiveAgain()
    {
        var type = await data.TypeAsync("Stim", SubstanceRole.Drug);
        await Types.ArchiveSubstanceTypeAsync(type.SubstanceTypeId, Token);

        var result = await Types.UnarchiveSubstanceTypeAsync(type.SubstanceTypeId, Token);

        Assert.False(result.Value!.IsArchived);
    }

    [Fact]
    public async Task ArchivingAnUnknownTypeIsNotFound()
    {
        var result = await Types.ArchiveSubstanceTypeAsync(Guid.NewGuid(), Token);

        Assert.Equal(SubstanceOutcome.NotFound, result.Outcome);
    }

    [Fact]
    public async Task UnknownTypeIsNull()
    {
        Assert.Null(await Types.GetSubstanceTypeAsync(Guid.NewGuid(), Token));
    }
}
