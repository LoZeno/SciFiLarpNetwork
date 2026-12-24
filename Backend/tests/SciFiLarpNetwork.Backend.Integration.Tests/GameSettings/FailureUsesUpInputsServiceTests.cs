using SciFiLarpNetwork.Backend.Domain.Events.GameSettingsEvents;
using SciFiLarpNetwork.Backend.Domain.GameSettings;
using SciFiLarpNetwork.Backend.Infrastructure.GameSettings.GameSettingsDocuments;
using SciFiLarpNetwork.Backend.Tests.Integration.Api;

namespace SciFiLarpNetwork.Backend.Tests.Integration.GameSettings;

[Collection("GameSettings database")]
public sealed class FailureUsesUpInputsServiceTests(AdministratorAuthenticationFactory factory)
    : GameSettingsServiceTestsBase<FailureUsesUpInputs>(factory)
{
    protected override FailureUsesUpInputs Defaults => new(false, false, false);

    protected override FailureUsesUpInputs Changed { get; } = new(true, false, true);

    protected override FailureUsesUpInputs OtherwiseChanged { get; } = new(false, true, false);

    protected override Guid StreamId => FailureUsesUpInputsDocument.StreamId;

    protected override FailureUsesUpInputs SavedBy(object storedEvent) => ((FailureUsesUpInputsSaved)storedEvent).Values;
}
