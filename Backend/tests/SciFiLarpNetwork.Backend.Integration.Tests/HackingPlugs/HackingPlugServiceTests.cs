using JasperFx;
using Marten;
using SciFiLarpNetwork.Backend.Application.HackingPlugs;
using SciFiLarpNetwork.Backend.Domain.Events.HackingPlugEvents;
using SciFiLarpNetwork.Backend.Domain.HackingPlugs;
using SciFiLarpNetwork.Backend.Infrastructure.HackingPlugs.HackingPlugDocuments;
using SciFiLarpNetwork.Backend.Tests.Integration.Api;
using static SciFiLarpNetwork.Backend.Tests.Integration.HackingPlugs.HackingPlugTestData;

namespace SciFiLarpNetwork.Backend.Tests.Integration.HackingPlugs;

[Collection("HackingPlugs database")]
public sealed class HackingPlugServiceTests(AdministratorAuthenticationFactory factory) : IAsyncLifetime
{
    private readonly HackingPlugTestData _data = new(factory);

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    public async ValueTask InitializeAsync() => await factory.ResetAsync();

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;

    [Fact]
    public async Task CreatedPlugIsTrimmedAndStartsAtVersionOne()
    {
        var plugId = Guid.NewGuid();

        var result = await _data.Plugs.CreatePlugAsync(plugId, Spike with { Name = "  Spike  " }, Token);

        Assert.Equal(
            new PlugSummary(plugId, "Spike", PlugKind.Guarantee, 5, null, null, PlugUsageMode.Limited, 3, false, 1),
            result.Value!.Plug);
    }

    [Fact]
    public async Task CreatedPlugHasACodeInFourGroups() =>
        Assert.Matches("^[A-Z0-9]{4}(-[A-Z0-9]{4}){3}$", (await _data.CreateAsync()).Code);

    [Fact]
    public async Task BoostPlugKeepsItsFraction()
    {
        var plug = (await _data.CreateAsync(Spike with { Power = PlugPower.Boost(1.25m, 7) })).Plug;

        Assert.Equal((PlugKind.Boost, null, 1.25m, 7), (plug.Kind, plug.Level, plug.BoostLevels, plug.CeilingDifficulty));
    }

    [Fact]
    public async Task PlugNeedsAnIdentifier() =>
        Assert.Equal(PlugOutcome.InvalidPlugId, (await _data.Plugs.CreatePlugAsync(Guid.Empty, Spike, Token)).Outcome);

    [Fact]
    public async Task InvalidPlugIsRefused() =>
        Assert.Equal(PlugOutcome.InvalidRemainingUses,
            (await _data.Plugs.CreatePlugAsync(Guid.NewGuid(), Spike with { RemainingUses = 1 }, Token)).Outcome);

    [Fact]
    public async Task RepeatedCreationReturnsThePlugWithoutItsCode()
    {
        var plug = (await _data.CreateAsync()).Plug;

        var repeated = await _data.Plugs.CreatePlugAsync(plug.PlugId, Spike, Token);

        Assert.Equal(new PlugWithCode(plug, null), repeated.Value);
    }

    [Fact]
    public async Task CreationThatLosesToItsOwnCopyReturnsThePlugWithoutItsCode()
    {
        var plugId = Guid.NewGuid();
        PlugWithCode? copy = null;
        factory.NextCommit.ArmBeforeSaveOf<HackingPlugCreated>(async () =>
            copy = (await _data.Plugs.CreatePlugAsync(plugId, Spike, Token)).Value);

        var result = await _data.Plugs.CreatePlugAsync(plugId, Spike, Token);

        Assert.Equal(copy! with { Code = null }, result.Value);
    }

    [Fact]
    public async Task RepeatedCreationWithOtherValuesIsRefused()
    {
        var plug = (await _data.CreateAsync()).Plug;

        var repeated = await _data.Plugs.CreatePlugAsync(plug.PlugId, Spike with { RemainingUses = 4 }, Token);

        Assert.Equal(PlugOutcome.PlugIdInUse, repeated.Outcome);
    }

    [Fact]
    public async Task IdentifierOfAnotherStreamIsRefused()
    {
        var challengeId = Guid.NewGuid();
        await using var session = _data.OpenSession();
        StartChallenge(session, challengeId, "Other");
        await session.SaveChangesAsync(Token);

        var result = await _data.Plugs.CreatePlugAsync(challengeId, Spike, Token);

        Assert.Equal(PlugOutcome.PlugIdInUse, result.Outcome);
    }

