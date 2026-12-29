namespace SciFiLarpNetwork.Backend.Application.Storages;

/// <summary>What a Storage command does; a client request id counts for one action only.</summary>
public enum StorageAction
{
    AddFolder,
    RenameFolder,
    MoveFolder,
    RemoveFolder,
    AddFile,
    EditFile,
    MoveFile,
    RemoveFile,
    Copy,
    EncryptFolder,
    EncryptFile,
    EncryptStorage
}
