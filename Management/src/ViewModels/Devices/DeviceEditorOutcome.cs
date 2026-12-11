namespace SciFiLarpNetwork.Management.ViewModels.Devices;

/// <summary>How a networks dialog's save ended.</summary>
public enum DeviceEditorOutcome
{
    Saved,

    /// <summary>The dialog stays open with the error.</summary>
    Failed,

    /// <summary>Saving again cannot succeed, for example because the device was unregistered; the dialog closes.</summary>
    Closed
}