    [Fact]
    public async Task NameOfAnArchivedPlugIsStillUsed()
    {
        var plug = (await _data.CreateAsync()).Plug;
        await _data.Plugs.ArchivePlugAsync(plug.PlugId, Token);

        var result = await _data.Plugs.CreatePlugAsync(Guid.NewGuid(), Spike with { Name = "SPIKE" }, Token);

        Assert.Equal(PlugOutcome.NameAlreadyUsed, result.Outcome);
    }

    [Fact]
    public async Task NameTakenWhileThePlugIsSavedIsRefused()
    {
        factory.NextCommit.ArmBeforeSaveOf<HackingPlugCreated>(async () => await _data.CreateAsync());

        var result = await _data.Plugs.CreatePlugAsync(Guid.NewGuid(), Spike, Token);

        Assert.Equal(PlugOutcome.NameAlreadyUsed, result.Outcome);
    }

    [Fact]
    public async Task UpdatedPlugHasItsNewValues()
    {
        var plug = (await _data.CreateAsync()).Plug;

        var result = await _data.Plugs.UpdatePlugAsync(plug.PlugId, plug.Version,
            new PlugDefinition("Booster", PlugPower.Boost(2.5m, 9), PlugUsageMode.Permanent, null), Token);

        Assert.Equal(
            new PlugSummary(plug.PlugId, "Booster", PlugKind.Boost, null, 2.5m, 9, PlugUsageMode.Permanent, null, false, 2),
            result.Value);
    }

    [Fact]
    public async Task UpdateWithoutAChangeAddsNoEvent()
    {
        var plug = (await _data.CreateAsync()).Plug;

        var result = await _data.Plugs.UpdatePlugAsync(plug.PlugId, plug.Version, Spike, Token);

        Assert.Equal(plug, result.Value);
    }

    [Fact]
    public async Task UpdateBasedOnOlderUsesIsStale()
    {
        var created = await _data.CreateAsync();
        await _data.UseAsync(created.Code);

        var result = await _data.Plugs.UpdatePlugAsync(created.Plug.PlugId, created.Plug.Version,
            Spike with { RemainingUses = 9 }, Token);

        Assert.Equal(PlugOutcome.StaleVersion, result.Outcome);
    }

    [Fact]
    public async Task UpdateThatLosesToAUseIsStale()
    {
        var created = await _data.CreateAsync();
        factory.NextCommit.ArmBeforeSaveOf<HackingPlugDetailsChanged>(async () => await _data.UseAsync(created.Code));

        var result = await _data.Plugs.UpdatePlugAsync(created.Plug.PlugId, created.Plug.Version,
            Spike with { RemainingUses = 9 }, Token);

        Assert.Equal(PlugOutcome.StaleVersion, result.Outcome);
    }

    [Fact]
    public async Task InvalidUpdateIsRefused()
    {
        var plug = (await _data.CreateAsync()).Plug;

        var result = await _data.Plugs.UpdatePlugAsync(plug.PlugId, plug.Version, Spike with { RemainingUses = -1 }, Token);

        Assert.Equal(PlugOutcome.InvalidRemainingUses, result.Outcome);
    }

    [Fact]
    public async Task RenamingToAnotherPlugsNameIsRefused()
    {
        await _data.CreateAsync();
        var other = (await _data.CreateAsync(Spike with { Name = "Needle" })).Plug;

        var result = await _data.Plugs.UpdatePlugAsync(other.PlugId, other.Version, Spike with { Name = "spike" }, Token);

        Assert.Equal(PlugOutcome.NameAlreadyUsed, result.Outcome);
    }

    [Fact]
    public async Task NameTakenWhileARenameIsSavedIsRefused()
    {
        var other = (await _data.CreateAsync(Spike with { Name = "Needle" })).Plug;
        factory.NextCommit.ArmBeforeSaveOf<HackingPlugDetailsChanged>(async () => await _data.CreateAsync());

        var result = await _data.Plugs.UpdatePlugAsync(other.PlugId, other.Version, Spike, Token);

        Assert.Equal(PlugOutcome.NameAlreadyUsed, result.Outcome);
    }

