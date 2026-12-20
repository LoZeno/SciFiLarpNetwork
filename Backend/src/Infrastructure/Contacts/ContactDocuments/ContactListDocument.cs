namespace SciFiLarpNetwork.Backend.Infrastructure.Contacts.ContactDocuments;

/// <summary>The contacts of one inbox, in their own stream whose identifier is made from the inbox's.</summary>
public sealed record ContactListDocument(Guid Id, Guid InboxId, StoredContact[] Contacts)
{
    /// <summary>The list stream version, set by Marten for aggregate projection documents.</summary>
    public long Version { get; set; }
}
