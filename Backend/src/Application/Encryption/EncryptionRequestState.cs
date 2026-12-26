namespace SciFiLarpNetwork.Backend.Application.Encryption;

public enum EncryptionRequestState
{
    Open,

    /// <summary>A helper approved it, and the owner has not confirmed yet.</summary>
    Approved,

    Used,
    Cancelled,

    /// <summary>Its time ran out while it was open or approved. Worked out when it is read, never stored.</summary>
    Expired
}
