namespace SciFiLarpNetwork.Backend.Domain.Encryption;

/// <summary>What an encryption request is for.</summary>
public enum EncryptedItemKind
{
    File,
    Folder,
    Message,
    Inbox,
    Storage
}
