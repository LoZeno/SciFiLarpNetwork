using SciFiLarpNetwork.Backend.Application.Storages;

namespace SciFiLarpNetwork.Backend.Infrastructure.Storages;

internal static class StorageActions
{
    /// <summary>The action a client request id is saved under.</summary>
    public static string Name(StorageAction action) =>
        action switch
        {
            StorageAction.AddFolder => "storage/add-folder",
            StorageAction.RenameFolder => "storage/rename-folder",
            StorageAction.MoveFolder => "storage/move-folder",
            StorageAction.RemoveFolder => "storage/remove-folder",
            StorageAction.AddFile => "storage/add-file",
            StorageAction.EditFile => "storage/edit-file",
            StorageAction.MoveFile => "storage/move-file",
            StorageAction.RemoveFile => "storage/remove-file",
            StorageAction.Copy => "storage/copy",
            StorageAction.EncryptFolder => "storage/encrypt-folder",
            StorageAction.EncryptFile => "storage/encrypt-file",
            StorageAction.EncryptStorage => "storage/encrypt-storage",
            _ => throw new ArgumentOutOfRangeException(nameof(action), action, "Not a Storage action.")
        };
}
