using SciFiLarpNetwork.Backend.Application.Storages;

namespace SciFiLarpNetwork.Backend.Infrastructure.Storages;

/// <summary>What a Storage command decided: a refusal, nothing to change, or one event about one folder or file.</summary>
internal sealed record StorageDecision(StorageOutcome Outcome, SavedStorageItem? Unchanged, Guid ItemId, object? Change)
{
    public static StorageDecision Refused(StorageOutcome outcome) => new(outcome, null, Guid.Empty, null);

    public static StorageDecision Same(SavedStorageItem item) => new(StorageOutcome.Succeeded, item, item.ItemId, null);

    public static StorageDecision Changed(Guid itemId, object change) => new(StorageOutcome.Succeeded, null, itemId, change);
}
