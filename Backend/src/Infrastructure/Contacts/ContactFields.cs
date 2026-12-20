using SciFiLarpNetwork.Backend.Application.Contacts;
using SciFiLarpNetwork.Backend.Domain.Contacts;
using SciFiLarpNetwork.Backend.Domain.Inboxes;
using SciFiLarpNetwork.Common.ContentMarkdown;

namespace SciFiLarpNetwork.Backend.Infrastructure.Contacts;

/// <summary>Checks typed contact fields and puts them in the form they are stored in.</summary>
internal static class ContactFields
{
    /// <returns>The outcome of the first failed check, or <see langword="null"/>.</returns>
    public static ContactOutcome? CheckNotes(string? notes) =>
        !ContactRules.IsValidNotes(notes) ? ContactOutcome.InvalidNotes
        : notes is not null && ContentBodyMedia.HasImages(notes) ? ContactOutcome.MediaNotAllowed
        : null;

    /// <param name="address">The typed address, or <see langword="null"/> when it was not typed.</param>
    /// <returns>The outcome of the first failed check, or <see langword="null"/>.</returns>
    public static ContactOutcome? Check(string? name, string? address, string? notes) =>
        !ContactRules.IsValidName(name) ? ContactOutcome.InvalidName
        : address is not null && !InboxAddresses.TryParse(address, out _) ? ContactOutcome.InvalidAddress
        : CheckNotes(notes);

    public static string NormalizeAddress(string address) =>
        InboxAddresses.TryParse(address, out var parsed)
            ? parsed.ToString()
            : throw new ArgumentException("The address must be checked first.", nameof(address));

    public static string? NormalizeNotes(string? notes) => string.IsNullOrWhiteSpace(notes) ? null : notes;
}
