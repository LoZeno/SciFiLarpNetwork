using SciFiLarpNetwork.Management.ViewModels;
using SciFiLarpNetwork.Management.ViewModels.GameSettings;

namespace SciFiLarpNetwork.Management.Tests.TestDoubles;

/// <summary>Plays the user's part in the game settings confirmation.</summary>
internal sealed class FakeGameSettingsDialogs : IGameSettingsDialogService
{
    public bool ConfirmResult { get; init; } = true;

    public ConfirmationRequest? LastConfirmation { get; private set; }

    public Task<bool> ConfirmAsync(ConfirmationRequest request)
    {
        LastConfirmation = request;
        return Task.FromResult(ConfirmResult);
    }
}
