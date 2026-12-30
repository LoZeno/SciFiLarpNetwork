namespace SciFiLarpNetwork.Backend.Domain.Encryption;

/// <summary>How the time of an encryption is worked out (SPEC-73).</summary>
public enum EncryptionScopeKind
{
    /// <summary>A file or a message.</summary>
    OneItem,

    Folder,

    /// <summary>A whole inbox, Storage or datapad.</summary>
    Whole
}