    [Fact]
    public async Task UnknownPlugCannotBeUpdated() =>
        Assert.Equal(PlugOutcome.NotFound, (await _data.Plugs.UpdatePlugAsync(Guid.NewGuid(), 1, Spike, Token)).Outcome);

    [Fact]
    public async Task RegeneratedCodeWorks()
    {
        var plug = (await _data.CreateAsync()).Plug;

        var regenerated = await _data.Plugs.RegenerateCodeAsync(plug.PlugId, plug.Version, Token);

        Assert.Null((await _data.UseAsync(regenerated.Value!.Code)).Refusal);
    }

    [Fact]
    public async Task RegeneratingStopsTheOldCode()
    {
        var created = await _data.CreateAsync();

        await _data.Plugs.RegenerateCodeAsync(created.Plug.PlugId, created.Plug.Version, Token);

        Assert.Equal(PlugUseRefusal.UnknownPlug, (await _data.UseAsync(created.Code)).Refusal);
    }

    [Fact]
    public async Task RegeneratingFromAStaleVersionIsRefused()
    {
        var plug = (await _data.CreateAsync()).Plug;
        await _data.Plugs.RegenerateCodeAsync(plug.PlugId, plug.Version, Token);

        Assert.Equal(PlugOutcome.StaleVersion,
            (await _data.Plugs.RegenerateCodeAsync(plug.PlugId, plug.Version, Token)).Outcome);
    }

    [Fact]
    public async Task RegeneratingThatLosesToAUseKeepsTheOldCode()
    {
        var created = await _data.CreateAsync();
        factory.NextCommit.ArmBeforeSaveOf<HackingPlugCodeRegenerated>(async () => await _data.UseAsync(created.Code));

        await _data.Plugs.RegenerateCodeAsync(created.Plug.PlugId, created.Plug.Version, Token);

        Assert.Null((await _data.UseAsync(created.Code)).Refusal);
    }

    [Fact]
    public async Task UnknownPlugGetsNoCode() =>
        Assert.Equal(PlugOutcome.NotFound, (await _data.Plugs.RegenerateCodeAsync(Guid.NewGuid(), 1, Token)).Outcome);

    [Fact]
    public async Task ArchivedPlugIsListedOnlyOnRequest()
    {
        await _data.CreateAsync(Spike with { Name = "Needle" });
        var spike = (await _data.CreateAsync()).Plug;
        await _data.Plugs.ArchivePlugAsync(spike.PlugId, Token);

        var lists = (await NamesAsync(includeArchived: false), await NamesAsync(includeArchived: true));

        Assert.Equal(("Needle", "Needle,Spike"), lists);
    }

    [Fact]
    public async Task ArchivingTwiceAddsOneEvent()
    {
        var plug = (await _data.CreateAsync()).Plug;
        await _data.Plugs.ArchivePlugAsync(plug.PlugId, Token);

        var result = await _data.Plugs.ArchivePlugAsync(plug.PlugId, Token);

        Assert.Equal(plug with { IsArchived = true, Version = 2 }, result.Value);
    }

    [Fact]
    public async Task UnarchivedPlugWorksAgain()
    {
        var created = await _data.CreateAsync();
        await _data.Plugs.ArchivePlugAsync(created.Plug.PlugId, Token);

        await _data.Plugs.UnarchivePlugAsync(created.Plug.PlugId, Token);

        Assert.Null((await _data.UseAsync(created.Code)).Refusal);
    }

    [Fact]
    public async Task UnknownPlugCannotBeArchived() =>
        Assert.Equal(PlugOutcome.NotFound, (await _data.Plugs.ArchivePlugAsync(Guid.NewGuid(), Token)).Outcome);

    [Fact]
    public async Task StoreRefusesTwoPlugsWithTheSameCode()
    {
        await using var session = _data.OpenSession();
        session.Store(new HackingPlugSecretDocument(Guid.NewGuid(), "same"), new HackingPlugSecretDocument(Guid.NewGuid(), "same"));

        Assert.IsType<DocumentAlreadyExistsException>(await Record.ExceptionAsync(() => session.SaveChangesAsync(Token)));
    }

    private async Task<string> NamesAsync(bool includeArchived) =>
        string.Join(',', (await _data.Plugs.GetPlugsAsync(includeArchived, Token)).Select(plug => plug.Name));
}
