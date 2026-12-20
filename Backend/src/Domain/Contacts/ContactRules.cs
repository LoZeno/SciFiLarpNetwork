using SciFiLarpNetwork.Backend.Domain.Identifiers;
using SciFiLarpNetwork.Backend.Domain.Skills;
using SciFiLarpNetwork.Backend.Domain.Texts;

namespace SciFiLarpNetwork.Backend.Domain.Contacts;

/// <summary>Rules for the contacts of one inbox.</summary>
public static class ContactRules
{
    public const int MaximumNameLength = CatalogNames.MaximumLength;
    public const int MaximumNotesLength = 2000;
    public const int MaximumContacts = 200;

    private static readonly Guid ListNamespace = new("0d6b7b52-3c1e-4f0a-8a55-9be0f4a1c7d3");

    /// <summary>
    /// The stream of an inbox's contacts. Every change to a contact is appended to it, so the limit and the
    /// one-contact-per-address rule hold when two changes overlap.
    /// </summary>
    public static Guid ListId(Guid inboxId) => NameBasedIds.Create(ListNamespace, inboxId.ToString("D"));

    /// <summary>A name is 1–64 characters after trimming, without control characters.</summary>
    public static bool IsValidName(string? name) => CatalogNames.IsValid(name);

    /// <summary>Notes are optional Markdown, kept exactly as typed.</summary>
    public static bool IsValidNotes(string? notes) =>
        notes is null || (notes.Length <= MaximumNotesLength && FreeText.IsStorable(notes));
}
