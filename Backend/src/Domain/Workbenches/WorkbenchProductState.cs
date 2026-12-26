namespace SciFiLarpNetwork.Backend.Domain.Workbenches;

/// <summary>Where a made product is on its way to the player. Stored by name.</summary>
public enum WorkbenchProductState
{
    /// <summary>Its card is not printed yet.</summary>
    Waiting,

    Printed,

    HandedOver,

    /// <summary>Closed by an administrator because nobody collected it. It is final.</summary>
    Cancelled
}
