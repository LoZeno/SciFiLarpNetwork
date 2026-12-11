using SciFiLarpNetwork.Common.Siren;
using SciFiLarpNetwork.Management.Api;

namespace SciFiLarpNetwork.Management.ViewModels.Devices;

/// <summary>One unused registration code. The code itself is never listed: it is shown only when it is issued.</summary>
public sealed class RegistrationCodeRowViewModel
{
    internal const string CancelAction = "cancel-registration-code";

    internal RegistrationCodeRowViewModel(
        DeviceScreenViewModel screen,
        SirenSubEntity entity,
        IReadOnlyList<DeviceNetworkTag> networks,
        string issuedBy,
        string expiresAt)
    {
        Entity = entity;
        Networks = networks;
        IssuedBy = issuedBy;
        ExpiresAt = expiresAt;
        CancelCommand = new AsyncCommand(() => screen.CancelCodeAsync(this), screen.ReportUnexpectedFailure,
            () => screen.CanRun(entity.FindAction(CancelAction)));
    }

    public IReadOnlyList<DeviceNetworkTag> Networks { get; }

    public string IssuedBy { get; }

    public string ExpiresAt { get; }

    public bool CanChange => Entity.Actions is { Count: > 0 };

    public AsyncCommand CancelCommand { get; }

    internal SirenSubEntity Entity { get; }

    internal void NotifyCommandsChanged() => CancelCommand.NotifyCanExecuteChanged();
}
