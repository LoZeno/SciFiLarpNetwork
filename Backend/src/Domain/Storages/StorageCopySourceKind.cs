namespace SciFiLarpNetwork.Backend.Domain.Storages;

/// <summary>What a copy saved to a Storage was copied from.</summary>
public enum StorageCopySourceKind
{
    Message = 1,
    Attachment = 2,
    DatapadFile = 3
}
