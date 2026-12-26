using SciFiLarpNetwork.Backend.Domain.Substances;
using SciFiLarpNetwork.Backend.Tests.Integration.Api;
using static SciFiLarpNetwork.Backend.Tests.Integration.Devices.DeviceApi;
using static SciFiLarpNetwork.Backend.Tests.Integration.Workbenches.WorkbenchTestData;

namespace SciFiLarpNetwork.Backend.Tests.Integration.Workbenches;

/// <summary>
/// What sets the medical chemistry lab apart (WEBFORM-24). The rules that
/// are the same at every workbench are tested in <see cref="EveryLabApiTests"/> and at the biochemistry lab.
/// </summary>
[Collection("Workbenches database")]
public sealed class MedicalChemistryLabApiTests(AdministratorAuthenticationFactory factory) : IAsyncLifetime
{
    private readonly WorkbenchTestData data = new(factory, TestedLab.MedicalChemistry);

    public async ValueTask InitializeAsync() => await factory.ResetAsync();

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;

    [Fact]
    public async Task SuccessShowsTheMedicine()
    {
        var kira = await data.SpecialistAsync();
        var recipe = await data.RecipeAsync("Medigel", SubstanceRole.Medicine);
        var attemptId = await data.StartedAsync(kira, await data.CardsForAsync(recipe));
        factory.Clock.Advance(DefaultWait);

        using var response = await data.AskAsync(kira, attemptId);

        var product = Assert.Single((await ReadAsync(response)).Entities()).GetProperty("properties");
        Assert.Equal(("Medigel", "medicine", "A clear liquid."),
            (product.GetProperty("name").GetString(), product.GetProperty("role").GetString(),
                product.GetProperty("description").GetString()));
    }

    [Theory]
    [InlineData(SubstanceRole.Toxin)]
    [InlineData(SubstanceRole.Drug)]
    public async Task RecipeOfTheBiochemistryLabMakesNothingHere(SubstanceRole role)
    {
        var kira = await data.SpecialistAsync();
        var recipe = await data.RecipeAsync(role: role);

        Assert.Equal("nothingMade", await data.OutcomeOfAsync(kira, await data.CardsForAsync(recipe)));
    }
}
