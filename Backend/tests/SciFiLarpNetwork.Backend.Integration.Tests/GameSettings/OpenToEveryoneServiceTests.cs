using SciFiLarpNetwork.Backend.Domain.Events.GameSettingsEvents;
using SciFiLarpNetwork.Backend.Domain.GameSettings;
using SciFiLarpNetwork.Backend.Infrastructure.GameSettings.GameSettingsDocuments;
using SciFiLarpNetwork.Backend.Tests.Integration.Api;

namespace SciFiLarpNetwork.Backend.Tests.Integration.GameSettings;

[Collection("GameSettings database")]
public sealed class OpenToEveryoneServiceTests(AdministratorAuthenticationFactory factory)
    : GameSettingsServiceTestsBase<OpenToEveryone>(factory)
{
    protected override OpenToEveryone Defaults => new(false, false, false, false, false, false);

    protected override OpenToEveryone Changed { get; } = new(true, false, true, false, true, false);

    protected override OpenToEveryone OtherwiseChanged { get; } = new(false, true, false, true, false, true);

    protected override Guid StreamId => OpenToEveryoneDocument.StreamId;

    protected override OpenToEveryone SavedBy(object storedEvent) => ((OpenToEveryoneSaved)storedEvent).Values;
}
